using System.Drawing;
using System.Windows.Forms;

namespace HMS.Services;

/// <summary>
/// Helpers that adapt the project's 96-DPI, pixel based layouts to the DPI of
/// the display the application is running on.
/// </summary>
internal static class DpiScaling
{
    /// <summary>
    /// All layouts in this project were written assuming 96 DPI (100% scaling).
    /// </summary>
    public const float DesignDpi = 96F;

    /// <summary>
    /// Scales the parts of a DataGridView that WinForms does not scale with the
    /// rest of the control (header height and row heights).
    /// </summary>
    public static void ScaleDataGrids(Control root)
    {
        float factor = root.DeviceDpi / DesignDpi;

        if (Math.Abs(factor - 1F) < 0.01F)
        {
            return;
        }

        ScaleDataGrids(root, factor);
    }

    private static void ScaleDataGrids(Control root, float factor)
    {
        foreach (Control child in root.Controls)
        {
            if (child is DataGridView grid)
            {
                ScaleGrid(grid, factor);
            }

            if (child.HasChildren)
            {
                ScaleDataGrids(child, factor);
            }
        }
    }

    private static void ScaleGrid(DataGridView grid, float factor)
    {
        if (grid.ColumnHeadersHeightSizeMode != DataGridViewColumnHeadersHeightSizeMode.AutoSize)
        {
            grid.ColumnHeadersHeight = Scale(grid.ColumnHeadersHeight, factor);
        }

        int rowHeight = Scale(grid.RowTemplate.Height, factor);

        grid.RowTemplate.Height = rowHeight;

        foreach (DataGridViewRow row in grid.Rows)
        {
            if (!row.IsNewRow)
            {
                row.Height = rowHeight;
            }
        }
    }

    /// <summary>
    /// Marks user controls that were already scaled as part of their parent form,
    /// so that they do not scale themselves a second time when their handle is created.
    /// </summary>
    public static void MarkScaledChildren(Control root)
    {
        foreach (Control child in root.Controls)
        {
            if (child is ScaledUserControl scaledControl)
            {
                scaledControl.MarkScaledByParent();
            }

            if (child.HasChildren)
            {
                MarkScaledChildren(child);
            }
        }
    }

    public static int Scale(int value, float factor)
    {
        return (int)Math.Round(value * factor);
    }
}
