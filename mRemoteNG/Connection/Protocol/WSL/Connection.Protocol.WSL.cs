using System;
using System.Drawing;
using System.IO;
using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.App;
using mRemoteNG.Messages;
using mRemoteNG.Resources.Language;

namespace mRemoteNG.Connection.Protocol.WSL
{
    [SupportedOSPlatform("windows")]
    public class ProtocolWSL(ConnectionInfo connectionInfo) : ProtocolBase
    {
        #region Private Fields

        private IntPtr _handle;
        private readonly ConnectionInfo _connectionInfo = connectionInfo;
        private ConsoleControl.ConsoleControl _consoleControl;

        #endregion

        #region Public Methods

        public override bool Connect()
        {
            try
            {
                // Check if WSL is installed
                if (!IsWslInstalled())
                {
                    Runtime.MessageCollector?.AddMessage(MessageClass.ErrorMsg, 
                        "WSL is not installed on this system. Please install WSL to use this protocol.", true);
                    return false;
                }

                Runtime.MessageCollector?.AddMessage(MessageClass.InformationMsg, 
                    "Attempting to start WSL session.", true);

                _consoleControl = new ConsoleControl.ConsoleControl
                {
                    Dock = DockStyle.Fill,
                    BackColor = ColorTranslator.FromHtml("#300A24"), // Ubuntu terminal color
                    ForeColor = Color.White,
                    IsInputEnabled = true,
                    Padding = new Padding(0, 20, 0, 0)
                };

                // Path to wsl.exe
                string wslExe = @"C:\Windows\System32\wsl.exe";
                
                // Build arguments based on connection info
                string arguments = BuildWslArguments(_connectionInfo.Hostname, _connectionInfo.Username);

                _consoleControl.StartProcess(wslExe, arguments);

                while (!_consoleControl.IsHandleCreated) break;
                _handle = _consoleControl.Handle;
                NativeMethods.SetParent(_handle, InterfaceControl.Handle);

                Resize(this, new EventArgs());
                base.Connect();
                return true;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddExceptionMessage(Language.ConnectionFailed, ex);
                return false;
            }
        }

        private bool IsWslInstalled()
        {
            try
            {
                // Check if wsl.exe exists
                string wslPath = @"C:\Windows\System32\wsl.exe";
                if (!File.Exists(wslPath))
                {
                    return false;
                }

                // Additional check: Try to execute wsl.exe --status to verify it's properly installed
                // For now, just check if the file exists
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Builds the wsl.exe arguments: the hostname is the distribution, the username the Linux user.
        /// Both come from the connections file, which is routinely shared and imported, so each must stay a
        /// single argument: a hostname such as "Ubuntu -e calc.exe" would otherwise run a program. Values that
        /// could be read as more than one argument, or as an option, are refused rather than cleaned up.
        /// </summary>
        internal static string BuildWslArguments(string rawHostname, string rawUsername)
        {
            string hostname = (rawHostname ?? string.Empty).Trim();
            string username = (rawUsername ?? string.Empty).Trim();
            string arguments = "";

            // WSL doesn't use localhost as a distribution name: it means the default distribution
            if (hostname.Length > 0 && !hostname.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            {
                // The offending value is deliberately not echoed: it may carry control characters into the log
                if (!IsSafeWslToken(hostname))
                    throw new ArgumentException("Refusing to start WSL session: the distribution name contains characters that are not allowed.");

                arguments = $"-d {hostname}";
            }

            if (username.Length > 0)
            {
                if (!IsSafeWslToken(username))
                    throw new ArgumentException("Refusing to start WSL session: the username contains characters that are not allowed.");

                arguments += $" -u {username}";
            }

            return arguments.Trim();
        }

        /// <summary>
        /// True only for a value that reaches wsl.exe as one argument that isn't an option: no whitespace,
        /// control characters or double quotes (argument parsing strips quotes, so they could hide a leading
        /// '-'), and no leading '-'. The same rule the Terminal protocol applies to ssh.exe.
        /// </summary>
        private static bool IsSafeWslToken(string value)
        {
            if (string.IsNullOrEmpty(value) || value[0] == '-')
                return false;

            foreach (char c in value)
            {
                if (char.IsWhiteSpace(c) || char.IsControl(c) || c == '"')
                    return false;
            }

            return true;
        }

        public override void Focus()
        {
            try
            {
                NativeMethods.SetForegroundWindow(_handle);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage(Language.IntAppFocusFailed, ex);
            }
        }

        protected override void Resize(object sender, EventArgs e)
        {
            try
            {
                if (InterfaceControl.Size == Size.Empty) return;
                // Use ClientRectangle to account for padding (for connection frame color)
                Rectangle clientRect = InterfaceControl.ClientRectangle;
                NativeMethods.MoveWindow(_handle, 
                                         clientRect.X - SystemInformation.FrameBorderSize.Width,
                                         clientRect.Y - (SystemInformation.CaptionHeight + SystemInformation.FrameBorderSize.Height),
                                         clientRect.Width + SystemInformation.FrameBorderSize.Width * 2,
                                         clientRect.Height + SystemInformation.CaptionHeight +
                                         SystemInformation.FrameBorderSize.Height * 2, true);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage(Language.IntAppResizeFailed, ex);
            }
        }

        #endregion

        #region Enumerations

        public enum Defaults
        {
            Port = 0 // WSL doesn't use a traditional port
        }

        #endregion
    }
}
