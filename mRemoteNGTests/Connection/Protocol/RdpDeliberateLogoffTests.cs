using mRemoteNG.Connection.Protocol.RDP;
using NUnit.Framework;

namespace mRemoteNGTests.Connection.Protocol;

// With "reconnect on disconnect" on, a session the user logged off from must close instead of reconnecting,
// which would log them straight back in. Other disconnects (network, server) still reconnect.
[TestFixture]
public class RdpDeliberateLogoffTests
{
    [TestCase(2, ExpectedResult = true)]   // exDiscReasonAPIInitiatedLogoff
    [TestCase(12, ExpectedResult = true)]  // exDiscReasonLogoffByUser
    [TestCase(0, ExpectedResult = false)]  // exDiscReasonNoInfo, e.g. a network drop
    [TestCase(1, ExpectedResult = false)]  // exDiscReasonAPIInitiatedDisconnect
    [TestCase(3, ExpectedResult = false)]  // exDiscReasonServerIdleTimeout
    [TestCase(5, ExpectedResult = false)]  // exDiscReasonReplacedByOtherConnection
    [TestCase(11, ExpectedResult = false)] // exDiscReasonRpcInitiatedDisconnectByUser
    public bool IsDeliberateLogoff(int extendedDisconnectReason)
    {
        return RdpProtocol.IsDeliberateLogoff(extendedDisconnectReason);
    }
}
