using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.Resources.Language;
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
        private readonly ConnectionSessionMenuItems _items;

        public ConnectionMenu()
        {
            Name = "mMenConnection";
            Size = new System.Drawing.Size(81, 20);

            _items = new ConnectionSessionMenuItems(
                () => ConnectionSessionMenuItems.ForSelectedTab(ActiveConnectionWindow()),
                includeDisconnect: true, includeExternalTools: true, keepWhenDisconnected: true);
            DropDownItems.AddRange(_items.Items);

            // Not updated here: this runs while FrmMain is being constructed, before FrmMain.Default exists.
            DropDownOpening += (_, _) => _items.Update();
            ApplyLanguage();
        }

        public void ApplyLanguage()
        {
            Text = Language._Connection;
            _items.ApplyLanguage();
        }

        /// <summary>The connection panel the menu acts on: the active one, or the last one focused.</summary>
        private static ConnectionWindow ActiveConnectionWindow()
        {
            return FrmMain.Default?.pnlDock?.ActiveDocument as ConnectionWindow ?? TabHelper.Instance.CurrentPanel;
        }
    }
}
