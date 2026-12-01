using System.Runtime.Versioning;
using mRemoteNG.App;
using mRemoteNG.Tools;
using NUnit.Framework;

namespace mRemoteNGTests.Tools
{
    /// <summary>
    /// Covers the parts of <see cref="CaptureProtectionService"/> that don't need real windows: the mode to
    /// display-affinity mapping, the OS build fallback and the fail-closed decision. Applying the affinity
    /// to windows is covered by the manual checklist in docs/capture-protection-testing.md.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public class CaptureProtectionServiceTests
    {
        [TestCase(CaptureProtectionMode.Off, NativeMethods.WDA_NONE)]
        [TestCase(CaptureProtectionMode.Black, NativeMethods.WDA_MONITOR)]
        [TestCase(CaptureProtectionMode.Hidden, NativeMethods.WDA_EXCLUDEFROMCAPTURE)]
        public void ToAffinity_MapsModeToDisplayAffinity(CaptureProtectionMode mode, uint expectedAffinity)
        {
            Assert.That(CaptureProtectionService.ToAffinity(mode), Is.EqualTo(expectedAffinity));
        }

        [Test]
        public void ToAffinity_UndefinedMode_IsNone()
        {
            Assert.That(CaptureProtectionService.ToAffinity((CaptureProtectionMode)42), Is.EqualTo(NativeMethods.WDA_NONE));
        }

        [Test]
        public void AffinityConstants_MatchWindowsValues()
        {
            Assert.Multiple(() =>
            {
                Assert.That(NativeMethods.WDA_NONE, Is.EqualTo(0x00u));
                Assert.That(NativeMethods.WDA_MONITOR, Is.EqualTo(0x01u));
                Assert.That(NativeMethods.WDA_EXCLUDEFROMCAPTURE, Is.EqualTo(0x11u));
            });
        }

        [TestCase(17763)] // Windows 10 1809, the oldest build mRemoteNG supports
        [TestCase(19041 - 1)]
        public void ResolveEffectiveMode_HiddenBeforeBuild19041_FallsBackToBlack(int osBuild)
        {
            Assert.That(CaptureProtectionService.ResolveEffectiveMode(CaptureProtectionMode.Hidden, osBuild),
                Is.EqualTo(CaptureProtectionMode.Black));
        }

        [TestCase(19041)] // Windows 10 2004
        [TestCase(22631)] // Windows 11 23H2
        [TestCase(26100)] // Windows 11 24H2
        public void ResolveEffectiveMode_HiddenFromBuild19041_StaysHidden(int osBuild)
        {
            Assert.That(CaptureProtectionService.ResolveEffectiveMode(CaptureProtectionMode.Hidden, osBuild),
                Is.EqualTo(CaptureProtectionMode.Hidden));
        }

        [TestCase(CaptureProtectionMode.Off, 17763)]
        [TestCase(CaptureProtectionMode.Off, 26100)]
        [TestCase(CaptureProtectionMode.Black, 17763)]
        [TestCase(CaptureProtectionMode.Black, 26100)]
        public void ResolveEffectiveMode_OffAndBlack_AreUnchangedOnAnyBuild(CaptureProtectionMode mode, int osBuild)
        {
            Assert.That(CaptureProtectionService.ResolveEffectiveMode(mode, osBuild), Is.EqualTo(mode));
        }

        [Test]
        public void ResolveEffectiveMode_UndefinedMode_IsOff()
        {
            Assert.That(CaptureProtectionService.ResolveEffectiveMode((CaptureProtectionMode)42, 26100),
                Is.EqualTo(CaptureProtectionMode.Off));
        }

        [TestCase(false, CaptureProtectionMode.Black, false, ExpectedResult = false)]
        [TestCase(true, CaptureProtectionMode.Off, false, ExpectedResult = false)]
        [TestCase(true, CaptureProtectionMode.Black, true, ExpectedResult = false)]
        [TestCase(true, CaptureProtectionMode.Hidden, true, ExpectedResult = false)]
        [TestCase(true, CaptureProtectionMode.Black, false, ExpectedResult = true)]
        [TestCase(true, CaptureProtectionMode.Hidden, false, ExpectedResult = true)]
        public bool ShouldBlockConnections_OnlyWhenFailClosedAndProtectionRequestedButNotConfirmed(
            bool failClosed, CaptureProtectionMode requested, bool confirmed)
        {
            return CaptureProtectionService.ShouldBlockConnections(failClosed, requested, confirmed);
        }
    }
}
