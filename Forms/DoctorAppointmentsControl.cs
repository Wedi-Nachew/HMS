using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class DoctorAppointmentsControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly DoctorWorkspaceService service;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private ComboBox cmbStatus = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Panel notificationBanner = null!;
    private Label lblNotification = null!;

    private Button btnAddNote = null!;
    private Button btnViewNotes = null!;
    private Button btnOrderTest = null!;
    private Button btnComplete = null!;
    private Button btnPrescription = null!;

    private List<Appointment> allAppointments = [];
    private CancellationTokenSource? loadCts;

    public DoctorAppointmentsControl(AppUser currentUser)
    {
        this.currentUser = AppSession.RequireDoctor(currentUser);
        service = new DoctorWorkspaceService(this.currentUser);

        Dock = DockStyle.Fill;
        BackColor = UIHelper.Background;

        BuildInterface();
        _ = LoadAppointmentsAsync();
    }

    private void BuildInterface()
    {
        notificationBanner = UIComponents.CreateNotificationBanner(out lblNotification);

        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(5),
            BackColor = UIHelper.Background
        };

        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(
            UIComponents.CreatePageHeader(
                "My Appointments",
                "Manage consultations, laboratory requests and prescriptions for your patients."
            ),
            0, 0
        );

        root.Controls.Add(BuildToolbar(), 0, 1);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Doctor appointments table");
        ConfigureGridColumns();
        root.Controls.Add(gridContainer, 0, 2);

        UIComponents.BindSelectionButtons(
            grid, btnAddNote, btnViewNotes, btnOrderTest, btnComplete, btnPrescription
        );

        Controls.Add(root);
        Controls.Add(notificationBanner);
    }

    private Panel BuildToolbar()
    {
        Panel panel = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.Background
        };

        FlowLayoutPanel actions = UIComponents.CreateToolbar();

        txtSearch = UIComponents.CreateSearchBox("Search patient or reason...", "Search appointments", 180, 0);
        txtSearch.TextChanged += (_, _) => ApplyFilter();

        cmbStatus = UIComponents.CreateFilterCombo(
            "Filter by appointment status",
            125,
            1,
            ["All", .. AppointmentStatuses.All]
        );
        cmbStatus.SelectedIndexChanged += (_, _) => ApplyFilter();

        btnAddNote = UIComponents.CreateActionButton("Add Note", UIHelper.Primary, 95, "Add Consultation Note", 2);
        btnViewNotes = UIComponents.CreateActionButton("View Notes", Color.FromArgb(75, 85, 99), 100, "View Patient Notes", 3);
        btnOrderTest = UIComponents.CreateActionButton("Order Lab", Color.FromArgb(5, 150, 105), 95, "Order Laboratory Test", 4);
        btnComplete = UIComponents.CreateActionButton("Complete", Color.FromArgb(37, 99, 235), 90, "Mark Appointment Completed", 5);
        btnPrescription = UIComponents.CreateActionButton("Prescribe", Color.FromArgb(124, 58, 237), 95, "Write Prescription", 6);
        Button btnRefresh = UIComponents.CreateActionButton("Refresh", Color.FromArgb(107, 114, 128), 80, "Refresh", 7);

        btnAddNote.Click += async (_, _) => await AddConsultationNoteAsync();
        btnViewNotes.Click += async (_, _) => await ViewPatientNotesAsync();
        btnOrderTest.Click += async (_, _) => await OrderLaboratoryTestAsync();
        btnComplete.Click += async (_, _) => await CompleteAppointmentAsync();
        btnPrescription.Click += async (_, _) => await CreatePrescriptionAsync();
        btnRefresh.Click += async (_, _) => await LoadAppointmentsAsync();

        lblCount = UIComponents.CreateCountLabel("0 appointment(s)");

        actions.Controls.Add(txtSearch);
        actions.Controls.Add(cmbStatus);
        actions.Controls.Add(btnAddNote);
        actions.Controls.Add(btnViewNotes);
        actions.Controls.Add(btnOrderTest);
        actions.Controls.Add(btnComplete);
        actions.Controls.Add(btnPrescription);
        actions.Controls.Add(btnRefresh);
        actions.Controls.Add(lblCount);

        panel.Controls.Add(actions);
        return panel;
    }

    private void ConfigureGridColumns()
    {
        UIComponents.AddColumn(grid, nameof(Appointment.AppointmentId), "ID", 8);
        UIComponents.AddColumn(grid, nameof(Appointment.PatientName), "Patient", 24);

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(
            grid, nameof(Appointment.AppointmentDate), "Date", 25
        );
        dateColumn.DefaultCellStyle.Format = "dd MMM yyyy hh:mm tt";

        UIComponents.AddColumn(grid, nameof(Appointment.Reason), "Reason", 25);
        UIComponents.AddColumn(grid, nameof(Appointment.Status), "Status", 18);

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnViewNotes.Enabled)
            {
                await ViewPatientNotesAsync();
            }
        };
    }

    private async Task LoadAppointmentsAsync()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Loading appointments...");

        try
        {
            allAppointments = await service.GetAppointmentsAsync(ct);

            if (ct.IsCancellationRequested || IsDisposed)
            {
                return;
            }

            ApplyFilter();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or UnauthorizedAccessException)
        {
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Could not load appointments.");
            ShowError($"Could not load appointments: {ex.Message}");
        }
    }

    private void ApplyFilter()
    {
        string keyword = txtSearch.Text.Trim();
        string status = cmbStatus.SelectedItem?.ToString() ?? "All";

        IEnumerable<Appointment> filtered = allAppointments;
        if (status != "All")
        {
            filtered = filtered.Where(a => a.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            filtered = filtered.Where(a =>
                a.PatientName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                a.Reason.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        List<Appointment> list = filtered.ToList();
        grid.DataSource = null;
        grid.DataSource = list;
        grid.ClearSelection();

        lblCount.Text = $"{list.Count} appointment(s)";
        UIComponents.UpdateEmptyState(grid, lblOverlay, "No appointments found.");
    }

    private Appointment? GetSelectedAppointment() => grid.CurrentRow?.DataBoundItem as Appointment;

    private async Task AddConsultationNoteAsync()
    {
        Appointment? appointment = GetSelectedAppointment();
        if (appointment == null)
        {
            return;
        }

        using ClinicalNoteDialog dialog = new(appointment.PatientName);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.AddClinicalNoteAsync(appointment.AppointmentId, dialog.Notes);
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Consultation note saved.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or SqliteException)
        {
            ShowError(ex.Message);
        }
    }

    private async Task ViewPatientNotesAsync()
    {
        Appointment? appointment = GetSelectedAppointment();
        if (appointment == null)
        {
            return;
        }

        try
        {
            List<ClinicalNote> notes = await service.GetClinicalNotesAsync(appointment.PatientId);
            using ClinicalNotesDialog dialog = new(appointment.PatientName, notes);
            dialog.ShowDialog(FindForm());
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError($"Could not load consultation notes: {ex.Message}");
        }
    }

    private async Task OrderLaboratoryTestAsync()
    {
        Appointment? appointment = GetSelectedAppointment();
        if (appointment == null)
        {
            return;
        }

        if (appointment.Status == AppointmentStatuses.Cancelled)
        {
            ShowError("You cannot order a test for a cancelled appointment.");
            return;
        }

        using LabOrderDialog dialog = new(appointment.PatientName);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.AddLabOrderAsync(appointment.AppointmentId, dialog.TestName, dialog.Instructions);
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Laboratory test order submitted.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or SqliteException)
        {
            ShowError(ex.Message);
        }
    }

    private async Task CompleteAppointmentAsync()
    {
        Appointment? appointment = GetSelectedAppointment();
        if (appointment == null)
        {
            return;
        }

        if (appointment.Status != AppointmentStatuses.Scheduled)
        {
            ShowError("Only scheduled appointments can be marked as completed.");
            return;
        }

        DialogResult confirmation = MessageBox.Show(
            $"Mark the appointment for {appointment.PatientName} as completed?",
            "Confirm Completion",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question
        );

        if (confirmation != DialogResult.Yes)
        {
            return;
        }

        try
        {
            await service.MarkAppointmentCompletedAsync(appointment.AppointmentId);
            await LoadAppointmentsAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Appointment marked as completed.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or SqliteException)
        {
            ShowError(ex.Message);
        }
    }

    private async Task CreatePrescriptionAsync()
    {
        Appointment? appointment = GetSelectedAppointment();
        if (appointment == null)
        {
            return;
        }

        if (appointment.Status == AppointmentStatuses.Cancelled)
        {
            ShowError("A prescription cannot be created for a cancelled appointment.");
            return;
        }

        using PrescriptionDialog dialog = new(appointment);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.CreatePrescriptionAsync(appointment.AppointmentId, dialog.Notes, dialog.Items);
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Prescription submitted to pharmacy.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or SqliteException)
        {
            ShowError(ex.Message);
        }
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(message, "Doctor Workspace", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
