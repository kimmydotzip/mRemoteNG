using System;
using System.Collections.Generic;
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
using mRemoteNG.UI.Tabs;
using mRemoteNG.UI.Window;

namespace mRemoteNG.UI.Menu
{
    /// <summary>
    /// The actions on an open connection: Reconnect, Disconnect, Log off, Fullscreen, SmartSize, View only, the VNC
    /// and SSH actions, PuTTY settings and external tools. Shared by the Connection menu, which acts on the selected
    /// tab, and the connection tree's menu (also shown for favorites), which acts on the selected connection's tab.
    /// Items show for the protocols they apply to, as on the tab menu.
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal sealed class ConnectionSessionMenuItems
    {
        /// <summary>The tab an action applies to and the connection panel it is in.</summary>
        internal sealed record Target(ConnectionWindow Window, ConnectionTab Tab, InterfaceControl InterfaceControl);

        private readonly Func<Target?> _getTarget;
        private readonly bool _includeDisconnect;
        private readonly bool _includeExternalTools;
        private readonly bool _keepWhenDisconnected;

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

        /// <param name="getTarget">The tab to act on, or null when there is none (nothing is connected).</param>
        /// <param name="includeDisconnect">Whether to offer Disconnect; leave it out where the menu has its own.</param>
        /// <param name="includeExternalTools">Whether to offer external tools; leave them out where the menu has its own.</param>
        /// <param name="keepWhenDisconnected">
        /// Whether Reconnect and Disconnect stay, disabled, with nothing connected, so a menu of its own isn't empty.
        /// </param>
        public ConnectionSessionMenuItems(Func<Target?> getTarget, bool includeDisconnect, bool includeExternalTools, bool keepWhenDisconnected)
        {
            _getTarget = getTarget ?? throw new ArgumentNullException(nameof(getTarget));
            _includeDisconnect = includeDisconnect;
            _includeExternalTools = includeExternalTools;
            _keepWhenDisconnected = keepWhenDisconnected;

            _reconnect.Image = Properties.Resources.Refresh_16x;
            _reconnect.Click += (_, _) => Run(target => target.Window.Reconnect());
            // The connection tree's Disconnect has the same red square
            _disconnect.Image = Properties.Resources.Stop_16x;
            _disconnect.Click += (_, _) => Run(target => target.Window.CloseTabMenu());
            _logOff.Click += (_, _) => Run(target => SessionLogOff.Request(target.Tab, target.Window));
            _fullscreen.Image = Properties.Resources.FullScreen_16x;
            _fullscreen.Click += (_, _) => Run(target => target.Window.ToggleFullscreen());
            _smartSize.Image = Properties.Resources.Resize_16x;
            _smartSize.Click += (_, _) => Run(target => target.Window.ToggleSmartSize());
            _viewOnly.Image = Properties.Resources.Monitor_16x;
            _viewOnly.Click += (_, _) => Run(target => target.Window.ToggleViewOnly());
            _refreshScreen.Image = Properties.Resources.Refresh_16x;
            _refreshScreen.Click += (_, _) => Run(target => target.Window.RefreshScreen());
            _sendSpecialKeys.Image = Properties.Resources.ToggleOfficeKeyboardScheme_16x;
            _sendSpecialKeys.DropDownItems.AddRange([_sendCtrlAltDel, _sendCtrlEsc]);
            _sendCtrlAltDel.Click += (_, _) => Run(target => target.Window.SendSpecialKeys(ProtocolVNC.SpecialKeys.CtrlAltDel));
            _sendCtrlEsc.Click += (_, _) => Run(target => target.Window.SendSpecialKeys(ProtocolVNC.SpecialKeys.CtrlEsc));
            _transferFile.Image = Properties.Resources.SyncArrow_16x;
            _transferFile.Click += (_, _) => Run(target => target.Window.TransferFile());
            _puttySettings.Image = Properties.Resources.PuttyConfig;
            _puttySettings.Click += (_, _) => Run(target => target.Window.ShowPuttySettingsDialog());

            List<ToolStripItem> items = [_reconnect];
            if (_includeDisconnect)
                items.Add(_disconnect);
            items.AddRange([_logOff, _sep1, _fullscreen, _smartSize, _viewOnly, _refreshScreen, _sendSpecialKeys, _transferFile, _sep2, _puttySettings]);
            if (_includeExternalTools)
                items.Add(_externalTools);
            Items = items.ToArray();

            ApplyLanguage();
        }

        public ToolStripItem[] Items { get; }

        public void ApplyLanguage()
        {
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

        /// <summary>
        /// The open tab of a connection from the tree, or null when it isn't connected. A connection opened more
        /// than once gives its first tab.
        /// </summary>
        public static Target? ForConnection(ConnectionInfo? connectionInfo)
        {
            if (connectionInfo?.OpenConnections == null)
                return null;

            foreach (ProtocolBase protocol in connectionInfo.OpenConnections)
            {
                InterfaceControl interfaceControl = protocol?.InterfaceControl;
                if (interfaceControl is not { IsDisposed: false })
                    continue;

                if (interfaceControl.FindForm() is ConnectionTab { IsDisposed: false } tab &&
                    tab.DockPanel?.FindForm() is ConnectionWindow { IsDisposed: false } window)
                    return new Target(window, tab, interfaceControl);
            }

            return null;
        }

        /// <summary>The selected tab of a connection panel, or null when it has none.</summary>
        public static Target? ForSelectedTab(ConnectionWindow? window)
        {
            if (window is not { IsDisposed: false })
                return null;

            InterfaceControl interfaceControl = window.GetInterfaceControl();
            ConnectionTab tab = window.GetSelectedConnectionTab();
            return interfaceControl == null || tab == null ? null : new Target(window, tab, interfaceControl);
        }

        /// <summary>Shows the items that apply to the target's protocol, and hides them all when nothing is connected.</summary>
        /// <returns>Whether there is a connection to act on.</returns>
        public bool Update()
        {
            Target? target = _getTarget();
            ProtocolBase protocol = target?.InterfaceControl.Protocol;
            ProtocolType? protocolType = target?.InterfaceControl.Info?.Protocol;
            bool connected = protocol != null;

            _reconnect.Visible = connected || _keepWhenDisconnected;
            _reconnect.Enabled = connected;
            _disconnect.Visible = connected || _keepWhenDisconnected;
            _disconnect.Enabled = connected;
            _logOff.Visible = connected && SessionLogOff.SupportsLogOff(target?.Tab);
            _logOff.Enabled = connected && SessionLogOff.CanLogOff(target?.Tab);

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
            _transferFile.Visible = connected && protocolType is ProtocolType.SSH1 or ProtocolType.SSH2;
            _puttySettings.Visible = protocol is PuttyBase;

            _sep1.Visible = _fullscreen.Visible || _smartSize.Visible || _viewOnly.Visible || _refreshScreen.Visible ||
                            _sendSpecialKeys.Visible || _transferFile.Visible;

            UpdateExternalTools(connected && _includeExternalTools);
            _sep2.Visible = _puttySettings.Visible || _externalTools.Visible;

            return connected;
        }

        private void UpdateExternalTools(bool show)
        {
            for (int i = _externalTools.DropDownItems.Count - 1; i >= 0; i--)
                _externalTools.DropDownItems[i].Dispose();
            _externalTools.DropDownItems.Clear();

            if (!show || Runtime.ExternalToolsService?.ExternalTools == null)
            {
                _externalTools.Visible = false;
                return;
            }

            _externalTools.DropDownItems.AddRange(ExternalToolsMenuBuilder.CreateMenuItems(
                Runtime.ExternalToolsService.ExternalTools,
                (sender, _) => Run(target => target.Window.StartExternalApp(((ToolStripMenuItem)sender)?.Tag as ExternalTool))));
            _externalTools.Visible = _externalTools.DropDownItems.Count > 0;
        }

        /// <summary>
        /// Runs an action on the target's tab. The connection panel's actions work on its selected tab, so a tab
        /// that isn't selected (a favorite connected in the background) is brought to the front first.
        /// </summary>
        private void Run(Action<Target> action)
        {
            Target? target = _getTarget();
            if (target == null || target.Window.IsDisposed || target.Tab.IsDisposed)
                return;

            try
            {
                if (!ReferenceEquals(target.Window.GetSelectedConnectionTab(), target.Tab))
                    target.Tab.Show(target.Tab.DockPanel);

                action(target);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage("Connection action failed (UI.Menu.ConnectionSessionMenuItems)", ex);
            }
        }
    }
}
