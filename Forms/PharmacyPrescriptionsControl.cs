using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class PharmacyPrescriptionsControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly PharmacyService service;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private ComboBox cmbStatus = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Panel notificationBanner = null!;
    private Label lblNotification = null!;

    private Button btnView = null!;
    private Button btnDispense = null!;

    private List<Prescription> allPrescriptions = [];
    private CancellationTokenSource? loadCts;

    public PharmacyPrescriptionsControl(AppUser currentUser)
    {
        this.currentUser = AppSession.RequirePharmacist(currentUser);
        service = new PharmacyService(this.currentUser);

        Dock = DockStyle.Fill;
        BackColor = UIHelper.Background;

        BuildInterface();
        _ = LoadPrescriptionsAsync();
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(
            UIComponents.CreatePageHeader(
                "Prescription Queue",
                "Review pending prescriptions and dispense medication to patients."
            ),
            0, 0
        );

        root.Controls.Add(BuildToolbar(), 0, 1);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Prescription queue table");
        ConfigureGridColumns();
        root.Controls.Add(gridContainer, 0, 2);

        UIComponents.BindSelectionButtons(grid, btnView, btnDispense);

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

        txtSearch = UIComponents.CreateSearchBox("Search patient or doctor...", "Search prescriptions", 215, 0);
        txtSearch.TextChanged += (_, _) => ApplyFilter();

        cmbStatus = UIComponents.CreateFilterCombo(
            "Filter by prescription status",
            140,
            1,
            ["All", .. PrescriptionStatuses.All]
        );
        cmbStatus.SelectedItem = PrescriptionStatuses.Pending;
        cmbStatus.SelectedIndexChanged += (_, _) => ApplyFilter();

        btnView = UIComponents.CreateActionButton("View Prescription", Color.FromArgb(75, 85, 99), 140, "View Prescription", 2);
        btnDispense = UIComponents.CreateActionButton("Dispense", Color.FromArgb(5, 150, 105), 110, "Dispense Prescription", 3);
        Button btnRefresh = UIComponents.CreateActionButton("Refresh", UIHelper.Primary, 90, "Refresh", 4);

        btnView.Click += async (_, _) => await ViewPrescriptionAsync();
        btnDispense.Click += async (_, _) => await DispensePrescriptionAsync();
        btnRefresh.Click += async (_, _) => await LoadPrescriptionsAsync();

        lblCount = UIComponents.CreateCountLabel("0 prescription(s)");

        actions.Controls.Add(txtSearch);
        actions.Controls.Add(cmbStatus);
        actions.Controls.Add(btnView);
        actions.Controls.Add(btnDispense);
        actions.Controls.Add(btnRefresh);
        actions.Controls.Add(lblCount);

        panel.Controls.Add(actions);
        return panel;
    }

    private void ConfigureGridColumns()
    {
        UIComponents.AddColumn(grid, nameof(Prescription.PrescriptionId), "Prescription ID", 11);
        UIComponents.AddColumn(grid, nameof(Prescription.PatientName), "Patient", 20);
        UIComponents.AddColumn(grid, nameof(Prescription.DoctorName), "Doctor", 20);

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(
            grid, nameof(Prescription.PrescriptionDate), "Prescribed Date", 18
        );
        dateColumn.DefaultCellStyle.Format = "dd MMM yyyy hh:mm tt";

        UIComponents.AddColumn(grid, nameof(Prescription.Status), "Status", 13);
        UIComponents.AddColumn(grid, nameof(Prescription.BillId), "Bill ID", 10);

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnView.Enabled)
            {
                await ViewPrescriptionAsync();
            }
        };
    }

    private async Task LoadPrescriptionsAsync()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Loading prescription queue...");

        try
        {
            allPrescriptions = await service.GetAllPrescriptionsAsync(ct);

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
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Could not load prescriptions.");
            ShowError($"Could not load prescriptions: {ex.Message}");
        }
    }

    private void ApplyFilter()
    {
        string keyword = txtSearch.Text.Trim();
        string status = cmbStatus.SelectedItem?.ToString() ?? "All";

        IEnumerable<Prescription> filtered = allPrescriptions;
        if (status != "All")
        {
            filtered = filtered.Where(p => p.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            filtered = filtered.Where(p =>
                p.PatientName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                p.DoctorName.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        List<Prescription> list = filtered.ToList();
        grid.DataSource = null;
        grid.DataSource = list;
        grid.ClearSelection();

        lblCount.Text = $"{list.Count} prescription(s)";
        UIComponents.UpdateEmptyState(grid, lblOverlay, "No prescriptions match the current filter.");
    }

    private Prescription? GetSelectedPrescription() => grid.CurrentRow?.DataBoundItem as Prescription;

    private async Task ViewPrescriptionAsync()
    {
        Prescription? selected = GetSelectedPrescription();
        if (selected == null)
        {
            return;
        }

        try
        {
            List<PrescriptionItem> items = await service.GetPrescriptionItemsAsync(selected.PrescriptionId);
            using PrescriptionDetailsDialog dialog = new(selected, items);
            dialog.ShowDialog(FindForm());
        }
        catch (SqliteException ex)
        {
            ShowError($"Could not load prescription: {ex.Message}");
        }
    }

    private async Task DispensePrescriptionAsync()
    {
        Prescription? selected = GetSelectedPrescription();
        if (selected == null)
        {
            return;
        }

        if (selected.Status != PrescriptionStatuses.Pending)
        {
            ShowError("Only pending prescriptions can be dispensed.");
            return;
        }

        try
        {
            List<PrescriptionItem> items = await service.GetPrescriptionItemsAsync(selected.PrescriptionId);
            using PharmacyDispenseDialog dialog = new(selected, items);

            if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            {
                return;
            }

            int billId = await service.DispensePrescriptionAsync(selected.PrescriptionId, dialog.UnitPrices);
            await LoadPrescriptionsAsync();

            UIComponents.ShowNotification(
                this,
                notificationBanner,
                lblNotification,
                $"Prescription dispensed. Bill #{billId} created ({dialog.TotalAmount:N2})."
            );
        }
        catch (Exception ex) when (ex is InvalidOperationException or SqliteException)
        {
            ShowError(ex.Message);
        }
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(message, "Pharmacist Workspace", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
