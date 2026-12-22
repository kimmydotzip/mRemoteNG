using System.Drawing;
using System.Windows.Forms;
using mRemoteNG.Connection.Protocol.RDP;
using NUnit.Framework;

namespace mRemoteNGTests.Connection.Protocol
{
    public class RdpSessionSizeTests
    {
        [TestCase(1920, 1080, 1920, 1080)]
        [TestCase(2556, 1300, 2556, 1300)]
        public void GetSessionSize_EvenWidthInRange_IsUnchanged(int width, int height, int expectedWidth, int expectedHeight)
        {
            Assert.That(RdpProtocol8.GetSessionSize(new Size(width, height)), Is.EqualTo(new Size(expectedWidth, expectedHeight)));
        }

        [TestCase(2557, 1301, 2556, 1301)]
        [TestCase(1001, 701, 1000, 701)]
        public void GetSessionSize_OddWidth_LosesAPixelSoTheSessionFitsThePanel(int width, int height, int expectedWidth, int expectedHeight)
        {
            Assert.That(RdpProtocol8.GetSessionSize(new Size(width, height)), Is.EqualTo(new Size(expectedWidth, expectedHeight)));
        }

        [TestCase(0, 0, 200, 200)]
        [TestCase(150, 199, 200, 200)]
        [TestCase(9000, 9000, 8192, 8192)]
        public void GetSessionSize_OutsideTheChannelLimits_IsClamped(int width, int height, int expectedWidth, int expectedHeight)
        {
            Assert.That(RdpProtocol8.GetSessionSize(new Size(width, height)), Is.EqualTo(new Size(expectedWidth, expectedHeight)));
        }

        [Test]
        public void GetSizeWithRoomForScrollbars_FitsTheSessionNextToBothScrollbars()
        {
            Size panel = new(3429, 1332);
            Size session = RdpProtocol8.GetSessionSize(panel);
            Size enlarged = RdpProtocol8.GetSizeWithRoomForScrollbars(panel);

            Assert.That(enlarged.Width - SystemInformation.VerticalScrollBarWidth, Is.GreaterThanOrEqualTo(session.Width));
            Assert.That(enlarged.Height - SystemInformation.HorizontalScrollBarHeight, Is.GreaterThanOrEqualTo(session.Height));
        }

        [TestCase(201)]
        [TestCase(1919)]
        [TestCase(8191)]
        public void GetSessionSize_Width_IsAlwaysEven(int width)
        {
            Assert.That(RdpProtocol8.GetSessionSize(new Size(width, 800)).Width % 2, Is.Zero);
        }
    }
}
