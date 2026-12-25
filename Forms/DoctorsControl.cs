using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class DoctorsControl : ScaledUserControl
{
    private sealed record DepartmentFilterItem(int? DepartmentId, string Name)
    {
        public override string ToString() => Name;
    }

    private readonly AppUser currentUser;
    private readonly DoctorService service;
    private readonly DepartmentService departmentService;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private ComboBox cmbDepartment = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Panel notificationBanner = null!;
    private Label lblNotification = null!;

    private Button btnAdd = null!;
    private Button btnEdit = null!;
    private Button btnDelete = null!;

    private CancellationTokenSource? loadCts;

    public DoctorsControl(AppUser? currentUser = null)
    {
        this.currentUser = AppSession.RequireAdministrator(currentUser);
        service = new DoctorService(this.currentUser);
        departmentService = new DepartmentService(this.currentUser);

        BackColor = UIHelper.Background;
        Dock = DockStyle.Fill;

        InitializeControl();
        _ = InitializeDataAsync();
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
            "Doctor Management",
            "Manage doctors and their department assignments"
        );

        FlowLayoutPanel toolbar = UIComponents.CreateToolbar();

        txtSearch = UIComponents.CreateSearchBox("Search doctors...", "Search doctors", 240, 0);
        txtSearch.TextChanged += async (_, _) => await LoadDoctorsAsync();

        cmbDepartment = UIComponents.CreateFilterCombo("Filter by department", 175, 1);
        cmbDepartment.Items.Add(new DepartmentFilterItem(null, "All Departments"));
        cmbDepartment.SelectedIndex = 0;
        cmbDepartment.SelectedIndexChanged += async (_, _) => await LoadDoctorsAsync();

        btnAdd = UIComponents.CreateActionButton("Add Doctor", UIHelper.Primary, 115, "Add Doctor", 2);
        btnEdit = UIComponents.CreateActionButton("Edit", Color.FromArgb(75, 85, 99), 85, "Edit Doctor", 3);
        btnDelete = UIComponents.CreateActionButton("Delete", Color.FromArgb(220, 53, 69), 85, "Delete Doctor", 4);

        btnAdd.Click += async (_, _) => await AddDoctorAsync();
        btnEdit.Click += async (_, _) => await EditDoctorAsync();
        btnDelete.Click += async (_, _) => await DeleteDoctorAsync();

        lblCount = UIComponents.CreateCountLabel("Total: 0 doctor(s)");

        toolbar.Controls.Add(txtSearch);
        toolbar.Controls.Add(cmbDepartment);
        toolbar.Controls.Add(btnAdd);
        toolbar.Controls.Add(btnEdit);
        toolbar.Controls.Add(btnDelete);
        toolbar.Controls.Add(lblCount);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Doctors table");

        UIComponents.AddColumn(grid, nameof(Doctor.DoctorId), "ID", 6);
        UIComponents.AddColumn(grid, nameof(Doctor.FullName), "Doctor Name", 19);
        UIComponents.AddColumn(grid, nameof(Doctor.Gender), "Gender", 9);
        UIComponents.AddColumn(grid, nameof(Doctor.Specialization), "Specialization", 16);
        UIComponents.AddColumn(grid, nameof(Doctor.Phone), "Phone", 13);
        UIComponents.AddColumn(grid, nameof(Doctor.Email), "Email", 18);
        UIComponents.AddColumn(grid, nameof(Doctor.DepartmentName), "Department", 19);

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnEdit.Enabled)
            {
                await EditDoctorAsync();
            }
        };

        UIComponents.BindSelectionButtons(grid, btnEdit, btnDelete);

        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(toolbar, 0, 1);
        layout.Controls.Add(gridContainer, 0, 2);

        Controls.Add(layout);
        Controls.Add(notificationBanner);
    }

    private async Task InitializeDataAsync()
    {
        try
        {
            List<Department> departments = await departmentService.GetAllAsync();
            if (!IsDisposed)
            {
                foreach (Department dep in departments)
                {
                    cmbDepartment.Items.Add(new DepartmentFilterItem(dep.DepartmentId, dep.Name));
                }
            }
        }
        catch (Exception ex) when (ex is SqliteException or UnauthorizedAccessException)
        {
            AppLogger.Warning("DoctorsControl", $"Could not populate department filter: {ex.Message}");
        }

        await LoadDoctorsAsync();
    }

    private async Task LoadDoctorsAsync()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Loading doctors...");

        string keyword = txtSearch.Text.Trim();
        int? departmentId = (cmbDepartment.SelectedItem as DepartmentFilterItem)?.DepartmentId;

        try
        {
            List<Doctor> doctors = string.IsNullOrWhiteSpace(keyword) && !departmentId.HasValue
                ? await service.GetAllAsync(ct)
                : await service.SearchAsync(keyword, departmentId, ct);

            if (ct.IsCancellationRequested || IsDisposed)
            {
                return;
            }

            grid.DataSource = null;
            grid.DataSource = doctors;
            grid.ClearSelection();

            lblCount.Text = $"Total: {doctors.Count} doctor(s)";
            UIComponents.UpdateEmptyState(
                grid,
                lblOverlay,
                string.IsNullOrWhiteSpace(keyword) && !departmentId.HasValue
                    ? "No doctors registered yet."
                    : "No doctors match your filters."
            );
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or UnauthorizedAccessException)
        {
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Unable to load doctors.");
            ShowError("Unable to load doctors.", ex);
        }
    }

    private Doctor? GetSelectedDoctor() => grid.CurrentRow?.DataBoundItem as Doctor;

    private async Task AddDoctorAsync()
    {
        using DoctorDialog dialog = new();
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.AddAsync(dialog.Doctor);
            txtSearch.Clear();
            cmbDepartment.SelectedIndex = 0;
            await LoadDoctorsAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Doctor added successfully.");
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError("Unable to add doctor.", ex);
        }
    }

    private async Task EditDoctorAsync()
    {
        Doctor? selected = GetSelectedDoctor();
        if (selected is null)
        {
            return;
        }

        using DoctorDialog dialog = new(selected);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.UpdateAsync(dialog.Doctor);
            await LoadDoctorsAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Doctor updated successfully.");
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError("Unable to update doctor.", ex);
        }
    }

    private async Task DeleteDoctorAsync()
    {
        Doctor? selected = GetSelectedDoctor();
        if (selected is null)
        {
            return;
        }

        DialogResult confirmation = MessageBox.Show(
            $"Are you sure you want to delete Dr. {selected.FullName}?",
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
            await service.DeleteAsync(selected.DoctorId);
            await LoadDoctorsAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Doctor deleted.");
        }
        catch (SqliteException)
        {
            MessageBox.Show(
                "This doctor cannot be deleted because they may have existing appointments or linked accounts.",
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
        AppLogger.Error("DoctorsControl", title, ex);
        MessageBox.Show($"{title}\n\n{ex.Message}", "Doctors", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
