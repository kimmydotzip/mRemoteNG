using System;
using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.App;
using mRemoteNG.Connection;
using mRemoteNG.Connection.Protocol;
using mRemoteNG.Connection.Protocol.RDP;
using mRemoteNG.Connection.Protocol.VNC;
using mRemoteNG.Resources.Language;
using mRemoteNG.Tools;
using mRemoteNG.UI.Controls;
using mRemoteNG.UI.Forms;
using mRemoteNG.UI.Tabs;
using mRemoteNG.UI.Window;

namespace mRemoteNG.UI.Menu
{
    /// <summary>
    /// Actions on the selected connection (the active tab of the active connection panel), the same ones its tab
    /// menu offers apart from those about the tab itself. Usable when panel and tab headers are hidden.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public class ConnectionMenu : ToolStripMenuItem
    {
        private readonly ToolStripMenuItem _reconnect = new();
        private readonly ToolStripMenuItem _disconnect = new();
        private readonly ToolStripMenuItem _logOff = new();
        private readonly ToolStripSeparator _sep1 = new();
        private readonly ToolStripMenuItem _fullscreen = new();
        private readonly ToolStripMenuItem _smartSize = new();
        private readonly ToolStripMenuItem _viewOnly = new();
        private readonly ToolStripMenuItem _refreshScreen = new();
        private readonly ToolStripMenuItem _sendSpecialKeys = new();
        private readonly ToolStripMenuItem _sendCtrlAltDel = new();
        private readonly ToolStripMenuItem _sendCtrlEsc = new();
        private readonly ToolStripMenuItem _transferFile = new();
        private readonly ToolStripSeparator _sep2 = new();
        private readonly ToolStripMenuItem _puttySettings = new();
        private readonly ToolStripMenuItem _externalTools = new();

        public ConnectionMenu()
        {
            Name = "mMenConnection";
            Size = new System.Drawing.Size(81, 20);

            _reconnect.Image = Properties.Resources.Refresh_16x;
            _reconnect.Click += (_, _) => Run(window => window.Reconnect());
            _disconnect.Image = Properties.Resources.Remove_16x;
            _disconnect.Click += (_, _) => Run(window => window.CloseTabMenu());
            _logOff.Click += (_, _) => Run(window => SessionLogOff.Request(window.GetSelectedConnectionTab(), window));
            _fullscreen.Image = Properties.Resources.FullScreen_16x;
            _fullscreen.Click += (_, _) => Run(window => window.ToggleFullscreen());
            _smartSize.Image = Properties.Resources.Resize_16x;
            _smartSize.Click += (_, _) => Run(window => window.ToggleSmartSize());
            _viewOnly.Image = Properties.Resources.Monitor_16x;
            _viewOnly.Click += (_, _) => Run(window => window.ToggleViewOnly());
            _refreshScreen.Image = Properties.Resources.Refresh_16x;
            _refreshScreen.Click += (_, _) => Run(window => window.RefreshScreen());
            _sendSpecialKeys.Image = Properties.Resources.ToggleOfficeKeyboardScheme_16x;
            _sendSpecialKeys.DropDownItems.AddRange([_sendCtrlAltDel, _sendCtrlEsc]);
            _sendCtrlAltDel.Click += (_, _) => Run(window => window.SendSpecialKeys(ProtocolVNC.SpecialKeys.CtrlAltDel));
            _sendCtrlEsc.Click += (_, _) => Run(window => window.SendSpecialKeys(ProtocolVNC.SpecialKeys.CtrlEsc));
            _transferFile.Image = Properties.Resources.SyncArrow_16x;
            _transferFile.Click += (_, _) => Run(window => window.TransferFile());
            _puttySettings.Image = Properties.Resources.PuttyConfig;
            _puttySettings.Click += (_, _) => Run(window => window.ShowPuttySettingsDialog());

            DropDownItems.AddRange(
            [
                _reconnect, _disconnect, _logOff, _sep1,
                _fullscreen, _smartSize, _viewOnly, _refreshScreen, _sendSpecialKeys, _transferFile, _sep2,
                _puttySettings, _externalTools
            ]);

            // Not updated here: this runs while FrmMain is being constructed, before FrmMain.Default exists.
            DropDownOpening += (_, _) => UpdateItems();
            ApplyLanguage();
        }

        public void ApplyLanguage()
        {
            Text = Language._Connection;
            _reconnect.Text = Language.Reconnect;
            _disconnect.Text = Language.Disconnect;
            _logOff.Text = Language.LogOff;
            _fullscreen.Text = Language.Fullscreen;
            _smartSize.Text = Language.SmartSize;
            _viewOnly.Text = Language.ViewOnly;
            _refreshScreen.Text = Language.RefreshScreen;
            _sendSpecialKeys.Text = Language.SendSpecialKeys;
            _sendCtrlAltDel.Text = Language.CtrlAltDel;
            _sendCtrlEsc.Text = Language.CtrlEsc;
            _transferFile.Text = Language.TransferFile;
            _puttySettings.Text = Language.PuttySettings;
            _externalTools.Text = Language._Tools;
        }

        /// <summary>The connection panel the menu acts on: the active one, or the last one focused.</summary>
        private static ConnectionWindow ActiveConnectionWindow()
        {
            return FrmMain.Default?.pnlDock?.ActiveDocument as ConnectionWindow ?? TabHelper.Instance.CurrentPanel;
        }

        private static void Run(Action<ConnectionWindow> action)
        {
            ConnectionWindow window = ActiveConnectionWindow();
            if (window == null || window.IsDisposed)
                return;

            try
            {
                action(window);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage("Connection menu action failed (UI.Menu.ConnectionMenu)", ex);
            }
        }

        /// <summary>Shows the items that apply to the selected connection's protocol, as its tab menu does.</summary>
        private void UpdateItems()
        {
            ConnectionWindow window = ActiveConnectionWindow();
            InterfaceControl interfaceControl = window is { IsDisposed: false } ? window.GetInterfaceControl() : null;
            ProtocolBase protocol = interfaceControl?.Protocol;
            ProtocolType? protocolType = interfaceControl?.Info?.Protocol;
            bool connected = protocol != null;

            _reconnect.Enabled = connected;
            _disconnect.Enabled = connected;

            ConnectionTab tab = window?.GetSelectedConnectionTab();
            _logOff.Visible = connected && SessionLogOff.SupportsLogOff(tab);
            _logOff.Enabled = connected && SessionLogOff.CanLogOff(tab);

            RdpProtocol rdp = protocol as RdpProtocol;
            ProtocolVNC vnc = protocol as ProtocolVNC;

            _fullscreen.Visible = rdp != null;
            _fullscreen.Checked = rdp?.Fullscreen == true;
            _smartSize.Visible = rdp != null || vnc != null;
            _smartSize.Checked = rdp?.SmartSize == true;
            _viewOnly.Visible = protocol is ISupportsViewOnly;
            _viewOnly.Checked = protocol is ISupportsViewOnly viewOnly && viewOnly.ViewOnly;
            _refreshScreen.Visible = vnc != null;
            _sendSpecialKeys.Visible = vnc != null;
            _transferFile.Visible = protocolType is ProtocolType.SSH1 or ProtocolType.SSH2;
            _puttySettings.Visible = protocol is PuttyBase;

            _sep1.Visible = _fullscreen.Visible || _smartSize.Visible || _viewOnly.Visible || _refreshScreen.Visible ||
                            _sendSpecialKeys.Visible || _transferFile.Visible;

            UpdateExternalTools(connected);
            _sep2.Visible = _puttySettings.Visible || _externalTools.Visible;
        }

        private void UpdateExternalTools(bool connected)
        {
            for (int i = _externalTools.DropDownItems.Count - 1; i >= 0; i--)
                _externalTools.DropDownItems[i].Dispose();
            _externalTools.DropDownItems.Clear();

            if (!connected || Runtime.ExternalToolsService?.ExternalTools == null)
            {
                _externalTools.Visible = false;
                return;
            }

            _externalTools.DropDownItems.AddRange(ExternalToolsMenuBuilder.CreateMenuItems(
                Runtime.ExternalToolsService.ExternalTools,
                (sender, _) => Run(w => w.StartExternalApp(((ToolStripMenuItem)sender)?.Tag as ExternalTool))));
            _externalTools.Visible = _externalTools.DropDownItems.Count > 0;
        }
    }
}
