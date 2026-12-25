using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class PatientsControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly PatientService service;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Panel notificationBanner = null!;
    private Label lblNotification = null!;

    private Button btnAdd = null!;
    private Button btnEdit = null!;
    private Button btnDelete = null!;

    private CancellationTokenSource? loadCts;

    public PatientsControl(AppUser? currentUser = null)
    {
        this.currentUser = AppSession.RequireClinicalAccess(currentUser);
        service = new PatientService(this.currentUser);

        BackColor = UIHelper.Background;
        Dock = DockStyle.Fill;

        InitializeControl();
        _ = LoadPatientsAsync();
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
            "Patient Management",
            "Register and manage patient records"
        );

        FlowLayoutPanel toolbar = UIComponents.CreateToolbar();

        txtSearch = UIComponents.CreateSearchBox("Search patients...", "Search patients", 260, 0);
        txtSearch.TextChanged += async (_, _) => await LoadPatientsAsync(txtSearch.Text);

        btnAdd = UIComponents.CreateActionButton("Register Patient", UIHelper.Primary, 135, "Register Patient", 1);
        btnEdit = UIComponents.CreateActionButton("Edit", Color.FromArgb(75, 85, 99), 90, "Edit Patient", 2);
        btnDelete = UIComponents.CreateActionButton("Delete", Color.FromArgb(220, 53, 69), 90, "Delete Patient", 3);

        btnAdd.Click += async (_, _) => await AddPatientAsync();
        btnEdit.Click += async (_, _) => await EditPatientAsync();
        btnDelete.Click += async (_, _) => await DeletePatientAsync();

        lblCount = UIComponents.CreateCountLabel("Total: 0 patient(s)");

        toolbar.Controls.Add(txtSearch);
        toolbar.Controls.Add(btnAdd);
        toolbar.Controls.Add(btnEdit);
        toolbar.Controls.Add(btnDelete);
        toolbar.Controls.Add(lblCount);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Patients table");

        UIComponents.AddColumn(grid, nameof(Patient.PatientId), "ID", 6);
        UIComponents.AddColumn(grid, nameof(Patient.FullName), "Patient Name", 19);
        UIComponents.AddColumn(grid, nameof(Patient.Gender), "Gender", 9);
        UIComponents.AddColumn(grid, nameof(Patient.Age), "Age", 6);

        DataGridViewTextBoxColumn dobColumn = UIComponents.AddColumn(
            grid, nameof(Patient.DateOfBirth), "Date of Birth", 13
        );
        dobColumn.DefaultCellStyle.Format = "dd MMM yyyy";

        UIComponents.AddColumn(grid, nameof(Patient.Phone), "Phone", 13);
        UIComponents.AddColumn(grid, nameof(Patient.Address), "Address", 20);
        UIComponents.AddColumn(grid, nameof(Patient.BloodGroup), "Blood Group", 9);

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnEdit.Enabled)
            {
                await EditPatientAsync();
            }
        };

        UIComponents.BindSelectionButtons(grid, btnEdit, btnDelete);

        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(toolbar, 0, 1);
        layout.Controls.Add(gridContainer, 0, 2);

        Controls.Add(layout);
        Controls.Add(notificationBanner);
    }

    private async Task LoadPatientsAsync(string keyword = "")
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Loading patients...");

        try
        {
            List<Patient> patients = string.IsNullOrWhiteSpace(keyword)
                ? await service.GetAllAsync(ct)
                : await service.SearchAsync(keyword, ct);

            if (ct.IsCancellationRequested || IsDisposed)
            {
                return;
            }

            grid.DataSource = null;
            grid.DataSource = patients;
            grid.ClearSelection();

            lblCount.Text = $"Total: {patients.Count} patient(s)";
            UIComponents.UpdateEmptyState(
                grid,
                lblOverlay,
                string.IsNullOrWhiteSpace(keyword)
                    ? "No patients registered yet."
                    : "No patients match your search."
            );
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer search/load request.
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or UnauthorizedAccessException)
        {
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Unable to load patients.");
            ShowError("Unable to load patients.", ex);
        }
    }

    private Patient? GetSelectedPatient() => grid.CurrentRow?.DataBoundItem as Patient;

    private async Task AddPatientAsync()
    {
        using PatientDialog dialog = new();
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.AddAsync(dialog.Patient);
            txtSearch.Clear();
            await LoadPatientsAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Patient registered successfully.");
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError("Unable to register the patient.", ex);
        }
    }

    private async Task EditPatientAsync()
    {
        Patient? selected = GetSelectedPatient();
        if (selected is null)
        {
            return;
        }

        using PatientDialog dialog = new(selected);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.UpdateAsync(dialog.Patient);
            await LoadPatientsAsync(txtSearch.Text);
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Patient information updated.");
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError("Unable to update the patient.", ex);
        }
    }

    private async Task DeletePatientAsync()
    {
        Patient? selected = GetSelectedPatient();
        if (selected is null)
        {
            return;
        }

        DialogResult confirmation = MessageBox.Show(
            $"Are you sure you want to delete {selected.FullName}?",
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
            await service.DeleteAsync(selected.PatientId);
            await LoadPatientsAsync(txtSearch.Text);
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Patient deleted.");
        }
        catch (SqliteException)
        {
            MessageBox.Show(
                "This patient cannot be deleted because existing records, " +
                "such as appointments, admissions, or bills, reference this patient.",
                "Deletion Restricted",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static void ShowError(string title, Exception ex)
    {
        AppLogger.Error("PatientsControl", title, ex);
        MessageBox.Show($"{title}\n\n{ex.Message}", "Patients", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
