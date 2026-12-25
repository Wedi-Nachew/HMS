using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class DashboardControl : ScaledUserControl
{
    private readonly DashboardService service;

    private readonly TableLayoutPanel summaryGrid = new();
    private readonly DataGridView appointmentGrid = new();
    private readonly Label lblLastUpdated = new();
    private Label lblOverlay = null!;

    public DashboardControl(AppUser? currentUser = null)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        service = new DashboardService(actor);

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

        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 215));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(BuildHeader(), 0, 0);

        ConfigureSummaryGrid();
        root.Controls.Add(summaryGrid, 0, 1);

        root.Controls.Add(BuildAppointmentsHeader(), 0, 2);

        Panel gridContainer = UIComponents.CreateGridContainer(appointmentGrid, out lblOverlay, "Upcoming appointments");
        ConfigureAppointmentGridColumns();
        root.Controls.Add(gridContainer, 0, 3);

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
            Text = "Hospital Overview",
            Location = new Point(0, 0),
            AutoSize = true,
            Font = new Font("Segoe UI", 19, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        Label lblSubtitle = new()
        {
            Text = "A live overview of hospital operations and activity.",
            Location = new Point(2, 40),
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = UIHelper.TextMuted
        };

        Button btnRefresh = UIComponents.CreateActionButton("Refresh", UIHelper.Primary, 95, "Refresh dashboard", 0);
        btnRefresh.Click += async (_, _) => await LoadDashboardAsync();

        lblLastUpdated.AutoSize = true;
        lblLastUpdated.Font = new Font("Segoe UI", 9);
        lblLastUpdated.ForeColor = UIHelper.TextMuted;

        header.Controls.Add(lblLastUpdated);
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);
        header.Controls.Add(btnRefresh);

        header.Resize += (_, _) =>
        {
            float scale = header.DeviceDpi / 96F;

            btnRefresh.Location = new Point(
                Math.Max(0, header.ClientSize.Width - btnRefresh.Width - DpiScaling.Scale(15, scale)),
                DpiScaling.Scale(12, scale)
            );

            lblLastUpdated.Location = new Point(
                Math.Max(
                    0,
                    header.ClientSize.Width - btnRefresh.Width - lblLastUpdated.PreferredWidth - DpiScaling.Scale(30, scale)
                ),
                DpiScaling.Scale(20, scale)
            );
        };

        return header;
    }

    private void ConfigureSummaryGrid()
    {
        summaryGrid.Dock = DockStyle.Fill;
        summaryGrid.ColumnCount = 3;
        summaryGrid.RowCount = 2;
        summaryGrid.Padding = new Padding(0, 3, 0, 3);
        summaryGrid.BackColor = UIHelper.Background;

        for (int i = 0; i < 3; i++)
        {
            summaryGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
        }

        for (int i = 0; i < 2; i++)
        {
            summaryGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        }
    }

    private void UpdateSummaryCards(DashboardData data)
    {
        summaryGrid.Controls.Clear();

        AddSummaryCard("Total Patients", data.TotalPatients.ToString("N0"), 0, 0);
        AddSummaryCard("Total Doctors", data.TotalDoctors.ToString("N0"), 1, 0);
        AddSummaryCard("Departments", data.TotalDepartments.ToString("N0"), 2, 0);
        AddSummaryCard("Today's Appointments", data.TodayAppointments.ToString("N0"), 0, 1);
        AddSummaryCard("Active Admissions", data.ActiveAdmissions.ToString("N0"), 1, 1);
        AddSummaryCard("Outstanding Balance", data.OutstandingBalance.ToString("N2"), 2, 1);
    }

    private void AddSummaryCard(string title, string value, int column, int row)
    {
        Panel card = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.White,
            Margin = new Padding(5),
            Padding = new Padding(12),
            AccessibleName = $"{title}: {value}"
        };

        Label lblTitle = new()
        {
            Text = title,
            Location = new Point(12, 13),
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = UIHelper.TextMuted
        };

        Label lblValue = new()
        {
            Text = value,
            Location = new Point(12, 43),
            AutoSize = true,
            Font = new Font("Segoe UI", 17, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        card.Controls.Add(lblTitle);
        card.Controls.Add(lblValue);

        card.Paint += (_, e) =>
        {
            using Pen pen = new(UIHelper.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        summaryGrid.Controls.Add(card, column, row);
    }

    private static Panel BuildAppointmentsHeader()
    {
        Panel panel = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.Background
        };

        Label lblTitle = new()
        {
            Text = "Upcoming Scheduled Appointments",
            AutoSize = true,
            Location = new Point(0, 13),
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        panel.Controls.Add(lblTitle);
        return panel;
    }

    private void ConfigureAppointmentGridColumns()
    {
        UIComponents.AddColumn(appointmentGrid, nameof(Appointment.AppointmentId), "ID", 7);
        UIComponents.AddColumn(appointmentGrid, nameof(Appointment.PatientName), "Patient", 20);
        UIComponents.AddColumn(appointmentGrid, nameof(Appointment.DoctorName), "Doctor", 20);

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(
            appointmentGrid, nameof(Appointment.AppointmentDate), "Appointment Date", 18
        );
        dateColumn.DefaultCellStyle.Format = "dd MMM yyyy hh:mm tt";

        UIComponents.AddColumn(appointmentGrid, nameof(Appointment.Reason), "Reason", 23);
        UIComponents.AddColumn(appointmentGrid, nameof(Appointment.Status), "Status", 12);
    }

    private async Task LoadDashboardAsync()
    {
        lblLastUpdated.Text = "Loading...";
        UIComponents.SetLoadingState(lblOverlay, "Loading dashboard...");

        try
        {
            DashboardData data = await service.GetAdminDashboardAsync();
            if (IsDisposed)
            {
                return;
            }

            UpdateSummaryCards(data);

            appointmentGrid.DataSource = null;
            appointmentGrid.DataSource = data.UpcomingAppointments;

            lblLastUpdated.Text = $"Last updated: {DateTime.Now:dd MMM yyyy, hh:mm tt}";
            UIComponents.UpdateEmptyState(appointmentGrid, lblOverlay, "No upcoming scheduled appointments.");
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or UnauthorizedAccessException)
        {
            lblLastUpdated.Text = "Update failed";
            UIComponents.UpdateEmptyState(appointmentGrid, lblOverlay, "Could not load dashboard.");
            MessageBox.Show(
                $"Could not load dashboard information: {ex.Message}",
                "Dashboard",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
        }
    }
}
