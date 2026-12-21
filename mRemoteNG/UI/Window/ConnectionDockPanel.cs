using System.Runtime.Versioning;
using System.Windows.Forms;
using WeifenLuo.WinFormsUI.Docking;

namespace mRemoteNG.UI.Window
{
    /// <summary>
    /// The dock panel inside a connection panel, which holds its connection tabs. It leaves out the theme's dock
    /// padding: the panel already sits in the main window's dock panel, which has that padding, so the
    /// connection would otherwise be framed by it twice.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public class ConnectionDockPanel : DockPanel
    {
        protected override void OnLayout(LayoutEventArgs levent)
        {
            // DockPanel sets its padding from the theme's measures at the start of every layout, and those
            // measures are shared with the main window's dock panel, so zero them only for this layout
            Measures measures = Theme?.Measures;
            if (measures == null)
            {
                base.OnLayout(levent);
                return;
            }

            int dockPadding = measures.DockPadding;
            measures.DockPadding = 0;
            try
            {
                base.OnLayout(levent);
            }
            finally
            {
                measures.DockPadding = dockPadding;
            }
        }
    }
}
