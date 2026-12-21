using System.Linq;
using System.Windows.Forms;
using mRemoteNG.Connection;
using mRemoteNG.Container;
using mRemoteNG.Messages;
using mRemoteNG.Tools.Cmdline;
using mRemoteNG.Tree;
using mRemoteNG.Tree.Root;
using mRemoteNG.UI.Controls.ConnectionTree;
using NSubstitute;
using NUnit.Framework;

namespace mRemoteNGTests.Tools.Cmdline
{
    public class CommandLineConnectionTests
    {
        private RootNodeInfo _root;
        private ConnectionInfo _workDc01;
        private ConnectionInfo _labDc01;
        private ConnectionInfo _web;
        private ConnectionInfo _hostWithPort;

        [SetUp]
        public void SetUp()
        {
            CommandLineConnection.PendingTarget = null;

            // Connections
            //   Work / Servers / DC01
            //   Lab / DC01
            //   Web
            //   host:3389
            //   Folder (a folder, never opened)
            _root = new RootNodeInfo(RootNodeType.Connection);
            ContainerInfo work = new() { Name = "Work" };
            ContainerInfo servers = new() { Name = "Servers" };
            ContainerInfo lab = new() { Name = "Lab" };
            _workDc01 = new ConnectionInfo { Name = "DC01" };
            _labDc01 = new ConnectionInfo { Name = "DC01" };
            _web = new ConnectionInfo { Name = "Web" };
            _hostWithPort = new ConnectionInfo { Name = "host:3389" };
            _root.AddChild(work);
            work.AddChild(servers);
            servers.AddChild(_workDc01);
            _root.AddChild(lab);
            lab.AddChild(_labDc01);
            _root.AddChild(_web);
            _root.AddChild(_hostWithPort);
            _root.AddChild(new ContainerInfo { Name = "Folder" });
        }

        [TearDown]
        public void TearDown() => CommandLineConnection.PendingTarget = null;

        [TestCase("/connect", "Web")]
        [TestCase("-connect", "Web")]
        [TestCase("--connect", "Web")]
        [TestCase("/CONNECT", "Web")]
        [TestCase("/x", "Web")]
        [TestCase("/connect", "Work/Servers/DC01")]
        [TestCase("/connect", "host:3389")]
        [TestCase("/connect", "name=with=equals")]
        public void ReadTarget_SwitchFollowedByValue_ReturnsTheValueUnchanged(string argument, string value)
        {
            Assert.That(CommandLineConnection.ReadTarget(new[] { "mRemoteNG.exe", argument, value }), Is.EqualTo(value));
        }

        [TestCase("/connect:Web", "Web")]
        [TestCase("/connect=Web", "Web")]
        [TestCase("/x:\"Work/Servers/DC01\"", "Work/Servers/DC01")]
        [TestCase("/connect:host:3389", "host:3389")]
        public void ReadTarget_SwitchWithAttachedValue_ReturnsTheValue(string argument, string value)
        {
            Assert.That(CommandLineConnection.ReadTarget(new[] { "mRemoteNG.exe", argument }), Is.EqualTo(value));
        }

        [Test]
        public void ReadTarget_WorksNextToOtherSwitches()
        {
            string[] args = { "mRemoteNG.exe", "/c", "connections.xml", "/norc", "/connect", "Web" };
            Assert.That(CommandLineConnection.ReadTarget(args), Is.EqualTo("Web"));
        }

        [TestCase]
        [TestCase("/connect")]
        [TestCase("/connect", "  ")]
        [TestCase("/c", "connections.xml")]
        [TestCase("/connection", "Web")]
        [TestCase("connect", "Web")]
        public void ReadTarget_NoUsableSwitch_ReturnsNull(params string[] args)
        {
            Assert.That(CommandLineConnection.ReadTarget(new[] { "mRemoteNG.exe" }.Concat(args)), Is.Null);
        }

        [TestCase("Web")]
        [TestCase("web")]
        [TestCase(" Web ")]
        public void Find_UniqueName_FindsTheConnection(string target)
        {
            Assert.That(CommandLineConnection.Find(_root, target, out ConnectionInfo match, out _), Is.EqualTo(CommandLineConnection.LookupResult.Found));
            Assert.That(match, Is.SameAs(_web));
        }

        [TestCase("Work/Servers/DC01")]
        [TestCase("work/servers/dc01")]
        [TestCase("/Work/Servers/DC01/")]
        public void Find_FolderPath_PicksTheConnectionInThatFolder(string target)
        {
            Assert.That(CommandLineConnection.Find(_root, target, out ConnectionInfo match, out _), Is.EqualTo(CommandLineConnection.LookupResult.Found));
            Assert.That(match, Is.SameAs(_workDc01));
        }

