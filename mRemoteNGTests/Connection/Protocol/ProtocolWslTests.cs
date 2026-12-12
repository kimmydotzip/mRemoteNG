using System;
using mRemoteNG.Connection.Protocol.WSL;
using NUnit.Framework;

namespace mRemoteNGTests.Connection.Protocol;

// The WSL protocol puts the Hostname (distribution) and Username fields on the wsl.exe command line. Both come
// from the connections file, so a value must not be able to add arguments ("Ubuntu -e calc.exe") or options.
[TestFixture]
public class ProtocolWslTests
{
    [TestCase("", "", "")]
    [TestCase("localhost", "", "")]
    [TestCase("Ubuntu", "", "-d Ubuntu")]
    [TestCase("Ubuntu-22.04", "", "-d Ubuntu-22.04")]
    [TestCase("Ubuntu", "admin", "-d Ubuntu -u admin")]
    [TestCase("", "admin", "-u admin")]
    [TestCase("  Debian  ", "  root  ", "-d Debian -u root")]
    [TestCase(null, null, "")]
    public void BuildWslArguments_ValidValues(string hostname, string username, string expected)
    {
        Assert.That(ProtocolWSL.BuildWslArguments(hostname, username), Is.EqualTo(expected));
    }

    [TestCase("Ubuntu -e calc.exe")]
    [TestCase("Ubuntu\t--exec\tcalc.exe")]
    [TestCase("Ubuntu\ncalc.exe")]
    [TestCase("--exec")]
    [TestCase("-e")]
    [TestCase("\"-e\"")]
    [TestCase("Ubuntu\" -e \"calc.exe")]
    public void BuildWslArguments_UnsafeDistribution_Throws(string hostname)
    {
        Assert.Throws<ArgumentException>(() => ProtocolWSL.BuildWslArguments(hostname, ""));
    }

    [TestCase("root -e calc.exe")]
    [TestCase("root\tcalc.exe")]
    [TestCase("-e")]
    [TestCase("\"-e\"")]
    public void BuildWslArguments_UnsafeUsername_Throws(string username)
    {
        Assert.Throws<ArgumentException>(() => ProtocolWSL.BuildWslArguments("Ubuntu", username));
    }
}
