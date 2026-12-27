using System.Drawing;
using System.Windows.Forms;

namespace SpeedAZ.App;

internal sealed class TrayColors(Color panel, Color selection, Color border) : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => panel;
    public override Color ImageMarginGradientBegin => panel;
    public override Color ImageMarginGradientMiddle => panel;
    public override Color ImageMarginGradientEnd => panel;
    public override Color MenuItemSelected => selection;
    public override Color MenuItemSelectedGradientBegin => selection;
    public override Color MenuItemSelectedGradientEnd => selection;
    public override Color MenuItemBorder => border;
    public override Color MenuBorder => border;
    public override Color SeparatorDark => border;
    public override Color SeparatorLight => panel;
}