        [Test]
        public void Find_NameUsedTwice_IsAmbiguousAndReturnsNothing()
        {
            Assert.That(CommandLineConnection.Find(_root, "DC01", out ConnectionInfo match, out int count), Is.EqualTo(CommandLineConnection.LookupResult.Ambiguous));
            Assert.That(match, Is.Null);
            Assert.That(count, Is.EqualTo(2));
        }

        [TestCase("Nope")]
        [TestCase("Folder")]
        [TestCase("Work/DC01")]
        [TestCase("Work")]
        public void Find_NoConnectionMatches_IsNotFound(string target)
        {
            Assert.That(CommandLineConnection.Find(_root, target, out ConnectionInfo match, out _), Is.EqualTo(CommandLineConnection.LookupResult.NotFound));
            Assert.That(match, Is.Null);
        }

        [Test]
        public void Find_NameContainingASlash_FallsBackToTheName()
        {
            ConnectionInfo slashed = new() { Name = "a/b" };
            _root.AddChild(slashed);

            Assert.That(CommandLineConnection.Find(_root, "a/b", out ConnectionInfo match, out _), Is.EqualTo(CommandLineConnection.LookupResult.Found));
            Assert.That(match, Is.SameAs(slashed));
        }

        [Test]
        public void GetPath_ReturnsFoldersBelowTheRoot()
        {
            Assert.That(CommandLineConnection.GetPath(_workDc01), Is.EqualTo("Work/Servers/DC01"));
        }

        [Test]
        public void Opener_OpensTheConnectionOnceAndClearsTheRequest()
        {
            IConnectionInitiator initiator = Substitute.For<IConnectionInitiator>();
            IConnectionTree tree = Substitute.For<IConnectionTree>();
            tree.GetRootConnectionNode().Returns(_root);
            CommandLineConnectionOpener opener = new(initiator, new MessageCollector());
            CommandLineConnection.PendingTarget = "Work/Servers/DC01";

            opener.Execute(tree);
            // The tree runs its post setup actions again when the connections are reloaded
            opener.Execute(tree);

            initiator.Received(1).OpenConnection(_workDc01);
            initiator.ReceivedWithAnyArgs(1).OpenConnection(default(ConnectionInfo));
            Assert.That(CommandLineConnection.PendingTarget, Is.Null);
        }

        [TestCase("DC01")]
        [TestCase("Nope")]
        public void Opener_AmbiguousOrMissingTarget_WarnsAndOpensNothing(string target)
        {
            IConnectionInitiator initiator = Substitute.For<IConnectionInitiator>();
            IConnectionTree tree = Substitute.For<IConnectionTree>();
            tree.GetRootConnectionNode().Returns(_root);
            MessageCollector messages = new();
            CommandLineConnection.PendingTarget = target;

            new CommandLineConnectionOpener(initiator, messages).Execute(tree);

            initiator.DidNotReceiveWithAnyArgs().OpenConnection(default(ConnectionInfo));
            Assert.That(messages.Messages.Count(m => m.Class == MessageClass.WarningMsg), Is.EqualTo(1));
            Assert.That(CommandLineConnection.PendingTarget, Is.Null);
        }

        [Test]
        public void Opener_NothingRequested_DoesNothing()
        {
            IConnectionInitiator initiator = Substitute.For<IConnectionInitiator>();
            IConnectionTree tree = Substitute.For<IConnectionTree>();
            MessageCollector messages = new();

            new CommandLineConnectionOpener(initiator, messages).Execute(tree);

            initiator.DidNotReceiveWithAnyArgs().OpenConnection(default(ConnectionInfo));
            Assert.That(messages.Messages, Is.Empty);
        }

        [Test]
        public void SendToRunningInstance_DeliversTheTargetToTheWindow()
        {
            using ReceivingWindow window = new();

            bool taken = CommandLineConnection.SendToRunningInstance(window.Handle, "Work/Servers/DC01");

            Assert.That(taken, Is.True);
            Assert.That(window.Received, Is.EqualTo("Work/Servers/DC01"));
        }

        [Test]
        public void ReadCopyData_OtherMessage_ReturnsNull()
        {
            Assert.That(CommandLineConnection.ReadCopyData(0x0010, System.IntPtr.Zero), Is.Null);
        }

        private sealed class ReceivingWindow : NativeWindow, System.IDisposable
        {
            public string Received { get; private set; }

            public ReceivingWindow() => CreateHandle(new CreateParams());

            protected override void WndProc(ref System.Windows.Forms.Message m)
            {
                string target = CommandLineConnection.ReadCopyData(m.Msg, m.LParam);
                if (target != null)
                {
                    Received = target;
                    m.Result = new System.IntPtr(1);
                    return;
                }

                base.WndProc(ref m);
            }

            public void Dispose() => DestroyHandle();
        }
    }
}
