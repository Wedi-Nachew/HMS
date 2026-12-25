using HMS.Data;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

/// <summary>
/// Doctor overview page. Detailed work is split into the
/// Appointments, Laboratory Orders and Prescriptions pages.
/// </summary>
public class DoctorDashboardControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly Action<string> navigateTo;

    private readonly DoctorWorkspaceService service;
    // Using DoctorWorkspaceService

    private readonly FlowLayoutPanel summaryPanel = new();
    private readonly DataGridView appointmentGrid = new();
    private readonly DataGridView labOrderGrid = new();

    private List<Appointment> appointments = new();
    private List<LabOrder> labOrders = new();
    private List<Prescription> prescriptions = new();

    private int DoctorId => currentUser.DoctorId!.Value;

    public DoctorDashboardControl(
        AppUser currentUser,
        Action<string> navigateTo)
    {
        this.currentUser = currentUser;
        this.navigateTo = navigateTo;

        if (currentUser.Role != UserRoles.Doctor ||
            !currentUser.DoctorId.HasValue)
        {
            throw new UnauthorizedAccessException(
                "A valid doctor account is required."
            );
        }

        service = new DoctorWorkspaceService(currentUser);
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
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(5),
            BackColor = UIHelper.Background
        };

        root.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100)
        );

        root.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 70)
        );

        root.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 95)
        );

        root.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 58)
        );

        root.RowStyles.Add(
            new RowStyle(SizeType.Percent, 100)
        );

        root.Controls.Add(
            UIComponents.CreatePageHeader(
                $"Welcome, Dr. {currentUser.FullName}",
                "Your day at a glance. Open a module from the sidebar or the shortcuts below."
            ),
            0, 0
        );

        summaryPanel.Dock = DockStyle.Fill;
        summaryPanel.FlowDirection = FlowDirection.LeftToRight;
        summaryPanel.WrapContents = false;
        summaryPanel.AutoScroll = true;
        summaryPanel.BackColor = UIHelper.Background;
        summaryPanel.Padding = new Padding(0, 5, 0, 5);

        root.Controls.Add(summaryPanel, 0, 1);
        root.Controls.Add(BuildQuickActions(), 0, 2);
        root.Controls.Add(BuildWorkspace(), 0, 3);

        Controls.Add(root);
    }

    private Panel BuildQuickActions()
    {
        Panel panel = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.Background
        };

        FlowLayoutPanel actions = UIComponents.CreateToolbar();

        Button btnAppointments = UIComponents.CreateActionButton(
            "My Appointments", UIHelper.Primary, 130
        );

        Button btnLabOrders = UIComponents.CreateActionButton(
            "Laboratory Orders", Color.FromArgb(5, 150, 105), 140
        );

        Button btnPrescriptions = UIComponents.CreateActionButton(
            "My Prescriptions", Color.FromArgb(124, 58, 237), 130
        );

        Button btnRefresh = UIComponents.CreateActionButton(
            "Refresh", Color.FromArgb(107, 114, 128), 90
        );

        btnAppointments.Click += (_, _) => navigateTo("My Appointments");
        btnLabOrders.Click += (_, _) => navigateTo("Laboratory Orders");
        btnPrescriptions.Click += (_, _) => navigateTo("My Prescriptions");
        btnRefresh.Click += async (_, _) => await LoadDashboardAsync();

        actions.Controls.Add(btnAppointments);
        actions.Controls.Add(btnLabOrders);
        actions.Controls.Add(btnPrescriptions);
        actions.Controls.Add(btnRefresh);

        panel.Controls.Add(actions);

        return panel;
    }

    private Control BuildWorkspace()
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
        ConfigureLabOrderGrid();

        workspace.Controls.Add(
            UIComponents.CreateSection(
                "Today's Appointments", appointmentGrid
            ),
            0, 0
        );

        workspace.Controls.Add(
            UIComponents.CreateSection(
                "Tests Awaiting Results", labOrderGrid
            ),
            1, 0
        );

        return workspace;
    }

    private void ConfigureAppointmentGrid()
    {
        ConfigureGrid(appointmentGrid);

        UIComponents.AddColumn(
            appointmentGrid, nameof(Appointment.AppointmentId), "ID", 8
        );

        UIComponents.AddColumn(
            appointmentGrid, nameof(Appointment.PatientName), "Patient", 30
        );

        DataGridViewTextBoxColumn timeColumn = UIComponents.AddColumn(
            appointmentGrid, nameof(Appointment.AppointmentDate), "Time", 18
        );

        timeColumn.DefaultCellStyle.Format = "hh:mm tt";

        UIComponents.AddColumn(
            appointmentGrid, nameof(Appointment.Status), "Status", 18
        );

        UIComponents.AddColumn(
            appointmentGrid, nameof(Appointment.Reason), "Reason", 26
        );

        appointmentGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                navigateTo("My Appointments");
            }
        };
    }

    private void ConfigureLabOrderGrid()
    {
        ConfigureGrid(labOrderGrid);

        UIComponents.AddColumn(
            labOrderGrid, nameof(LabOrder.PatientName), "Patient", 28
        );

        UIComponents.AddColumn(
            labOrderGrid, nameof(LabOrder.TestName), "Test", 32
        );

        UIComponents.AddColumn(
            labOrderGrid, nameof(LabOrder.Status), "Status", 20
        );

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(
            labOrderGrid, nameof(LabOrder.OrderedAt), "Ordered", 20
        );

        dateColumn.DefaultCellStyle.Format = "dd MMM";

        labOrderGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                navigateTo("Laboratory Orders");
            }
        };
    }

    private static void ConfigureGrid(DataGridView grid)
    {
        UIComponents.ConfigureGrid(grid);
    }

    private async Task LoadDashboardAsync()
    {
        try
        {
            appointments = await service.GetAppointmentsAsync();
            labOrders = await service.GetLabOrdersAsync();
            prescriptions = await service.GetPrescriptionsAsync();
            if (IsDisposed) return;

            appointmentGrid.DataSource = null;
            appointmentGrid.DataSource = appointments
                .Where(a => a.AppointmentDate.Date == DateTime.Today)
                .OrderBy(a => a.AppointmentDate)
                .ToList();

            labOrderGrid.DataSource = null;
            labOrderGrid.DataSource = labOrders
                .Where(o => o.Status != LabOrderStatuses.Completed)
                .ToList();

            appointmentGrid.ClearSelection();
            labOrderGrid.ClearSelection();

            UpdateSummaryCards();
        }
        catch (SqliteException ex)
        {
            ShowError($"Could not load your dashboard: {ex.Message}");
        }
    }

    private void UpdateSummaryCards()
    {
        summaryPanel.Controls.Clear();

        int todayCount = appointments.Count(a =>
            a.AppointmentDate.Date == DateTime.Today &&
            a.Status == AppointmentStatuses.Scheduled
        );

        int scheduledCount = appointments.Count(a =>
            a.Status == AppointmentStatuses.Scheduled
        );

        int pendingTests = labOrders.Count(o =>
            o.Status != LabOrderStatuses.Completed
        );

        int pendingPrescriptions = prescriptions.Count(p =>
            p.Status == PrescriptionStatuses.Pending
        );

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "Today's Appointments",
                todayCount.ToString("N0"),
                UIHelper.Primary
            )
        );

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "Scheduled Appointments",
                scheduledCount.ToString("N0"),
                Color.FromArgb(124, 58, 237)
            )
        );

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "Tests Awaiting Results",
                pendingTests.ToString("N0"),
                Color.FromArgb(5, 150, 105)
            )
        );

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "Prescriptions In Queue",
                pendingPrescriptions.ToString("N0"),
                Color.FromArgb(217, 119, 6)
            )
        );
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(
            message,
            "Doctor Dashboard",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}
