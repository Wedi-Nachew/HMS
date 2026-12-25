using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class AppointmentsControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly AppointmentService service;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private ComboBox cmbStatus = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Panel notificationBanner = null!;
    private Label lblNotification = null!;

    private Button btnAdd = null!;
    private Button btnEdit = null!;
    private Button btnDelete = null!;

    private CancellationTokenSource? loadCts;

    public AppointmentsControl(AppUser? currentUser = null)
    {
        this.currentUser = AppSession.RequireClinicalAccess(currentUser);
        service = new AppointmentService(this.currentUser);

        BackColor = UIHelper.Background;
        Dock = DockStyle.Fill;

        InitializeControl();
        _ = LoadAppointmentsAsync();
    }

    private void InitializeControl()
    {
        notificationBanner = UIComponents.CreateNotificationBanner(out lblNotification);

        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UIHelper.Background
        };

        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Panel header = UIComponents.CreatePageHeader(
            "Appointment Management",
            "Schedule and manage patient appointments"
        );

        FlowLayoutPanel toolbar = UIComponents.CreateToolbar();

        txtSearch = UIComponents.CreateSearchBox("Search appointments...", "Search appointments", 235, 0);
        txtSearch.TextChanged += async (_, _) => await LoadAppointmentsAsync();

        cmbStatus = UIComponents.CreateFilterCombo(
            "Filter by appointment status",
            140,
            1,
            "All",
            AppointmentStatuses.Scheduled,
            AppointmentStatuses.Completed,
            AppointmentStatuses.Cancelled
        );
        cmbStatus.SelectedIndexChanged += async (_, _) => await LoadAppointmentsAsync();

        btnAdd = UIComponents.CreateActionButton("New Appointment", UIHelper.Primary, 140, "New Appointment", 2);
        btnEdit = UIComponents.CreateActionButton("Edit", Color.FromArgb(75, 85, 99), 85, "Edit Appointment", 3);
        btnDelete = UIComponents.CreateActionButton("Delete", Color.FromArgb(220, 53, 69), 85, "Delete Appointment", 4);

        btnAdd.Click += async (_, _) => await AddAppointmentAsync();
        btnEdit.Click += async (_, _) => await EditAppointmentAsync();
        btnDelete.Click += async (_, _) => await DeleteAppointmentAsync();

        lblCount = UIComponents.CreateCountLabel("Total: 0 appointment(s)");

        toolbar.Controls.Add(txtSearch);
        toolbar.Controls.Add(cmbStatus);
        toolbar.Controls.Add(btnAdd);
        toolbar.Controls.Add(btnEdit);
        toolbar.Controls.Add(btnDelete);
        toolbar.Controls.Add(lblCount);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Appointments table");

        UIComponents.AddColumn(grid, nameof(Appointment.AppointmentId), "ID", 6);
        UIComponents.AddColumn(grid, nameof(Appointment.PatientName), "Patient", 17);
        UIComponents.AddColumn(grid, nameof(Appointment.DoctorName), "Doctor", 17);

        DataGridViewTextBoxColumn dateCol = UIComponents.AddColumn(
            grid, nameof(Appointment.AppointmentDate), "Date and Time", 17
        );
        dateCol.DefaultCellStyle.Format = "dd MMM yyyy hh:mm tt";

        UIComponents.AddColumn(grid, nameof(Appointment.Reason), "Reason", 25);
        UIComponents.AddColumn(grid, nameof(Appointment.Status), "Status", 12);

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnEdit.Enabled)
            {
                await EditAppointmentAsync();
            }
        };

        UIComponents.BindSelectionButtons(grid, btnEdit, btnDelete);

        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(toolbar, 0, 1);
        layout.Controls.Add(gridContainer, 0, 2);

        Controls.Add(layout);
        Controls.Add(notificationBanner);
    }

    private async Task LoadAppointmentsAsync()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Loading appointments...");

        string keyword = txtSearch.Text.Trim();
        string? status = cmbStatus.SelectedItem?.ToString();

        try
        {
            List<Appointment> appointments =
                string.IsNullOrWhiteSpace(keyword) &&
                (string.IsNullOrWhiteSpace(status) || status == "All")
                    ? await service.GetAllAsync(ct)
                    : await service.SearchAsync(keyword, status, ct);

            if (ct.IsCancellationRequested || IsDisposed)
            {
                return;
            }

            grid.DataSource = null;
            grid.DataSource = appointments;
            grid.ClearSelection();

            lblCount.Text = $"Total: {appointments.Count} appointment(s)";
            UIComponents.UpdateEmptyState(
                grid,
                lblOverlay,
                "No appointments match the current filter."
            );
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or UnauthorizedAccessException)
        {
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Unable to load appointments.");
            ShowError("Unable to load appointments.", ex);
        }
    }

    private Appointment? GetSelectedAppointment() => grid.CurrentRow?.DataBoundItem as Appointment;

    private async Task AddAppointmentAsync()
    {
        try
        {
            PatientService patientService = new(currentUser);
            DoctorService doctorService = new(currentUser);
            if (!(await patientService.GetAllAsync()).Any())
            {
                MessageBox.Show("Please register at least one patient first.", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!(await doctorService.GetAllAsync()).Any())
            {
                MessageBox.Show("Please add at least one doctor first.", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
        }
        catch (Exception ex) when (ex is SqliteException or UnauthorizedAccessException)
        {
            ShowError("Unable to prepare appointment dialog.", ex);
            return;
        }

        using AppointmentDialog dialog = new();
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.AddAsync(dialog.Appointment);
            txtSearch.Clear();
            cmbStatus.SelectedIndex = 0;
            await LoadAppointmentsAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Appointment scheduled successfully.");
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError("Unable to schedule appointment.", ex);
        }
    }

    private async Task EditAppointmentAsync()
    {
        Appointment? selected = GetSelectedAppointment();
        if (selected is null)
        {
            return;
        }

        using AppointmentDialog dialog = new(selected);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.UpdateAsync(dialog.Appointment);
            await LoadAppointmentsAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Appointment updated successfully.");
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError("Unable to update appointment.", ex);
        }
    }

    private async Task DeleteAppointmentAsync()
    {
        Appointment? selected = GetSelectedAppointment();
        if (selected is null)
        {
            return;
        }

        DialogResult confirmation = MessageBox.Show(
            $"Are you sure you want to delete the appointment for {selected.PatientName}?",
            "Confirm Deletion",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question
        );

        if (confirmation != DialogResult.Yes)
        {
            return;
        }

        try
        {
            await service.DeleteAsync(selected.AppointmentId);
            await LoadAppointmentsAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Appointment deleted.");
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError("Unable to delete appointment.", ex);
        }
    }

    private static void ShowError(string title, Exception ex)
    {
        AppLogger.Error("AppointmentsControl", title, ex);
        MessageBox.Show($"{title}\n\n{ex.Message}", "Appointments", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
