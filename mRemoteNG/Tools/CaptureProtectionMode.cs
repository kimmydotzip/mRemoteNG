namespace mRemoteNG.Tools
{
    /// <summary>
    /// How mRemoteNG's windows appear in screenshots, screen recordings and screen sharing on this computer.
    /// </summary>
    public enum CaptureProtectionMode
    {
        /// <summary>Windows are captured normally.</summary>
        Off = 0,

        /// <summary>Windows show as black rectangles in captures (WDA_MONITOR).</summary>
        Black = 1,

        /// <summary>
        /// Windows are left out of captures (WDA_EXCLUDEFROMCAPTURE). Needs Windows 10 2004 (build 19041)
        /// or later; on older builds <see cref="Black"/> is used instead.
        /// </summary>
        Hidden = 2,
    }
}
