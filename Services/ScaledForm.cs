using System.Drawing;

namespace HMS.Services;

/// <summary>
/// Base form for the project's hand-written, pixel based layouts.
///
/// The forms are designed at 96 DPI. Telling WinForms the design dimensions and
/// the DPI scaling mode makes it scale every child control exactly once to match
/// the current display scaling (for example 150% on many 14" laptops). Without
/// this, fonts grow with the display DPI while the fixed pixel layout stays the
/// same size, which is what makes labels overlap and text get clipped.
///
/// The window is also kept inside the usable desktop area, because the design
/// size (for example 1250x800) can be larger than the area left after Windows
/// display scaling.
/// </summary>
public class ScaledForm : Form
{
    private bool dpiScalingApplied;

    protected override void OnLoad(EventArgs e)
    {
        ApplyDpiScaling();
        base.OnLoad(e);
    }

    protected override void OnShown(EventArgs e)
    {
        FitToWorkingArea();
        base.OnShown(e);
    }

    private void ApplyDpiScaling()
    {
        if (dpiScalingApplied)
        {
            return;
        }

        dpiScalingApplied = true;

        // All controls have been created by the derived constructor at this point.
        // Setting the design dimensions triggers WinForms to scale the existing
        // layout immediately, exactly once.
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(DpiScaling.DesignDpi, DpiScaling.DesignDpi);

        DpiScaling.ScaleDataGrids(this);
        DpiScaling.MarkScaledChildren(this);
    }

    private void FitToWorkingArea()
    {
        if (IsDisposed || WindowState != FormWindowState.Normal)
        {
            return;
        }

        Rectangle area = Screen.FromControl(this).WorkingArea;
        const int margin = 16;
        int maxWidth = Math.Max(200, area.Width - (margin * 2));
        int maxHeight = Math.Max(150, area.Height - (margin * 2));

        if (MinimumSize.Width > maxWidth || MinimumSize.Height > maxHeight)
        {
            MinimumSize = new Size(
                Math.Min(MinimumSize.Width, maxWidth),
                Math.Min(MinimumSize.Height, maxHeight)
            );
        }

        Size = new Size(
            Math.Min(Width, maxWidth),
            Math.Min(Height, maxHeight)
        );

        int left = Math.Max(area.Left, Math.Min(Left, area.Right - Width));
        int top = Math.Max(area.Top, Math.Min(Top, area.Bottom - Height));

        if (left != Left || top != Top)
        {
            Location = new Point(left, top);
        }
    }
}
