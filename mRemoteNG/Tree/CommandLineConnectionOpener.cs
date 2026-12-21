using System;
using System.Runtime.Versioning;
using mRemoteNG.Connection;
using mRemoteNG.Messages;
using mRemoteNG.Resources.Language;
using mRemoteNG.Tools.Cmdline;
using mRemoteNG.UI.Controls.ConnectionTree;

namespace mRemoteNG.Tree
{
    /// <summary>Opens the connection named by the /connect command line switch, once.</summary>
    [SupportedOSPlatform("windows")]
    public class CommandLineConnectionOpener : IConnectionTreeDelegate
    {
        private readonly IConnectionInitiator _connectionInitiator;
        private readonly MessageCollector _messageCollector;

        public CommandLineConnectionOpener(IConnectionInitiator connectionInitiator, MessageCollector messageCollector)
        {
            _connectionInitiator = connectionInitiator ?? throw new ArgumentNullException(nameof(connectionInitiator));
            _messageCollector = messageCollector ?? throw new ArgumentNullException(nameof(messageCollector));
        }

        public void Execute(IConnectionTree connectionTree)
        {
            string? target = CommandLineConnection.PendingTarget;
            if (string.IsNullOrWhiteSpace(target))
                return;
            // Only once: the tree runs this again whenever the connections are reloaded
            CommandLineConnection.PendingTarget = null;

            switch (CommandLineConnection.Find(connectionTree.GetRootConnectionNode(), target, out ConnectionInfo? match, out int matchCount))
            {
                case CommandLineConnection.LookupResult.Found:
                    _messageCollector.AddMessage(MessageClass.DebugMsg, $"Cmdline arg: opening connection {CommandLineConnection.GetPath(match!)}");
                    _connectionInitiator.OpenConnection(match!);
                    break;
                case CommandLineConnection.LookupResult.Ambiguous:
                    _messageCollector.AddMessage(MessageClass.WarningMsg, string.Format(Language.CommandLineConnectionAmbiguous, matchCount, target));
                    break;
                default:
                    _messageCollector.AddMessage(MessageClass.WarningMsg, string.Format(Language.CommandLineConnectionNotFound, target));
                    break;
            }
        }
    }
}
