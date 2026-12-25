using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class AdmissionsControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly AdmissionService service;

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

    public AdmissionsControl(AppUser? currentUser = null)
    {
        this.currentUser = AppSession.RequireClinicalAccess(currentUser);
        service = new AdmissionService(this.currentUser);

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
            "Admissions",
            "Manage patient admissions, ward assignments and discharges."
        );

        FlowLayoutPanel toolbar = UIComponents.CreateToolbar();

        txtSearch = UIComponents.CreateSearchBox("Search patient, ward or room...", "Search admissions", 250, 0);
        txtSearch.TextChanged += async (_, _) => await RefreshGridAsync();

        cmbStatus = UIComponents.CreateFilterCombo(
            "Filter by admission status",
            135,
            1,
            "All",
            AdmissionStatuses.Admitted,
            AdmissionStatuses.Discharged
        );
        cmbStatus.SelectedIndexChanged += async (_, _) => await RefreshGridAsync();

        btnAdd = UIComponents.CreateActionButton("+ New Admission", UIHelper.Primary, 140, "New Admission", 2);
        btnEdit = UIComponents.CreateActionButton("Edit", Color.FromArgb(75, 85, 99), 85, "Edit Admission", 3);
        btnDelete = UIComponents.CreateActionButton("Delete", Color.FromArgb(220, 38, 38), 85, "Delete Admission", 4);

        btnAdd.Click += async (_, _) => await AddAdmissionAsync();
        btnEdit.Click += async (_, _) => await EditAdmissionAsync();
        btnDelete.Click += async (_, _) => await DeleteAdmissionAsync();

        lblCount = UIComponents.CreateCountLabel("0 record(s)");

        toolbar.Controls.Add(txtSearch);
        toolbar.Controls.Add(cmbStatus);
        toolbar.Controls.Add(btnAdd);
        toolbar.Controls.Add(btnEdit);
        toolbar.Controls.Add(btnDelete);
        toolbar.Controls.Add(lblCount);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Admissions table");

        UIComponents.AddColumn(grid, nameof(Admission.AdmissionId), "ID", 7);
        UIComponents.AddColumn(grid, nameof(Admission.PatientName), "Patient", 20);
        UIComponents.AddColumn(grid, nameof(Admission.Ward), "Ward", 15);
        UIComponents.AddColumn(grid, nameof(Admission.RoomNumber), "Room", 10);

        DataGridViewTextBoxColumn admissionDateColumn = UIComponents.AddColumn(
            grid, nameof(Admission.AdmissionDate), "Admission Date", 15
        );
        admissionDateColumn.DefaultCellStyle.Format = "dd MMM yyyy";

        DataGridViewTextBoxColumn dischargeDateColumn = UIComponents.AddColumn(
            grid, nameof(Admission.DischargeDate), "Discharge Date", 15
        );
        dischargeDateColumn.DefaultCellStyle.Format = "dd MMM yyyy";

        UIComponents.AddColumn(grid, nameof(Admission.Status), "Status", 12);

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnEdit.Enabled)
            {
                await EditAdmissionAsync();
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

        UIComponents.SetLoadingState(lblOverlay, "Loading admissions...");

        string keyword = txtSearch.Text.Trim();
        string? status = cmbStatus.SelectedItem?.ToString();

        try
        {
            List<Admission> admissions =
                string.IsNullOrWhiteSpace(keyword) &&
                (string.IsNullOrWhiteSpace(status) || status == "All")
                    ? await service.GetAllAsync(ct)
                    : await service.SearchAsync(keyword, status, ct);

            if (ct.IsCancellationRequested || IsDisposed)
            {
                return;
            }

            grid.DataSource = null;
            grid.DataSource = admissions;
            grid.ClearSelection();

            lblCount.Text = $"{admissions.Count} record(s)";
            UIComponents.UpdateEmptyState(grid, lblOverlay, "No admissions found.");
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or UnauthorizedAccessException)
        {
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Unable to load admissions.");
            ShowError(ex.Message);
        }
    }

    private Admission? GetSelectedAdmission() => grid.CurrentRow?.DataBoundItem as Admission;

    private async Task AddAdmissionAsync()
    {
        using AdmissionDialog dialog = new();
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.AddAsync(dialog.Admission);
            await RefreshGridAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Admission added successfully.");
        }
        catch (InvalidOperationException ex)
        {
            ShowError(ex.Message);
        }
        catch (SqliteException ex)
        {
            ShowError($"Database error: {ex.Message}");
        }
    }

    private async Task EditAdmissionAsync()
    {
        Admission? selected = GetSelectedAdmission();
        if (selected == null)
        {
            return;
        }

        using AdmissionDialog dialog = new(selected);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        dialog.Admission.AdmissionId = selected.AdmissionId;

        try
        {
            await service.UpdateAsync(dialog.Admission);
            await RefreshGridAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Admission updated successfully.");
        }
        catch (InvalidOperationException ex)
        {
            ShowError(ex.Message);
        }
        catch (SqliteException ex)
        {
            ShowError($"Database error: {ex.Message}");
        }
    }

    private async Task DeleteAdmissionAsync()
    {
        Admission? selected = GetSelectedAdmission();
        if (selected == null)
        {
            return;
        }

        DialogResult confirmation = MessageBox.Show(
            $"Delete admission #{selected.AdmissionId} for {selected.PatientName}?",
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
            await service.DeleteAsync(selected.AdmissionId);
            await RefreshGridAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Admission deleted.");
        }
        catch (InvalidOperationException ex)
        {
            ShowError(ex.Message);
        }
        catch (SqliteException ex)
        {
            ShowError($"Database error: {ex.Message}");
        }
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(
            message,
            "Admissions",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}
