using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using mRemoteNG.Connection;
using mRemoteNG.Container;
using mRemoteNG.Tree.Root;

namespace mRemoteNG.Tools.Cmdline
{
    /// <summary>
    /// The /connect (or /x) command line switch: opens one connection from the connections file
    /// once the connection tree has loaded, by name or by its folder path such as Work/Servers/DC01.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static class CommandLineConnection
    {
        public enum LookupResult
        {
            Found,
            NotFound,
            Ambiguous
        }

        private const char PathSeparator = '/';

        // Identifies a /connect request sent to an already running instance with WM_COPYDATA ("mRNG")
        private static readonly IntPtr CopyDataId = new(0x6D524E47);
        private const int WM_COPYDATA = 0x004A;

        /// <summary>The connection asked for on the command line, waiting for the connection tree to load.</summary>
        public static string? PendingTarget { get; set; }

        /// <summary>
        /// Returns the value of /connect or /x (also with - or --, and with the value after a space, : or =),
        /// or null when neither is given. The value is kept as it is, so names may contain : or =.
        /// </summary>
        public static string? ReadTarget(IEnumerable<string> args)
        {
            string[] arguments = args?.ToArray() ?? [];
            for (int i = 0; i < arguments.Length; i++)
            {
                string argument = arguments[i];
                string switchText = argument.TrimStart('/', '-');
                if (switchText.Length == argument.Length || argument.StartsWith("---", StringComparison.Ordinal))
                    continue;

                int valueStart = switchText.IndexOfAny([':', '=']);
                string name = valueStart < 0 ? switchText : switchText.Substring(0, valueStart);
                if (!name.Equals("connect", StringComparison.OrdinalIgnoreCase) &&
                    !name.Equals("x", StringComparison.OrdinalIgnoreCase))
                    continue;

                string value = valueStart >= 0
                    ? switchText.Substring(valueStart + 1)
                    : i + 1 < arguments.Length ? arguments[i + 1] : "";
                value = value.Trim().Trim('"', '\'').Trim();
                return value.Length == 0 ? null : value;
            }

            return null;
        }

        /// <summary>
        /// Finds the connection the target names: its full folder path under the root (Work/Servers/DC01),
        /// or else its name alone. Folders are never matched. Comparisons ignore case.
        /// </summary>
        public static LookupResult Find(ContainerInfo root, string target, out ConnectionInfo? match, out int matchCount)
        {
            match = null;
            matchCount = 0;
            if (root == null || string.IsNullOrWhiteSpace(target))
                return LookupResult.NotFound;

            string wanted = target.Trim().Trim(PathSeparator);
            List<ConnectionInfo> connections = root.GetRecursiveChildList()
                                                   .Where(node => node is not ContainerInfo)
                                                   .ToList();

            List<ConnectionInfo> matches = [];
            if (wanted.Contains(PathSeparator))
                matches = connections.Where(c => string.Equals(GetPath(c), wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            // A name may itself contain a slash, so fall back to names when no path matches
            if (matches.Count == 0)
                matches = connections.Where(c => string.Equals(c.Name?.Trim(), wanted, StringComparison.OrdinalIgnoreCase)).ToList();

            matchCount = matches.Count;
            if (matches.Count == 0)
                return LookupResult.NotFound;
            if (matches.Count > 1)
                return LookupResult.Ambiguous;

            match = matches[0];
            return LookupResult.Found;
        }

        /// <summary>The connection's folder path below the root node, such as Work/Servers/DC01.</summary>
        public static string GetPath(ConnectionInfo connection)
        {
            List<string> names = [];
            for (ConnectionInfo? node = connection; node != null && node is not RootNodeInfo; node = node.Parent)
                names.Insert(0, node.Name?.Trim() ?? "");
            return string.Join(PathSeparator, names);
        }

        /// <summary>Hands a /connect target to the running instance's main window. Returns whether it was taken.</summary>
        public static bool SendToRunningInstance(IntPtr mainWindowHandle, string target)
        {
            if (mainWindowHandle == IntPtr.Zero || string.IsNullOrEmpty(target))
                return false;

            IntPtr text = Marshal.StringToHGlobalUni(target);
            try
            {
                COPYDATASTRUCT data = new()
                {
                    dwData = CopyDataId,
                    cbData = (target.Length + 1) * sizeof(char),
                    lpData = text
                };
                return SendMessage(mainWindowHandle, WM_COPYDATA, IntPtr.Zero, ref data) != IntPtr.Zero;
            }
            finally
            {
                Marshal.FreeHGlobal(text);
            }
        }

        /// <summary>
        /// Reads a /connect target sent by <see cref="SendToRunningInstance"/>. Returns null for any other
        /// WM_COPYDATA message, so the caller leaves those alone.
        /// </summary>
        public static string? ReadCopyData(int msg, IntPtr lParam)
        {
            if (msg != WM_COPYDATA || lParam == IntPtr.Zero)
                return null;

            COPYDATASTRUCT data = Marshal.PtrToStructure<COPYDATASTRUCT>(lParam);
            // Target names are short; refuse anything that isn't a sensible size
            if (data.dwData != CopyDataId || data.lpData == IntPtr.Zero || data.cbData <= 0 || data.cbData > 64 * 1024)
                return null;

            string target = Marshal.PtrToStringUni(data.lpData, data.cbData / sizeof(char)).TrimEnd('\0').Trim();
            return target.Length == 0 ? null : target;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct COPYDATASTRUCT
        {
            public IntPtr dwData;
            public int cbData;
            public IntPtr lpData;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref COPYDATASTRUCT lParam);
    }
}
