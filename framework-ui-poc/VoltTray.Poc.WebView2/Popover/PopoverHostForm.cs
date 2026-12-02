using System.Drawing;
using System.Windows.Forms;

namespace VoltTray.Poc.WebView2.Popover;

internal sealed class PopoverHostForm : Form
{
    private readonly bool _showWithoutActivation;

    public PopoverHostForm(bool showWithoutActivation)
    {
        _showWithoutActivation = showWithoutActivation;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }

    protected override bool ShowWithoutActivation => _showWithoutActivation;

    protected override CreateParams CreateParams
    {
        get
        {
            const int wsExToolWindow = 0x00000080;
            const int wsExNoActivate = 0x08000000;

            CreateParams cp = base.CreateParams;
            cp.ExStyle |= wsExToolWindow;
            if (_showWithoutActivation)
            {
                cp.ExStyle |= wsExNoActivate;
            }

            return cp;
        }
    }

    public void ApplySurfaceColor(Color surfaceColor)
    {
        BackColor = surfaceColor;
    }
}
