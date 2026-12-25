using System.Drawing;
using System.Windows.Forms;

namespace HMS.Services;

public static class UIHelper
{
    public static readonly Color Primary = Color.FromArgb(37, 99, 235);
    public static readonly Color PrimaryDark = Color.FromArgb(29, 78, 216);
    public static readonly Color Background = Color.FromArgb(245, 247, 251);
    public static readonly Color Sidebar = Color.FromArgb(22, 39, 65);
    public static readonly Color TextDark = Color.FromArgb(31, 41, 55);
    public static readonly Color TextMuted = Color.FromArgb(107, 114, 128);
    public static readonly Color Border = Color.FromArgb(229, 231, 235);
    public static readonly Color White = Color.White;

    public static readonly Font HeadingFont =
        new("Segoe UI", 20, FontStyle.Bold);

    public static readonly Font SubHeadingFont =
        new("Segoe UI", 11, FontStyle.Bold);

    public static readonly Font NormalFont =
        new("Segoe UI", 10, FontStyle.Regular);

    public static readonly Font SmallFont =
        new("Segoe UI", 9, FontStyle.Regular);

    public static Button CreateButton(
        string text,
        Color background,
        Color textColor,
        int width = 130,
        int height = 42,
        string? accessibleName = null)
    {
        Button button = new()
        {
            Text = text,
            Width = width,
            Height = height,
            BackColor = background,
            ForeColor = textColor,
            FlatStyle = FlatStyle.Flat,
            Font = NormalFont,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            AccessibleName = accessibleName ?? text.Trim()
        };

        button.FlatAppearance.BorderSize = 0;

        return button;
    }

    public static Label CreateLabel(string text, Font? font = null, Color? color = null)
    {
        return new Label
        {
            Text = text,
            Font = font ?? NormalFont,
            ForeColor = color ?? TextDark,
            AutoSize = true
        };
    }
}
