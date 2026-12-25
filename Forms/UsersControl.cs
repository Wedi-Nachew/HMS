using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class UsersControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly UserService service;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private ComboBox cmbRole = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Panel notificationBanner = null!;
    private Label lblNotification = null!;

    private Button btnAdd = null!;
    private Button btnEdit = null!;
    private Button btnDelete = null!;

    private List<AppUser> allUsers = [];
    private CancellationTokenSource? loadCts;

    public UsersControl(AppUser currentUser)
    {
        this.currentUser = AppSession.RequireAdministrator(currentUser);
        service = new UserService(this.currentUser);

        Dock = DockStyle.Fill;
        BackColor = UIHelper.Background;

        BuildInterface();
        _ = RefreshGridAsync();
    }

    private void BuildInterface()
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
            "User Accounts",
            "Create accounts and assign system roles."
        );

        FlowLayoutPanel toolbar = UIComponents.CreateToolbar();

        txtSearch = UIComponents.CreateSearchBox("Search name or username...", "Search users", 230, 0);
        txtSearch.TextChanged += (_, _) => ApplyFilter();

        cmbRole = UIComponents.CreateFilterCombo(
            "Filter by role",
            175,
            1,
            ["All", .. UserRoles.All]
        );
        cmbRole.SelectedIndexChanged += (_, _) => ApplyFilter();

        btnAdd = UIComponents.CreateActionButton("+ New Account", UIHelper.Primary, 125, "Create User Account", 2);
        btnEdit = UIComponents.CreateActionButton("Edit", Color.FromArgb(75, 85, 99), 80, "Edit User Account", 3);
        btnDelete = UIComponents.CreateActionButton("Delete", Color.FromArgb(220, 38, 38), 85, "Delete User Account", 4);

        btnAdd.Click += async (_, _) => await AddUserAsync();
        btnEdit.Click += async (_, _) => await EditUserAsync();
        btnDelete.Click += async (_, _) => await DeleteUserAsync();

        lblCount = UIComponents.CreateCountLabel("0 account(s)");

        toolbar.Controls.Add(txtSearch);
        toolbar.Controls.Add(cmbRole);
        toolbar.Controls.Add(btnAdd);
        toolbar.Controls.Add(btnEdit);
        toolbar.Controls.Add(btnDelete);
        toolbar.Controls.Add(lblCount);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "User accounts table");

        UIComponents.AddColumn(grid, nameof(AppUser.UserId), "ID", 8);
        UIComponents.AddColumn(grid, nameof(AppUser.FullName), "Full Name", 24);
        UIComponents.AddColumn(grid, nameof(AppUser.Username), "Username", 18);
        UIComponents.AddColumn(grid, nameof(AppUser.Role), "Role", 23);
        UIComponents.AddColumn(grid, nameof(AppUser.DoctorName), "Linked Doctor", 27);

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnEdit.Enabled)
            {
                await EditUserAsync();
            }
        };

        UIComponents.BindSelectionButtons(grid, btnEdit, btnDelete);

        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(toolbar, 0, 1);
        layout.Controls.Add(gridContainer, 0, 2);

        Controls.Add(layout);
        Controls.Add(notificationBanner);
    }

    private async Task RefreshGridAsync()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Loading user accounts...");

        try
        {
            allUsers = await service.GetAllAsync(ct);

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
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Unable to load accounts.");
            ShowError(ex.Message);
        }
    }

    private void ApplyFilter()
    {
        string keyword = txtSearch.Text.Trim();
        string roleFilter = cmbRole.SelectedItem?.ToString() ?? "All";

        IEnumerable<AppUser> filtered = allUsers;
        if (roleFilter != "All")
        {
            filtered = filtered.Where(u => u.Role == roleFilter);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            filtered = filtered.Where(u =>
                u.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                u.Username.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                u.DoctorName.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        List<AppUser> result = filtered.ToList();
        grid.DataSource = null;
        grid.DataSource = result;
        grid.ClearSelection();

        lblCount.Text = $"{result.Count} account(s)";
        UIComponents.UpdateEmptyState(grid, lblOverlay, "No user accounts match your filter.");
    }

    private AppUser? GetSelectedUser() => grid.CurrentRow?.DataBoundItem as AppUser;

    private async Task AddUserAsync()
    {
        using UserDialog dialog = new();
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.AddAsync(dialog.User, dialog.NewPassword);
            await RefreshGridAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "User account created successfully.");
        }
        catch (InvalidOperationException ex)
        {
            ShowError(ex.Message);
        }
        catch (SqliteException ex)
        {
            ShowDatabaseError(ex);
        }
    }

    private async Task EditUserAsync()
    {
        AppUser? selected = GetSelectedUser();
        if (selected == null)
        {
            return;
        }

        using UserDialog dialog = new(selected);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.UpdateAsync(dialog.User, dialog.NewPassword);
            await RefreshGridAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "User account updated successfully.");
        }
        catch (InvalidOperationException ex)
        {
            ShowError(ex.Message);
        }
        catch (SqliteException ex)
        {
            ShowDatabaseError(ex);
        }
    }

    private async Task DeleteUserAsync()
    {
        AppUser? selected = GetSelectedUser();
        if (selected == null)
        {
            return;
        }

        DialogResult confirmation = MessageBox.Show(
            $"Are you sure you want to delete the account belonging to {selected.FullName}?",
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
            await service.DeleteAsync(selected.UserId);
            await RefreshGridAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "User account deleted.");
        }
        catch (InvalidOperationException ex)
        {
            ShowError(ex.Message);
        }
        catch (SqliteException ex)
        {
            ShowDatabaseError(ex);
        }
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(
            message,
            "User Accounts",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }

    private static void ShowDatabaseError(SqliteException ex)
    {
        if (ex.SqliteErrorCode == 19)
        {
            ShowError(
                "The username may already exist, or the selected doctor " +
                "may already be linked to another account."
            );
            return;
        }

        ShowError($"Database error: {ex.Message}");
    }
}
