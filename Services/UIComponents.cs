using System.Drawing;
using System.Windows.Forms;

namespace HMS.Services;

/// <summary>
/// Shared factory and UX helpers for the hand-built WinForms screens:
/// consistent headers, toolbars, search/filter inputs, grids with loading
/// and empty states, selection-aware buttons and non-modal notifications.
/// </summary>
public static class UIComponents
{
    public static Panel CreatePageHeader(string title, string subtitle)
    {
        Panel header = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.Background
        };

        Label titleLabel = new()
        {
            Text = title,
            Location = new Point(0, 0),
            AutoSize = true,
            Font = new Font("Segoe UI", 18, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            AccessibleName = title,
            AccessibleRole = AccessibleRole.StaticText
        };

        Label subtitleLabel = new()
        {
            Text = subtitle,
            Location = new Point(2, 39),
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = UIHelper.TextMuted,
            AccessibleName = subtitle
        };

        header.Controls.Add(titleLabel);
        header.Controls.Add(subtitleLabel);

        return header;
    }

    public static FlowLayoutPanel CreateToolbar()
    {
        return new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true,
            BackColor = UIHelper.Background,
            Padding = new Padding(0, 4, 0, 4)
        };
    }

    public static TextBox CreateSearchBox(
        string placeholder,
        string accessibleName = "Search",
        int width = 240,
        int tabIndex = 0)
    {
        return new TextBox
        {
            Width = width,
            Height = 36,
            Font = new Font("Segoe UI", 10),
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = placeholder,
            AccessibleName = accessibleName,
            AccessibleDescription = placeholder,
            TabIndex = tabIndex,
            Margin = new Padding(0, 4, 8, 4)
        };
    }

    public static ComboBox CreateFilterCombo(
        string accessibleName,
        int width = 140,
        int tabIndex = 1,
        params string[] items)
    {
        ComboBox combo = new()
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = width,
            Height = 36,
            Font = new Font("Segoe UI", 9.5f),
            AccessibleName = accessibleName,
            TabIndex = tabIndex,
            Margin = new Padding(0, 4, 8, 4)
        };

        if (items.Length > 0)
        {
            combo.Items.AddRange(items);
            combo.SelectedIndex = 0;
        }

        return combo;
    }

    public static Label CreateCountLabel(string initialText = "0 record(s)")
    {
        return new Label
        {
            Text = initialText,
            AutoSize = true,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            ForeColor = UIHelper.TextMuted,
            AccessibleName = "Record count",
            Margin = new Padding(10, 12, 4, 4)
        };
    }

    public static Button CreateActionButton(
        string text,
        Color background,
        int width = 120,
        string? accessibleName = null,
        int tabIndex = 0)
    {
        Button button = new()
        {
            Text = text,
            Size = new Size(width, 36),
            BackColor = background,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(3, 4, 3, 4),
            AccessibleName = accessibleName ?? text.Trim(),
            TabIndex = tabIndex
        };

        button.FlatAppearance.BorderSize = 0;

        button.EnabledChanged += (_, _) =>
        {
            button.ForeColor = button.Enabled
                ? Color.White
                : Color.FromArgb(209, 213, 219);
        };

        return button;
    }

    public static DataGridView CreateGrid()
    {
        DataGridView grid = new();
        ConfigureGrid(grid);
        return grid;
    }

    public static void ConfigureGrid(DataGridView grid, string accessibleName = "Data table")
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoGenerateColumns = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.RowHeadersVisible = false;
        grid.BackgroundColor = UIHelper.White;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = UIHelper.Border;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersHeight = 42;
        grid.Font = new Font("Segoe UI", 9.5f);
        grid.AccessibleName = accessibleName;

        grid.RowTemplate.Height = 38;

        grid.ColumnHeadersDefaultCellStyle.BackColor =
            Color.FromArgb(243, 246, 250);

        grid.ColumnHeadersDefaultCellStyle.ForeColor =
            UIHelper.TextDark;

        grid.ColumnHeadersDefaultCellStyle.Font =
            new Font("Segoe UI", 9.5f, FontStyle.Bold);

        grid.DefaultCellStyle.Font =
            new Font("Segoe UI", 9.5f);

        grid.DefaultCellStyle.ForeColor = UIHelper.TextDark;

        grid.DefaultCellStyle.SelectionBackColor =
            Color.FromArgb(219, 234, 254);

        grid.DefaultCellStyle.SelectionForeColor =
            UIHelper.TextDark;
    }

    public static Panel CreateGridContainer(
        DataGridView grid,
        out Label overlayLabel,
        string accessibleName = "Data table")
    {
        ConfigureGrid(grid, accessibleName);

        Panel container = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.White
        };

        overlayLabel = new Label
        {
            Text = string.Empty,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Regular),
            ForeColor = UIHelper.TextMuted,
            BackColor = UIHelper.White,
            Visible = false,
            AccessibleName = "Table status message"
        };

        container.Controls.Add(grid);
        container.Controls.Add(overlayLabel);
        overlayLabel.BringToFront();

        return container;
    }

    public static void SetLoadingState(Label overlayLabel, string message = "Loading...")
    {
        overlayLabel.Text = message;
        overlayLabel.ForeColor = UIHelper.TextMuted;
        overlayLabel.Visible = true;
        overlayLabel.BringToFront();
    }

    public static void UpdateEmptyState(
        DataGridView grid,
        Label overlayLabel,
        string emptyMessage = "No records found.")
    {
        if (grid.Rows.Count == 0)
        {
            overlayLabel.Text = emptyMessage;
            overlayLabel.ForeColor = UIHelper.TextMuted;
            overlayLabel.Visible = true;
            overlayLabel.BringToFront();
        }
        else
        {
            overlayLabel.Visible = false;
        }
    }

    public static void BindSelectionButtons(
        DataGridView grid,
        params Button[] selectionButtons)
    {
        void RefreshButtons()
        {
            bool hasSelection = grid.CurrentRow?.DataBoundItem != null &&
                                grid.SelectedRows.Count > 0;
            foreach (Button btn in selectionButtons)
            {
                btn.Enabled = hasSelection;
            }
        }

        grid.SelectionChanged += (_, _) => RefreshButtons();
        grid.DataBindingComplete += (_, _) => RefreshButtons();
        RefreshButtons();
    }

    public static Panel CreateNotificationBanner(out Label messageLabel)
    {
        Panel banner = new()
        {
            Dock = DockStyle.Top,
            Height = 36,
            Visible = false,
            Padding = new Padding(12, 6, 12, 6),
            BackColor = Color.FromArgb(220, 252, 231)
        };

        messageLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(22, 101, 52),
            AccessibleName = "Notification message"
        };

        banner.Controls.Add(messageLabel);
        return banner;
    }

    public static void ShowNotification(
        Control owner,
        Panel banner,
        Label messageLabel,
        string message,
        bool isError = false)
    {
        if (owner.IsDisposed || banner.IsDisposed)
        {
            return;
        }

        banner.BackColor = isError
            ? Color.FromArgb(254, 226, 226)
            : Color.FromArgb(220, 252, 231);

        messageLabel.ForeColor = isError
            ? Color.FromArgb(153, 27, 27)
            : Color.FromArgb(22, 101, 52);

        messageLabel.Text = message;
        banner.Visible = true;

        if (banner.Tag is System.Windows.Forms.Timer existingTimer)
        {
            existingTimer.Stop();
            existingTimer.Dispose();
        }

        System.Windows.Forms.Timer timer = new()
        {
            Interval = isError ? 5500 : 3500
        };

        timer.Tick += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            if (!banner.IsDisposed)
            {
                banner.Visible = false;
            }
        };

        banner.Tag = timer;
        timer.Start();
    }

    public static DataGridViewTextBoxColumn AddColumn(
        DataGridView grid,
        string property,
        string heading,
        float weight)
    {
        DataGridViewTextBoxColumn column = new()
        {
            DataPropertyName = property,
            Name = property,
            HeaderText = heading,
            FillWeight = weight,
            SortMode = DataGridViewColumnSortMode.Automatic
        };

        grid.Columns.Add(column);

        return column;
    }

    public static Panel CreateSection(string title, Control content)
    {
        Panel section = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.White,
            Margin = new Padding(5),
            Padding = new Padding(8)
        };

        Label heading = new()
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 38,
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            TextAlign = ContentAlignment.MiddleLeft
        };

        section.Controls.Add(content);
        section.Controls.Add(heading);

        return section;
    }

    public static Panel CreateSummaryCard(
        string title,
        string value,
        Color accent)
    {
        Panel card = new()
        {
            Size = new Size(205, 78),
            BackColor = UIHelper.White,
            Margin = new Padding(4),
            Padding = new Padding(10)
        };

        Panel indicator = new()
        {
            Dock = DockStyle.Left,
            Width = 4,
            BackColor = accent
        };

        Label titleLabel = new()
        {
            Text = title,
            Location = new Point(12, 9),
            AutoSize = true,
            Font = new Font("Segoe UI", 9),
            ForeColor = UIHelper.TextMuted
        };

        Label valueLabel = new()
        {
            Text = value,
            Location = new Point(12, 32),
            AutoSize = true,
            Font = new Font("Segoe UI", 15, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        card.Controls.Add(titleLabel);
        card.Controls.Add(valueLabel);
        card.Controls.Add(indicator);

        card.Paint += (_, e) =>
        {
            using Pen pen = new(UIHelper.Border);

            e.Graphics.DrawRectangle(
                pen, 0, 0, card.Width - 1, card.Height - 1
            );
        };

        return card;
    }
}
