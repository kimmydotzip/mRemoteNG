using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using mRemoteNG.App;
using mRemoteNG.Messages;
using mRemoteNG.Resources.Language;

namespace mRemoteNG.Tools
{
    /// <summary>
    /// Keeps mRemoteNG's own windows out of screenshots, screen recordings and screen sharing on this
    /// computer with SetWindowDisplayAffinity. It is a privacy layer, not a security boundary: it only
    /// works while DWM is composing, and anyone with administrator rights on this computer can defeat it.
    /// </summary>
    /// <remarks>
    /// Everything happens in this process, on this process's own top-level windows; child windows (the RDP
    /// control's surface included) are covered by their top-level parent. Windows are protected from three
    /// places: <see cref="ApplyToAllProcessWindows"/> when the mode changes, explicit <see cref="Apply"/>
    /// calls where windows are known to be created (main form, floating panels, RDP full screen), and a
    /// WinEvent hook scoped to this process that catches any other new or newly shown window.
    /// All members must be called on the UI thread.
    /// </remarks>
    [SupportedOSPlatform("windows")]
    public static class CaptureProtectionService
    {
        /// <summary>First Windows build (10 2004) where WDA_EXCLUDEFROMCAPTURE is supported.</summary>
        internal const int ExcludeFromCaptureMinimumBuild = 19041;

        private static readonly uint CurrentProcessId = (uint)Environment.ProcessId;
        private static readonly HashSet<IntPtr> FailedWindows = [];

        // Held in a field so the GC doesn't collect the delegate while native code still calls it.
        private static NativeMethods.WinEventDelegate _winEventProc;
        private static IntPtr _winEventHook = IntPtr.Zero;
        private static SynchronizationContext _uiContext;
        private static bool _failureReported;

        /// <summary>The mode asked for in the options.</summary>
        public static CaptureProtectionMode RequestedMode { get; private set; } = CaptureProtectionMode.Off;

        /// <summary>The mode in use; differs from <see cref="RequestedMode"/> when the OS can't hide windows.</summary>
        public static CaptureProtectionMode EffectiveMode { get; private set; } = CaptureProtectionMode.Off;

        public static bool IsActive => EffectiveMode != CaptureProtectionMode.Off;

        /// <summary>The Win32 error of the last window that couldn't be protected since the mode was set; 0 if none.</summary>
        public static int LastError { get; private set; }

        /// <summary>Raised on the UI thread after the mode changes or a window couldn't be protected.</summary>
        public static event EventHandler StateChanged;

        /// <summary>
        /// Applies the saved option and follows later changes to it (from the Options dialog or from
        /// registry policy). Call once on the UI thread, before any connection window is shown.
        /// </summary>
        public static void Initialize()
        {
            _uiContext = SynchronizationContext.Current;
            Properties.OptionsSecurityPage.Default.PropertyChanged += OnSecuritySettingChanged;

            // Off is the starting state, so there's nothing to do unless protection is turned on.
            CaptureProtectionMode mode = Properties.OptionsSecurityPage.Default.CaptureProtectionMode;
            if (mode != CaptureProtectionMode.Off)
                SetMode(mode);
        }

        /// <summary>
        /// Switches to <paramref name="requested"/>, re-applies it to every window of this process (WDA_NONE
        /// when switching off) and installs or removes the hook for new windows.
        /// </summary>
        public static void SetMode(CaptureProtectionMode requested)
        {
            int osBuild = Environment.OSVersion.Version.Build;
            CaptureProtectionMode effective = ResolveEffectiveMode(requested, osBuild);

            if (effective != requested)
            {
                Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg,
                    string.Format(Language.CaptureProtectionHiddenFallback, osBuild));
            }

            RequestedMode = requested;
            EffectiveMode = effective;
            LastError = 0;
            _failureReported = false;
            FailedWindows.Clear();

            if (IsActive)
                InstallHook();
            else
                UninstallHook();

            ApplyToAllProcessWindows();

