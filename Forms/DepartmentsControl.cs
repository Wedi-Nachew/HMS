using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class DepartmentsControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly DepartmentService service;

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

    public DepartmentsControl(AppUser? currentUser = null)
    {
        this.currentUser = AppSession.RequireAdministrator(currentUser);
        service = new DepartmentService(this.currentUser);

        BackColor = UIHelper.Background;
        Dock = DockStyle.Fill;

        InitializeControl();
        _ = LoadDepartmentsAsync();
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
            "Department Management",
            "Manage hospital departments and their information."
        );

        FlowLayoutPanel toolbar = UIComponents.CreateToolbar();

        txtSearch = UIComponents.CreateSearchBox("Search departments...", "Search departments", 260, 0);
        txtSearch.TextChanged += async (_, _) => await LoadDepartmentsAsync(txtSearch.Text);

        btnAdd = UIComponents.CreateActionButton("+ Add Department", UIHelper.Primary, 145, "Add Department", 1);
        btnEdit = UIComponents.CreateActionButton("Edit", Color.FromArgb(75, 85, 99), 85, "Edit Department", 2);
        btnDelete = UIComponents.CreateActionButton("Delete", Color.FromArgb(220, 53, 69), 85, "Delete Department", 3);

        btnAdd.Click += async (_, _) => await AddDepartmentAsync();
        btnEdit.Click += async (_, _) => await EditDepartmentAsync();
        btnDelete.Click += async (_, _) => await DeleteDepartmentAsync();

        lblCount = UIComponents.CreateCountLabel("Total: 0 department(s)");

        toolbar.Controls.Add(txtSearch);
        toolbar.Controls.Add(btnAdd);
        toolbar.Controls.Add(btnEdit);
        toolbar.Controls.Add(btnDelete);
        toolbar.Controls.Add(lblCount);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Departments table");

        UIComponents.AddColumn(grid, nameof(Department.DepartmentId), "ID", 12);
        UIComponents.AddColumn(grid, nameof(Department.Name), "Department Name", 35);
        UIComponents.AddColumn(grid, nameof(Department.Description), "Description", 53);

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnEdit.Enabled)
            {
                await EditDepartmentAsync();
            }
        };

        UIComponents.BindSelectionButtons(grid, btnEdit, btnDelete);

        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(toolbar, 0, 1);
        layout.Controls.Add(gridContainer, 0, 2);

        Controls.Add(layout);
        Controls.Add(notificationBanner);
    }

    private async Task LoadDepartmentsAsync(string keyword = "")
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Loading departments...");

        try
        {
            List<Department> departments = string.IsNullOrWhiteSpace(keyword)
                ? await service.GetAllAsync(ct)
                : await service.SearchAsync(keyword, ct);

            if (ct.IsCancellationRequested || IsDisposed)
            {
                return;
            }

            grid.DataSource = null;
            grid.DataSource = departments;
            grid.ClearSelection();

            lblCount.Text = $"Total: {departments.Count} department(s)";
            UIComponents.UpdateEmptyState(
                grid,
                lblOverlay,
                string.IsNullOrWhiteSpace(keyword)
                    ? "No departments found."
                    : "No departments match your search."
            );
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or UnauthorizedAccessException)
        {
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Unable to load departments.");
            ShowError("Unable to load departments", ex);
        }
    }

    private Department? GetSelectedDepartment() => grid.CurrentRow?.DataBoundItem as Department;

    private async Task AddDepartmentAsync()
    {
        using DepartmentDialog dialog = new();
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.AddAsync(dialog.Department);
            await LoadDepartmentsAsync(txtSearch.Text);
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Department added successfully.");
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            MessageBox.Show(
                "A department with this name already exists.",
                "Duplicate Department",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError("Unable to add department", ex);
        }
    }

    private async Task EditDepartmentAsync()
    {
        Department? selected = GetSelectedDepartment();
        if (selected is null)
        {
            return;
        }

        using DepartmentDialog dialog = new(selected);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.UpdateAsync(dialog.Department);
            await LoadDepartmentsAsync(txtSearch.Text);
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Department updated successfully.");
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            MessageBox.Show(
                "A department with this name already exists.",
                "Duplicate Department",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError("Unable to update department.", ex);
        }
    }

    private async Task DeleteDepartmentAsync()
    {
        Department? selected = GetSelectedDepartment();
        if (selected is null)
        {
            return;
        }

        DialogResult confirmation = MessageBox.Show(
            $"Are you sure you want to delete '{selected.Name}'?",
            "Confirm Deletion",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning
        );

        if (confirmation != DialogResult.Yes)
        {
            return;
        }

        try
        {
            await service.DeleteAsync(selected.DepartmentId);
            await LoadDepartmentsAsync(txtSearch.Text);
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Department deleted.");
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            MessageBox.Show(
                "This department cannot be deleted because it is associated with one or more doctors.",
                "Deletion Restricted",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError("Unable to delete department.", ex);
        }
    }

    private static void ShowError(string message, Exception ex)
    {
        AppLogger.Error("DepartmentsControl", message, ex);
        MessageBox.Show(
            $"{message}\n\n{ex.Message}",
            "Departments",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error
        );
    }
}
