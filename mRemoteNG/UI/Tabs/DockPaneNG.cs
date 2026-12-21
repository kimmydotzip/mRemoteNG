using System.Drawing;
using System.Runtime.Versioning;
using WeifenLuo.WinFormsUI.Docking;
using WeifenLuo.WinFormsUI.ThemeVS2013;

namespace mRemoteNG.UI.Tabs
{
    /// <summary>
    /// The theme's pane, except that a document pane whose tab strip is hidden (see
    /// <see cref="DockPaneStripNG.IsSingleTabHidden"/>) gives its whole area to the content. The theme insets the
    /// content to show a one pixel outline on the left, right and bottom, which with no tab strip above it frames
    /// the content twice over: once for the panel and once for the connection tab inside it.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public class DockPaneNG : VS2013DockPane
    {
        public DockPaneNG(IDockContent content, DockState visibleState, bool show)
            : base(content, visibleState, show)
        {
        }

        public DockPaneNG(IDockContent content, FloatWindow floatWindow, bool show)
            : base(content, floatWindow, show)
        {
        }

        public DockPaneNG(IDockContent content, DockPane previousPane, DockAlignment alignment, double proportion, bool show)
            : base(content, previousPane, alignment, proportion, show)
        {
        }

        public DockPaneNG(IDockContent content, Rectangle floatWindowBounds, bool show)
            : base(content, floatWindowBounds, show)
        {
        }

        protected override Rectangle ContentRectangle =>
            DockState == DockState.Document && TabStripControl is DockPaneStripNG { } strip && strip.IsSingleTabHidden()
                ? DisplayingRectangle
                : base.ContentRectangle;
    }
}
