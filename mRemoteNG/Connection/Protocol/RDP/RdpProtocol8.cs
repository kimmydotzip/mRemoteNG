using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using AxMSTSCLib;
using mRemoteNG.App;
using mRemoteNG.Messages;
using MSTSCLib;
using mRemoteNG.Resources.Language;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace mRemoteNG.Connection.Protocol.RDP
{
    [SupportedOSPlatform("windows")]
    /* RDP v8 requires Windows 7 with:
		* https://support.microsoft.com/en-us/kb/2592687 
		* OR
		* https://support.microsoft.com/en-us/kb/2923545
		* 
		* Windows 8+ support RDP v8 out of the box.
		*/
    public class RdpProtocol8 : RdpProtocol7
    {
        private MsRdpClient8NotSafeForScripting RdpClient8 => (MsRdpClient8NotSafeForScripting)((AxHost)Control).GetOcx();

        protected override RdpVersion RdpProtocolVersion => RDP.RdpVersion.Rdc8;
        protected FormWindowState LastWindowState = FormWindowState.Minimized;

        // Debounce timer to reduce flickering during resize
        private System.Timers.Timer _resizeDebounceTimer;
        private Size _pendingResizeSize;
        private bool _hasPendingResize = false;

        // A resize the session refused is tried again a few times; the control can refuse one while it is
        // still busy with the previous resize or with leaving full screen
        private const int MaxResizeRetries = 3;
        private int _resizeRetries;
        private bool _resizeFailureReported;

        // Clears leftover scrollbars if the server's answer to a resize isn't reported (see ClearLeftoverScrollbars)
        private const int ScrollbarFallbackDelay = 1500;
        private System.Windows.Forms.Timer _scrollbarFallbackTimer;

        // The limits the display control channel puts on a monitor (MS-RDPEDISP 2.2.2.2.1)
        internal const int MinSessionDimension = 200;
        internal const int MaxSessionDimension = 8192;

        public RdpProtocol8()
        {
            // Initialize debounce timer (300ms delay).
            // Keep this in the constructor because it doesn't root the instance in any
            // external static object – it's safe for the temporary probing instances
            // created by RdpProtocolFactory.
            _resizeDebounceTimer = new System.Timers.Timer(300);
            _resizeDebounceTimer.AutoReset = false;
            _resizeDebounceTimer.Elapsed += ResizeDebounceTimer_Elapsed;
        }

        public override bool Initialize()
        {
            if (!base.Initialize())
                return false;

            if (RdpVersion < Versions.RDC81) return false; // minimum dll version checked, loaded MSTSCLIB dll version is not capable

            // Subscribe to static/external events here (not in the constructor) so that
            // temporary probing instances created by RdpProtocolFactory.RdpVersionSupported()
            // are not rooted and do not accumulate memory leaks or spurious callbacks.
            _frmMain.ResizeEnd += ResizeEnd;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            // The panel also changes size without the main window doing so: when side panels are hidden or
            // docked, a splitter is dragged, a tab strip appears or a toolbar is shown
            InterfaceControl.SizeChanged += InterfaceControl_SizeChanged;
            RdpClient8.OnRemoteDesktopSizeChange += RdpClient_OnRemoteDesktopSizeChange;

            // https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpextendedsettings-property
            if (connectionInfo.UseRestrictedAdmin)
            {
                SetExtendedProperty("RestrictedLogon", true);
            }
            else if (connectionInfo.UseRCG)
            {
                if (ShouldDisableCredentialsDelegation(connectionInfo.Username))
                {
                    SetExtendedProperty("DisableCredentialsDelegation", true);
                }
                SetExtendedProperty("RedirectedAuthentication", true);
            }

            if (connectionInfo.RedirectWebAuthn)
            {
                LoadWebAuthnRedirectionPlugin();
            }

            return true;
        }

        /// <summary>
        /// WebAuthn (passkey / FIDO2 / Windows Hello) redirection is implemented by the in-box
        /// %SystemRoot%\System32\WebAuthn.dll dynamic virtual channel plugin (see the IWTSPlugin
        /// remarks on learn.microsoft.com). mstsc.exe enables it by handing that path to
        /// IMsTscAdvancedSettings::PluginDlls; mstscax recognises the plugin by its path and
        /// wires it up internally. IMsRdpExtendedSettings exposes no property for it.
        /// Requires Windows 11 22H2 / Windows Server 2025 or later on the remote side.
        /// </summary>
        private void LoadWebAuthnRedirectionPlugin()
        {
            try
            {
                string pluginPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WebAuthn.dll");
                if (!File.Exists(pluginPath))
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.WarningMsg,
                        string.Format(Language.RdpWebAuthnPluginNotFound, pluginPath));
                    return;
                }

                IMsTscAdvancedSettings advancedSettings = RdpClient8.AdvancedSettings;
                advancedSettings.PluginDlls = pluginPath;
                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"WebAuthn redirection: PluginDlls set to '{pluginPath}'", true);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage(Language.RdpWebAuthnPluginFailed, ex, MessageClass.WarningMsg, false);
            }
        }

        public override bool Fullscreen
        {
            get => base.Fullscreen;
            protected set
            {
                base.Fullscreen = value;
                // Not straight away: this runs while the control is still entering or leaving full screen
                ScheduleDebouncedResize();
            }
        }

        protected override void Resize(object sender, EventArgs e)
        {
            if (_frmMain == null) return;

            // Skip resize entirely when minimized or minimizing
            if (_frmMain.WindowState == FormWindowState.Minimized) return;

            Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                $"Resize() called - WindowState={_frmMain.WindowState}, LastWindowState={LastWindowState}");

            // Update control size during resize to keep UI synchronized
            // Actual RDP session resize is deferred to ResizeEnd() to prevent flickering
            DoResizeControl();

            // Only resize RDP session on window state changes (Maximize/Restore)
            // Manual drag-resizing will be handled by ResizeEnd()
            if (LastWindowState != _frmMain.WindowState)
            {
                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"Resize() - Window state changed from {LastWindowState} to {_frmMain.WindowState}, calling DoResizeClient()");
                LastWindowState = _frmMain.WindowState;
                // Once the panels have been laid out at the new window size
                ScheduleDebouncedResize();
            }
            else
            {
                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"Resize() - Window state unchanged ({_frmMain.WindowState}), deferring to ResizeEnd()");
            }
        }

        protected override void ResizeEnd(object sender, EventArgs e)
        {
            if (_frmMain == null || _frmMain.WindowState == FormWindowState.Minimized) return;

            LastWindowState = _frmMain.WindowState;
            ResizeEndForWindow(_frmMain);
        }

        internal override void HostResizeEnd(Form host, EventArgs e)
        {
            if (host.WindowState == FormWindowState.Minimized) return;

            ResizeEndForWindow(host);
        }

        private void ResizeEndForWindow(Form host)
        {
            Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                $"ResizeEnd() called - WindowState={host.WindowState}");

            // Update control size immediately (no flicker)
            DoResizeControl();

            // Debounce the RDP session resize to reduce flickering
            ScheduleDebouncedResize();
        }

        private void InterfaceControl_SizeChanged(object sender, EventArgs e)
        {
            if (Fullscreen || InterfaceControl.Size == Size.Empty) return;
            if (_frmMain?.WindowState == FormWindowState.Minimized) return;
            if (!SessionFollowsPanelSize(InterfaceControl.Info)) return;

            ScheduleDebouncedResize();
        }

        protected override void OnLoginComplete()
        {
            base.OnLoginComplete();
            if (Fullscreen || InterfaceControl == null || InterfaceControl.IsDisposed) return;
            if (!SessionFollowsPanelSize(InterfaceControl.Info)) return;

            // Resizes while connecting are skipped, and the size asked for at connect may be one the display
            // control channel can't keep (an odd width), so bring the session in line with the panel now
            try
            {
                Size wanted = GetSessionSize(InterfaceControl.DisplayRectangle.Size);
                if (wanted.Width == RdpClient8.DesktopWidth && wanted.Height == RdpClient8.DesktopHeight) return;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg, $"Reading the session size failed ({ex.Message})");
            }

            ScheduleDebouncedResize();
        }

        private void ScheduleDebouncedResize(bool isRetry = false)
        {
            if (InterfaceControl == null) return;
            if (!isRetry) _resizeRetries = 0;

            // Store the pending size
            _pendingResizeSize = InterfaceControl.Size;
            _hasPendingResize = true;

            // Reset the timer (this delays the resize if called repeatedly)
            _resizeDebounceTimer?.Stop();
            _resizeDebounceTimer?.Start();

            Runtime.MessageCollector?.AddMessage(MessageClass.DebugMsg,
                $"Resize debounced - will resize to {_pendingResizeSize.Width}x{_pendingResizeSize.Height} after 300ms");
        }

        private void ResizeDebounceTimer_Elapsed(object sender, System.Timers.ElapsedEventArgs e)
        {
            if (!_hasPendingResize) return;

            // Check if controls are still valid (not disposed during shutdown)
            if (Control == null || Control.IsDisposed || InterfaceControl == null || InterfaceControl.IsDisposed)
            {
                _hasPendingResize = false;
                return;
            }

            // Guard against the window handle not yet being created or already destroyed
            if (!InterfaceControl.IsHandleCreated)
            {
                _hasPendingResize = false;
                return;
            }

            _hasPendingResize = false;

            Runtime.MessageCollector?.AddMessage(MessageClass.DebugMsg,
                $"Debounce timer fired - executing delayed resize to {_pendingResizeSize.Width}x{_pendingResizeSize.Height}");

            // Marshal to the UI thread because DoResizeClient() accesses WinForms and COM objects.
            // Wrap in try/catch: even after the guards above, there is a disposal race between
            // this timer thread and the UI thread that can cause ObjectDisposedException or
            // InvalidOperationException from BeginInvoke.
            try
            {
                if (InterfaceControl.InvokeRequired)
                {
                    InterfaceControl.BeginInvoke(new Action(DoResizeClient));
                }
                else
                {
                    DoResizeClient();
                }
            }
            catch (ObjectDisposedException ex)
            {
                Runtime.MessageCollector?.AddMessage(MessageClass.DebugMsg,
                    $"ResizeDebounceTimer_Elapsed: control disposed during BeginInvoke ({ex.GetType().Name})");
            }
            catch (InvalidOperationException ex)
            {
                Runtime.MessageCollector?.AddMessage(MessageClass.DebugMsg,
                    $"ResizeDebounceTimer_Elapsed: control handle unavailable during BeginInvoke ({ex.GetType().Name})");
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            // When display settings change (e.g., outer RDP session reconnects with a different
            // resolution/viewport), schedule a debounced resize so the inner RDP session is
            // updated to match the new panel dimensions once the display has settled.
            // SystemEvents.DisplaySettingsChanged can fire on a non-UI thread, so marshal
            // ScheduleDebouncedResize() back to the UI thread before touching UI state.
            if (!loginComplete) return;
            if (InterfaceControl == null || InterfaceControl.IsDisposed) return;

            if (InterfaceControl.InvokeRequired)
            {
                InterfaceControl.BeginInvoke(new Action(() => ScheduleDebouncedResize()));
            }
            else
            {
                ScheduleDebouncedResize();
            }
        }

        protected override AxHost CreateActiveXRdpClientControl()
        {
            return new AxMsRdpClient8NotSafeForScripting();
        }

        private void DoResizeClient()
        {
            if (!loginComplete)
            {
                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"Resize skipped for '{connectionInfo.Hostname}': Login not complete");
                return;
            }

            if (!InterfaceControl.Info.AutomaticResize)
            {
                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"Resize skipped for '{connectionInfo.Hostname}': AutomaticResize is disabled");
                return;
            }

            // SmartSize: SmartSizing scales the image client-side, no session resize needed.
            // FitToWindow and Fullscreen renegotiate the remote session resolution when
            // AutomaticResize is enabled.
            if (!SessionFollowsPanelSize(InterfaceControl.Info))
            {
                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"Resize skipped for '{connectionInfo.Hostname}': Resolution is {InterfaceControl.Info.Resolution} (SmartSize scales client-side)");
                return;
            }

            Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                $"Resizing RDP connection to host '{connectionInfo.Hostname}'");

            // The control must fill the panel too, or a session sized to the panel still shows scrollbars.
            // Resize events from the connection tab don't come for every change of the panel's size.
            if (!Fullscreen)
                DoResizeControl();

            try
            {
                // The space the control is shown in: InterfaceControl less its padding (the connection frame),
                // not Control.Size, which may be docked and not reflect the actual available space
                Size available = Fullscreen
                    ? Screen.FromControl(Control).Bounds.Size
                    : InterfaceControl.DisplayRectangle.Size;
                Size size = GetSessionSize(available);

                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"Calling UpdateSessionDisplaySettings({size.Width}, {size.Height}) for '{connectionInfo.Hostname}' (available={available}, Control.Size={Control.Size}, InterfaceControl.Size={InterfaceControl.Size})");

                // Retries are only reset by a new resize, so a server that keeps answering with another size
                // can't keep this going
                UpdateSessionDisplaySettings((uint)size.Width, (uint)size.Height);
                StartScrollbarFallbackTimer();

                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"Successfully resized RDP session for '{connectionInfo.Hostname}' to {size.Width}x{size.Height}");
            }
            catch (Exception ex)
            {
                if (_resizeRetries < MaxResizeRetries)
                {
                    _resizeRetries++;
                    Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                        $"Resizing '{connectionInfo.Hostname}' failed ({ex.Message}), trying again ({_resizeRetries} of {MaxResizeRetries})");
                    ScheduleDebouncedResize(isRetry: true);
                    return;
                }

                // Once per session: a server that can't resize would otherwise warn on every resize
                Runtime.MessageCollector.AddExceptionMessage(
                    string.Format(Language.ChangeConnectionResolutionError, connectionInfo.Hostname),
                    ex, MessageClass.WarningMsg, _resizeFailureReported);
                _resizeFailureReported = true;
            }
        }

        /// <summary>
        /// The server reports the size it gave the session. If that is larger than the space it is shown in, which
        /// shows scrollbars, the server didn't take the last resize, so it is sent again.
        /// </summary>
        private void RdpClient_OnRemoteDesktopSizeChange(int width, int height)
        {
            try
            {
                if (!loginComplete || Fullscreen || InterfaceControl == null || InterfaceControl.IsDisposed) return;

                Size available = InterfaceControl.DisplayRectangle.Size;
                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"Remote desktop of '{connectionInfo.Hostname}' is now {width}x{height} (available={available}, Control.Size={Control.Size})");

                if (!SessionFollowsPanelSize(InterfaceControl.Info)) return;
                Size wanted = GetSessionSize(available);
                if (width <= wanted.Width && height <= wanted.Height)
                {
                    // Once the control has finished handling its own event
                    _scrollbarFallbackTimer?.Stop();
                    InterfaceControl.BeginInvoke(new Action(ClearLeftoverScrollbars));
                    return;
                }

                if (_resizeRetries >= MaxResizeRetries) return;

                _resizeRetries++;
                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"Remote desktop of '{connectionInfo.Hostname}' is larger than the {wanted.Width}x{wanted.Height} asked for, trying again ({_resizeRetries} of {MaxResizeRetries})");
                ScheduleDebouncedResize(isRetry: true);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg, $"Checking the remote desktop size failed ({ex.Message})");
            }
        }

        private void StartScrollbarFallbackTimer()
        {
            if (_scrollbarFallbackTimer == null)
            {
                _scrollbarFallbackTimer = new System.Windows.Forms.Timer { Interval = ScrollbarFallbackDelay };
                _scrollbarFallbackTimer.Tick += (_, _) =>
                {
                    _scrollbarFallbackTimer?.Stop();
                    ClearLeftoverScrollbars();
                };
            }

            _scrollbarFallbackTimer.Stop();
            _scrollbarFallbackTimer.Start();
        }

        /// <summary>
        /// When the panel shrinks, the control shows scrollbars until the session has shrunk too. The session then
        /// fits the control exactly, but not the part of it the scrollbars leave free, so each scrollbar keeps the
        /// other one there. Making the control larger by a scrollbar for a moment lets it drop both; the part that
        /// sticks out is clipped by the panel.
        /// </summary>
        private void ClearLeftoverScrollbars()
        {
            try
            {
                if (Control == null || Control.IsDisposed || InterfaceControl == null || InterfaceControl.IsDisposed) return;
                if (!loginComplete || Fullscreen || !SessionFollowsPanelSize(InterfaceControl.Info)) return;
                if (_frmMain.WindowState == FormWindowState.Minimized) return;

                Size area = InterfaceControl.DisplayRectangle.Size;
                if (area.Width <= 0 || area.Height <= 0) return;

                DockStyle dock = Control.Dock;
                Control.Dock = DockStyle.None;
                Control.Size = GetSizeWithRoomForScrollbars(area);
                Control.Size = area;
                Control.Dock = dock;

                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"Cleared leftover scrollbars of '{connectionInfo.Hostname}' (Control.Size={Control.Size})");
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddMessage(MessageClass.DebugMsg, $"Clearing leftover scrollbars failed ({ex.Message})");
            }
        }

        internal static Size GetSizeWithRoomForScrollbars(Size area) =>
            new(area.Width + SystemInformation.VerticalScrollBarWidth, area.Height + SystemInformation.HorizontalScrollBarHeight);

        /// <summary>
        /// The session size for the space the session is shown in. The display control channel only accepts
        /// widths and heights from 200 to 8192 pixels, and only even widths (MS-RDPEDISP 2.2.2.2.1), so an odd
        /// width loses a pixel rather than the whole resize, and the session never ends up larger than the panel.
        /// </summary>
        internal static Size GetSessionSize(Size available)
        {
            int width = Math.Clamp(available.Width, MinSessionDimension, MaxSessionDimension) & ~1;
            int height = Math.Clamp(available.Height, MinSessionDimension, MaxSessionDimension);
            return new Size(width, height);
        }

        private bool DoResizeControl()
        {
            if (Control == null || InterfaceControl == null) return false;

            // Check if controls are being disposed during shutdown
            if (Control.IsDisposed || InterfaceControl.IsDisposed) return false;

            // FitToWindow without automatic resize: control is undocked at a fixed size with scrollbars; don't touch it.
            if (IsLockedAtConnectSize(InterfaceControl.Info))
                return false;

            Runtime.MessageCollector?.AddMessage(MessageClass.DebugMsg,
                $"DoResizeControl - Before: Control.Size={Control.Size}, InterfaceControl.Size={InterfaceControl.Size}, Control.Dock={Control.Dock}");

            // If control is docked, we need to temporarily undock it, resize it, then redock it
            // because WinForms ignores Size assignments on docked controls
            bool wasDocked = Control.Dock == DockStyle.Fill;

            if (wasDocked)
            {
                Control.Dock = DockStyle.None;
            }

            // The control fills InterfaceControl inside its padding (the connection frame); InterfaceControl.Location
            // is where InterfaceControl sits in its own parent, not a position inside it
            Rectangle area = InterfaceControl.DisplayRectangle;
            Control.Location = area.Location;

            if (Control.Size == area.Size || area.Size == Size.Empty)
            {
                // Restore docking if we changed it
                if (wasDocked)
                {
                    Control.Dock = DockStyle.Fill;
                }

                Runtime.MessageCollector?.AddMessage(MessageClass.DebugMsg,
                    $"DoResizeControl - Skipped: Sizes already match or InterfaceControl.Size is empty");
                return false;
            }

            Control.Size = area.Size;

            // Restore docking
            if (wasDocked)
            {
                Control.Dock = DockStyle.Fill;
            }

            Runtime.MessageCollector?.AddMessage(MessageClass.DebugMsg,
                $"DoResizeControl - After: Control.Size={Control.Size}, Control.Dock={Control.Dock}");

            return true;
        }

        protected virtual void UpdateSessionDisplaySettings(uint width, uint height)
        {
            string host = connectionInfo?.Hostname ?? "unknown";
            Runtime.MessageCollector?.AddMessage(MessageClass.DebugMsg,
                $"Dynamic session resize is not supported for RDP client v8; keeping current resolution for '{host}'.");
        }

        public override void Close()
        {
            // Unsubscribe from external/static events to prevent memory leaks
            _frmMain.ResizeEnd -= ResizeEnd;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            if (InterfaceControl != null)
                InterfaceControl.SizeChanged -= InterfaceControl_SizeChanged;
            try
            {
                if (Control is { IsDisposed: false })
                    RdpClient8.OnRemoteDesktopSizeChange -= RdpClient_OnRemoteDesktopSizeChange;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddMessage(MessageClass.DebugMsg, $"RdpProtocol8: error unsubscribing OnRemoteDesktopSizeChange ({ex.Message})");
            }

            _scrollbarFallbackTimer?.Dispose();
            _scrollbarFallbackTimer = null;

            // Clean up debounce timer
            if (_resizeDebounceTimer != null)
            {
                _resizeDebounceTimer.Stop();
                _resizeDebounceTimer.Elapsed -= ResizeDebounceTimer_Elapsed;
                _resizeDebounceTimer.Dispose();
                _resizeDebounceTimer = null;
            }

            base.Close();
        }

    }
}
