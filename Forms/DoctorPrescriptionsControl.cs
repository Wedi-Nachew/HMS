using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class DoctorPrescriptionsControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly DoctorWorkspaceService service;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private ComboBox cmbStatus = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Button btnView = null!;

    private List<Prescription> allPrescriptions = [];
    private CancellationTokenSource? loadCts;

    public DoctorPrescriptionsControl(AppUser currentUser)
    {
        this.currentUser = AppSession.RequireDoctor(currentUser);
        service = new DoctorWorkspaceService(this.currentUser);

        Dock = DockStyle.Fill;
        BackColor = UIHelper.Background;

        BuildInterface();
        _ = LoadPrescriptionsAsync();
    }

    private void BuildInterface()
    {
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
                "My Prescriptions",
                "Review prescriptions you have issued and their dispensing status."
            ),
            0, 0
        );

        root.Controls.Add(BuildToolbar(), 0, 1);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Doctor prescriptions table");
        ConfigureGridColumns();
        root.Controls.Add(gridContainer, 0, 2);

        UIComponents.BindSelectionButtons(grid, btnView);
        Controls.Add(root);
    }

    private Panel BuildToolbar()
    {
        Panel panel = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.Background
        };

        FlowLayoutPanel actions = UIComponents.CreateToolbar();

        txtSearch = UIComponents.CreateSearchBox("Search patient or notes...", "Search prescriptions", 220, 0);
        txtSearch.TextChanged += (_, _) => ApplyFilter();

        cmbStatus = UIComponents.CreateFilterCombo(
            "Filter by prescription status",
            140,
            1,
            ["All", .. PrescriptionStatuses.All]
        );
        cmbStatus.SelectedIndexChanged += (_, _) => ApplyFilter();

        btnView = UIComponents.CreateActionButton(
            "View Prescription", Color.FromArgb(124, 58, 237), 145, "View Prescription", 2
        );

        Button btnRefresh = UIComponents.CreateActionButton(
            "Refresh", Color.FromArgb(107, 114, 128), 90, "Refresh", 3
        );

        btnView.Click += async (_, _) => await ViewPrescriptionAsync();
        btnRefresh.Click += async (_, _) => await LoadPrescriptionsAsync();

        lblCount = UIComponents.CreateCountLabel("0 prescription(s)");

        actions.Controls.Add(txtSearch);
        actions.Controls.Add(cmbStatus);
        actions.Controls.Add(btnView);
        actions.Controls.Add(btnRefresh);
        actions.Controls.Add(lblCount);

        panel.Controls.Add(actions);
        return panel;
    }

    private void ConfigureGridColumns()
    {
        UIComponents.AddColumn(grid, nameof(Prescription.PrescriptionId), "ID", 10);
        UIComponents.AddColumn(grid, nameof(Prescription.PatientName), "Patient", 28);

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(
            grid, nameof(Prescription.PrescriptionDate), "Date", 24
        );
        dateColumn.DefaultCellStyle.Format = "dd MMM yyyy";

        UIComponents.AddColumn(grid, nameof(Prescription.Status), "Status", 18);
        UIComponents.AddColumn(grid, nameof(Prescription.BillId), "Bill", 12);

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

        UIComponents.SetLoadingState(lblOverlay, "Loading prescriptions...");

        try
        {
            allPrescriptions = await service.GetPrescriptionsAsync(ct);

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
                p.Notes.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        List<Prescription> list = filtered.ToList();
        grid.DataSource = null;
        grid.DataSource = list;
        grid.ClearSelection();

        lblCount.Text = $"{list.Count} prescription(s)";
        UIComponents.UpdateEmptyState(grid, lblOverlay, "No prescriptions found.");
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

    private static void ShowError(string message)
    {
        MessageBox.Show(message, "Doctor Workspace", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
