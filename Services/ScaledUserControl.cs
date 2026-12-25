using System.Drawing;

namespace HMS.Services;

/// <summary>
/// Base control for the project's hand-written, pixel based page layouts.
///
/// MainForm creates most page controls after the main window is already visible
/// and scaled, so a page would not be scaled by its parent. This control applies
/// the same one-time DPI scaling that <see cref="ScaledForm"/> applies to forms.
/// </summary>
public class ScaledUserControl : UserControl
{
    private bool dpiScalingApplied;

    internal void MarkScaledByParent()
    {
        dpiScalingApplied = true;
    }

    protected override void OnLoad(EventArgs e)
    {
        ApplyDpiScaling();
        base.OnLoad(e);
    }

    private void ApplyDpiScaling()
    {
        if (dpiScalingApplied)
        {
            return;
        }

        dpiScalingApplied = true;

        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(DpiScaling.DesignDpi, DpiScaling.DesignDpi);

        DpiScaling.ScaleDataGrids(this);
        DpiScaling.MarkScaledChildren(this);
    }
}