            Logger.Instance.Log?.Info($"[CaptureProtectionService] Capture protection set to {effective} (requested {requested}).");
            StateChanged?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>
        /// Sets the current mode on <paramref name="hWnd"/> if it is a top-level window of this process;
        /// anything else is ignored. Does nothing while protection is off.
        /// </summary>
        public static void Apply(IntPtr hWnd)
        {
            if (!IsActive)
                return;

            SetAffinity(hWnd, ToAffinity(EffectiveMode));
        }

        /// <summary>Sets the current mode (WDA_NONE when off) on every top-level window of this process.</summary>
        public static void ApplyToAllProcessWindows()
        {
            uint affinity = ToAffinity(EffectiveMode);
            foreach (IntPtr hWnd in GetProcessTopLevelWindows())
                SetAffinity(hWnd, affinity);
        }

        /// <summary>
        /// True when protection is on and Windows reports the expected affinity on <paramref name="hWnd"/>.
        /// </summary>
        public static bool IsConfirmed(IntPtr hWnd)
        {
            if (!IsActive || hWnd == IntPtr.Zero)
                return false;

            return NativeMethods.GetWindowDisplayAffinity(hWnd, out uint affinity) && affinity == ToAffinity(EffectiveMode);
        }

        /// <summary>
        /// False when "Don't connect if capture protection can't be applied" is on, protection is asked for,
        /// and Windows doesn't confirm it on the window <paramref name="getMainWindow"/> returns. That window
        /// is only looked up when the answer depends on it.
        /// </summary>
        public static bool AllowsNewConnections(Func<IntPtr> getMainWindow)
        {
            bool failClosed = Properties.OptionsSecurityPage.Default.CaptureProtectionFailClosed;
            if (!failClosed || RequestedMode == CaptureProtectionMode.Off)
                return true;

            return !ShouldBlockConnections(failClosed, RequestedMode, IsConfirmed(getMainWindow()));
        }

        internal static bool ShouldBlockConnections(bool failClosed, CaptureProtectionMode requested, bool confirmedOnMainWindow)
        {
            return failClosed && requested != CaptureProtectionMode.Off && !confirmedOnMainWindow;
        }

        /// <summary>
        /// <see cref="CaptureProtectionMode.Hidden"/> needs build 19041 or later; older builds would treat
        /// WDA_EXCLUDEFROMCAPTURE as WDA_MONITOR anyway, so fall back to <see cref="CaptureProtectionMode.Black"/>
        /// explicitly and say so, instead of leaving it to the OS.
        /// </summary>
        internal static CaptureProtectionMode ResolveEffectiveMode(CaptureProtectionMode requested, int osBuild)
        {
            if (requested == CaptureProtectionMode.Hidden && osBuild < ExcludeFromCaptureMinimumBuild)
                return CaptureProtectionMode.Black;

            return Enum.IsDefined(requested) ? requested : CaptureProtectionMode.Off;
        }

        internal static uint ToAffinity(CaptureProtectionMode mode)
        {
            return mode switch
            {
                CaptureProtectionMode.Black => NativeMethods.WDA_MONITOR,
                CaptureProtectionMode.Hidden => NativeMethods.WDA_EXCLUDEFROMCAPTURE,
                _ => NativeMethods.WDA_NONE,
            };
        }

        private static void OnSecuritySettingChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(Properties.OptionsSecurityPage.CaptureProtectionMode))
                return;

            CaptureProtectionMode mode = Properties.OptionsSecurityPage.Default.CaptureProtectionMode;
            if (mode == RequestedMode)
                return;

