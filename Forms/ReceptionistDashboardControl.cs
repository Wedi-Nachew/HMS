using HMS.Data;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class ReceptionistDashboardControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly Action<string> navigateTo;

    private readonly DashboardService service;

    private readonly FlowLayoutPanel summaryPanel = new();
    private readonly DataGridView appointmentGrid = new();
    private readonly DataGridView admissionGrid = new();

    private readonly Label lblLastUpdated = new();

    public ReceptionistDashboardControl(
        AppUser currentUser,
        Action<string> navigateTo)
    {
        this.currentUser = currentUser;
        this.navigateTo = navigateTo;

        if (currentUser.Role != UserRoles.Receptionist)
        {
            throw new UnauthorizedAccessException(
                "A receptionist account is required."
            );
        }

        service = new DashboardService(currentUser);
        Dock = DockStyle.Fill;
        BackColor = UIHelper.Background;

        BuildInterface();
        _ = LoadDashboardAsync();
    }

    private void BuildInterface()
    {
        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(5),
            ColumnCount = 1,
            RowCount = 4,
            BackColor = UIHelper.Background
        };

        root.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100)
        );

        root.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 70)
        );

        root.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 105)
        );

        root.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 65)
        );

        root.RowStyles.Add(
            new RowStyle(SizeType.Percent, 100)
        );

        root.Controls.Add(BuildHeader(), 0, 0);

        summaryPanel.Dock = DockStyle.Fill;
        summaryPanel.FlowDirection = FlowDirection.LeftToRight;
        summaryPanel.WrapContents = false;
        summaryPanel.AutoScroll = true;
        summaryPanel.Padding = new Padding(0, 5, 0, 5);
        summaryPanel.BackColor = UIHelper.Background;

        root.Controls.Add(summaryPanel, 0, 1);
        root.Controls.Add(BuildQuickActions(), 0, 2);
        root.Controls.Add(BuildDataWorkspace(), 0, 3);

        Controls.Add(root);
    }

    private Panel BuildHeader()
    {
        Panel header = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.Background
        };

        Label lblTitle = new()
        {
            Text = $"Welcome, {currentUser.FullName}",
            Location = new Point(0, 0),
            AutoSize = true,
            Font = new Font("Segoe UI", 18, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        Label lblSubtitle = new()
        {
            Text = "Reception, appointments, admissions and financial operations.",
            Location = new Point(2, 39),
            AutoSize = true,
            Font = new Font("Segoe UI", 9),
            ForeColor = UIHelper.TextMuted
        };

        Button btnRefresh = CreateButton(
            "Refresh",
            UIHelper.Primary,
            90
        );

        btnRefresh.Click += async (_, _) => await LoadDashboardAsync();

        lblLastUpdated.AutoSize = true;
        lblLastUpdated.Font = new Font("Segoe UI", 8);
        lblLastUpdated.ForeColor = UIHelper.TextMuted;

        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);
        header.Controls.Add(btnRefresh);
        header.Controls.Add(lblLastUpdated);

        void PositionHeaderControls()
        {
            float scale = header.DeviceDpi / 96F;

            btnRefresh.Location = new Point(
                Math.Max(
                    0,
                    header.ClientSize.Width - btnRefresh.Width - DpiScaling.Scale(10, scale)
                ),
                DpiScaling.Scale(10, scale)
            );

            lblLastUpdated.Location = new Point(
                Math.Max(
                    0,
                    header.ClientSize.Width
                        - btnRefresh.Width
                        - lblLastUpdated.PreferredWidth
                        - DpiScaling.Scale(20, scale)
                ),
                DpiScaling.Scale(20, scale)
            );
        }

        header.Resize += (_, _) => PositionHeaderControls();
        PositionHeaderControls();

        return header;
    }

    private Panel BuildQuickActions()
    {
        Panel panel = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.Background
        };

        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true
        };

        AddNavigationButton(
            actions,
            "Patients",
            "Patients",
            UIHelper.Primary,
            105
        );

        AddNavigationButton(
            actions,
            "Appointments",
            "Appointments",
            Color.FromArgb(75, 85, 99),
            125
        );

        AddNavigationButton(
            actions,
            "Admissions",
            "Admissions",
            Color.FromArgb(5, 150, 105),
            115
        );

        AddNavigationButton(
            actions,
            "Billing & Payments",
            "Billing",
            Color.FromArgb(124, 58, 237),
            150
        );

        panel.Controls.Add(actions);

        return panel;
    }

    private void AddNavigationButton(
        FlowLayoutPanel panel,
        string text,
        string page,
        Color background,
        int width)
    {
        Button button = CreateButton(text, background, width);

        button.Click += (_, _) => navigateTo(page);

        panel.Controls.Add(button);
    }

    private Control BuildDataWorkspace()
    {
        TableLayoutPanel workspace = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UIHelper.Background
        };

        workspace.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 55)
        );

        workspace.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 45)
        );

        workspace.RowStyles.Add(
            new RowStyle(SizeType.Percent, 100)
        );

        ConfigureAppointmentGrid();
        ConfigureAdmissionGrid();

        workspace.Controls.Add(
            CreateSection("Today's Appointments", appointmentGrid),
            0,
            0
        );

        workspace.Controls.Add(
            CreateSection("Recent Admissions", admissionGrid),
            1,
            0
        );

        return workspace;
    }

    private static Panel CreateSection(
        string title,
        DataGridView grid)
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
            Height = 40,
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            TextAlign = ContentAlignment.MiddleLeft
        };

        section.Controls.Add(grid);
        section.Controls.Add(heading);

        return section;
    }

    private void ConfigureAppointmentGrid()
    {
        ConfigureGrid(appointmentGrid);

        AddColumn(
            appointmentGrid,
            nameof(ReceptionistAppointmentItem.PatientName),
            "Patient",
            24
        );

        AddColumn(
            appointmentGrid,
            nameof(ReceptionistAppointmentItem.DoctorName),
            "Doctor",
            23
        );

        DataGridViewTextBoxColumn dateColumn = AddColumn(
            appointmentGrid,
            nameof(ReceptionistAppointmentItem.AppointmentDate),
            "Time",
            20
        );

        dateColumn.DefaultCellStyle.Format = "hh:mm tt";

        AddColumn(
            appointmentGrid,
            nameof(ReceptionistAppointmentItem.Status),
            "Status",
            15
        );

        AddColumn(
            appointmentGrid,
            nameof(ReceptionistAppointmentItem.Reason),
            "Reason",
            18
        );
    }

    private void ConfigureAdmissionGrid()
    {
        ConfigureGrid(admissionGrid);

        AddColumn(
            admissionGrid,
            nameof(ReceptionistAdmissionItem.PatientName),
            "Patient",
            30
        );

        AddColumn(
            admissionGrid,
            nameof(ReceptionistAdmissionItem.Ward),
            "Ward",
            20
        );

        AddColumn(
            admissionGrid,
            nameof(ReceptionistAdmissionItem.RoomNumber),
            "Room",
            15
        );

        DataGridViewTextBoxColumn dateColumn = AddColumn(
            admissionGrid,
            nameof(ReceptionistAdmissionItem.AdmissionDate),
            "Date",
            20
        );

        dateColumn.DefaultCellStyle.Format = "dd MMM yy";

        AddColumn(
            admissionGrid,
            nameof(ReceptionistAdmissionItem.Status),
            "Status",
            15
        );
    }

    private static void ConfigureGrid(DataGridView grid)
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

        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersHeight = 40;
        grid.RowTemplate.Height = 36;

        grid.ColumnHeadersDefaultCellStyle.BackColor =
            Color.FromArgb(243, 246, 250);

        grid.ColumnHeadersDefaultCellStyle.ForeColor =
            UIHelper.TextDark;

        grid.ColumnHeadersDefaultCellStyle.Font =
            new Font("Segoe UI", 8.5f, FontStyle.Bold);

        grid.DefaultCellStyle.Font =
            new Font("Segoe UI", 8.5f);

        grid.DefaultCellStyle.ForeColor = UIHelper.TextDark;

        grid.DefaultCellStyle.SelectionBackColor =
            Color.FromArgb(219, 234, 254);

        grid.DefaultCellStyle.SelectionForeColor =
            UIHelper.TextDark;
    }

    private static DataGridViewTextBoxColumn AddColumn(
        DataGridView grid,
        string property,
        string heading,
        float weight)
    {
        DataGridViewTextBoxColumn column = new()
        {
            DataPropertyName = property,
            HeaderText = heading,
            FillWeight = weight,
            SortMode = DataGridViewColumnSortMode.Automatic
        };

        grid.Columns.Add(column);

        return column;
    }

    private async Task LoadDashboardAsync()
    {
        try
        {
            lblLastUpdated.Text = "Loading...";
            ReceptionistDashboardData data = await service.GetReceptionistDashboardAsync();
            if (IsDisposed) return;

            UpdateSummaryCards(data);

            appointmentGrid.DataSource = null;
            appointmentGrid.DataSource = data.TodayAppointmentList;

            admissionGrid.DataSource = null;
            admissionGrid.DataSource = data.RecentAdmissions;

            appointmentGrid.ClearSelection();
            admissionGrid.ClearSelection();

            lblLastUpdated.Text =
                $"Updated: {DateTime.Now:hh:mm tt}";
        }
        catch (SqliteException ex)
        {
            MessageBox.Show(
                $"Could not load the receptionist dashboard: {ex.Message}",
                "Receptionist Dashboard",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
        }
    }

    private void UpdateSummaryCards(ReceptionistDashboardData data)
    {
        summaryPanel.Controls.Clear();

        summaryPanel.Controls.Add(
            CreateSummaryCard(
                "Total Patients",
                data.TotalPatients.ToString("N0")
            )
        );

        summaryPanel.Controls.Add(
            CreateSummaryCard(
                "New Patients Today",
                data.NewPatientsToday.ToString("N0")
            )
        );

        summaryPanel.Controls.Add(
            CreateSummaryCard(
                "Today's Appointments",
                data.TodayAppointments.ToString("N0")
            )
        );

        summaryPanel.Controls.Add(
            CreateSummaryCard(
                "Active Admissions",
                data.ActiveAdmissions.ToString("N0")
            )
        );

        summaryPanel.Controls.Add(
            CreateSummaryCard(
                "Outstanding Balance",
                data.OutstandingBalance.ToString("N2")
            )
        );

        summaryPanel.Controls.Add(
            CreateSummaryCard(
                "Payments Today",
                data.PaymentsToday.ToString("N2")
            )
        );
    }

    private static Panel CreateSummaryCard(
        string title,
        string value)
    {
        Panel card = new()
        {
            Size = new Size(175, 80),
            BackColor = UIHelper.White,
            Margin = new Padding(4),
            Padding = new Padding(10)
        };

        Label lblTitle = new()
        {
            Text = title,
            Location = new Point(10, 8),
            AutoSize = true,
            Font = new Font("Segoe UI", 9),
            ForeColor = UIHelper.TextMuted
        };

        Label lblValue = new()
        {
            Text = value,
            Location = new Point(10, 34),
            AutoSize = true,
            Font = new Font("Segoe UI", 14, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        card.Controls.Add(lblTitle);
        card.Controls.Add(lblValue);

        card.Paint += (_, e) =>
        {
            using Pen pen = new(UIHelper.Border);

            e.Graphics.DrawRectangle(
                pen, 0, 0, card.Width - 1, card.Height - 1
            );
        };

        return card;
    }

    private static Button CreateButton(
        string text,
        Color background,
        int width)
    {
        return new Button
        {
            Text = text,
            Size = new Size(width, 36),
            BackColor = background,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 5, 4, 5)
        };
    }
}