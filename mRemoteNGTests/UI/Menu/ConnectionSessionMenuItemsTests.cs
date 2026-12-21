using System.Linq;
using System.Threading;
using System.Windows.Forms;
using mRemoteNG.Connection;
using mRemoteNG.UI.Menu;
using NUnit.Framework;

namespace mRemoteNGTests.UI.Menu
{
    [Apartment(ApartmentState.STA)]
    public class ConnectionSessionMenuItemsTests
    {
        [Test]
        public void ForConnection_NotConnected_HasNoTarget()
        {
            Assert.That(ConnectionSessionMenuItems.ForConnection(new ConnectionInfo()), Is.Null);
            Assert.That(ConnectionSessionMenuItems.ForConnection(null), Is.Null);
        }

        [Test]
        public void ForSelectedTab_NoPanel_HasNoTarget()
        {
            Assert.That(ConnectionSessionMenuItems.ForSelectedTab(null), Is.Null);
        }

        [Test]
        public void Update_NothingConnectedInTheTreeMenu_HidesEveryItem()
        {
            ConnectionSessionMenuItems items = new(() => null, includeDisconnect: false, includeExternalTools: false, keepWhenDisconnected: false);
            using ContextMenuStrip menu = new();
            menu.Items.AddRange(items.Items);

            Assert.That(items.Update(), Is.False);
            Assert.That(items.Items.Where(i => i.Available), Is.Empty);
        }

        [Test]
        public void Update_NothingConnectedInTheConnectionMenu_KeepsReconnectAndDisconnectDisabled()
        {
            ConnectionSessionMenuItems items = new(() => null, includeDisconnect: true, includeExternalTools: true, keepWhenDisconnected: true);
            using ContextMenuStrip menu = new();
            menu.Items.AddRange(items.Items);

            items.Update();

            ToolStripItem[] available = items.Items.Where(i => i.Available).ToArray();
            Assert.That(available, Has.Length.EqualTo(2));
            Assert.That(available.All(i => !i.Enabled), Is.True);
        }

        [Test]
        public void TreeMenuItems_LeaveOutDisconnectAndExternalTools()
        {
            ConnectionSessionMenuItems tree = new(() => null, includeDisconnect: false, includeExternalTools: false, keepWhenDisconnected: false);
            ConnectionSessionMenuItems connectionMenu = new(() => null, includeDisconnect: true, includeExternalTools: true, keepWhenDisconnected: true);

            Assert.That(connectionMenu.Items.Length - tree.Items.Length, Is.EqualTo(2));
            Assert.That(tree.Items.Select(i => i.Text), Does.Not.Contain(mRemoteNG.Resources.Language.Language.Disconnect));
        }
    }
}