            // Registry policy is applied on a worker thread; the hook and the windows belong to the UI thread.
            if (_uiContext != null && SynchronizationContext.Current != _uiContext)
                _uiContext.Post(_ => SetMode(Properties.OptionsSecurityPage.Default.CaptureProtectionMode), null);
            else
                SetMode(mode);
        }

        private static bool IsOwnTopLevelWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
                return false;

            NativeMethods.GetWindowThreadProcessId(hWnd, out uint processId);
            return processId == CurrentProcessId && NativeMethods.GetAncestor(hWnd, NativeMethods.GA_ROOT) == hWnd;
        }

        private static void SetAffinity(IntPtr hWnd, uint affinity)
        {
            if (!IsOwnTopLevelWindow(hWnd))
                return;

            if (NativeMethods.GetWindowDisplayAffinity(hWnd, out uint current) && current == affinity)
                return;

            if (NativeMethods.SetWindowDisplayAffinity(hWnd, affinity))
            {
                FailedWindows.Remove(hWnd);
                return;
            }

            int error = Marshal.GetLastWin32Error();

            // Hidden helper windows (parking, IME, message windows) can refuse the call without anything
            // showing on screen; they are retried when shown (EVENT_OBJECT_SHOW), so only report visible ones.
            if (affinity == NativeMethods.WDA_NONE || !NativeMethods.IsWindowVisible(hWnd))
                return;

            // Report each window once, not on every retry.
            if (!FailedWindows.Add(hWnd))
                return;

            LastError = error;
            string message = string.Format(Language.CaptureProtectionApplyFailed,
                DescribeWindow(hWnd), error, new Win32Exception(error).Message);

            // One visible warning per mode change; later failures go to the log only.
            Runtime.MessageCollector.AddMessage(MessageClass.WarningMsg, message, onlyLog: _failureReported);
            _failureReported = true;
            StateChanged?.Invoke(null, EventArgs.Empty);
        }

        private static List<IntPtr> GetProcessTopLevelWindows()
        {
            List<IntPtr> windows = [];
            NativeMethods.EnumWindows((hWnd, _) =>
            {
                NativeMethods.GetWindowThreadProcessId(hWnd, out uint processId);
                if (processId == CurrentProcessId)
                    windows.Add(hWnd);
                return true;
            }, IntPtr.Zero);
            return windows;
        }

        private static void InstallHook()
        {
            if (_winEventHook != IntPtr.Zero)
                return;

            _winEventProc ??= OnWinEvent;

            // idProcess = this process: Windows only reports events for mRemoteNG's own windows, so this hook
            // never sees or touches any other process. WINEVENT_OUTOFCONTEXT means no DLL is loaded anywhere;
            // events are delivered to this (UI) thread's message loop. WINEVENT_SKIPOWNTHREAD is deliberately
            // not set, because the UI thread creates most windows.
            _winEventHook = NativeMethods.SetWinEventHook(NativeMethods.EVENT_OBJECT_CREATE, NativeMethods.EVENT_OBJECT_SHOW,
                IntPtr.Zero, _winEventProc, CurrentProcessId, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);

            if (_winEventHook == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                Runtime.MessageCollector.AddMessage(MessageClass.WarningMsg,
                    string.Format(Language.CaptureProtectionHookFailed, error, new Win32Exception(error).Message));
            }
        }

        private static void UninstallHook()
        {
            if (_winEventHook == IntPtr.Zero)
                return;

            NativeMethods.UnhookWinEvent(_winEventHook);
            _winEventHook = IntPtr.Zero;
        }

        private static void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hWnd, int idObject, int idChild,
                                       uint dwEventThread, uint dwmsEventTime)
        {
            // The range CREATE..SHOW also includes EVENT_OBJECT_DESTROY; only window objects are of interest.
            if (idObject != NativeMethods.OBJID_WINDOW || idChild != 0 || hWnd == IntPtr.Zero)
                return;

            try
            {
                if (eventType == NativeMethods.EVENT_OBJECT_CREATE || eventType == NativeMethods.EVENT_OBJECT_SHOW)
                    Apply(NativeMethods.GetAncestor(hWnd, NativeMethods.GA_ROOT));
                else
                    FailedWindows.Remove(hWnd);
            }
            catch (Exception ex)
            {
                // Never let an exception escape into native code.
                Logger.Instance.Log?.Error("[CaptureProtectionService] WinEvent callback failed.", ex);
            }
        }

        private static string DescribeWindow(IntPtr hWnd)
        {
            StringBuilder className = new(256);
            NativeMethods.GetClassName(hWnd, className, className.Capacity);
            return $"0x{hWnd.ToInt64():X}, {className}";
        }
    }
}
