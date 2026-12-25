using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class DoctorLabOrdersControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly DoctorWorkspaceService service;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private ComboBox cmbStatus = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Button btnViewResult = null!;

    private List<LabOrder> allOrders = [];
    private CancellationTokenSource? loadCts;

    public DoctorLabOrdersControl(AppUser currentUser)
    {
        this.currentUser = AppSession.RequireDoctor(currentUser);
        service = new DoctorWorkspaceService(this.currentUser);

        Dock = DockStyle.Fill;
        BackColor = UIHelper.Background;

        BuildInterface();
        _ = LoadLabOrdersAsync();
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
                "Laboratory Orders",
                "Track the tests you requested and review completed results."
            ),
            0, 0
        );

        root.Controls.Add(BuildToolbar(), 0, 1);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Doctor lab orders table");
        ConfigureGridColumns();
        root.Controls.Add(gridContainer, 0, 2);

        UIComponents.BindSelectionButtons(grid, btnViewResult);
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

        txtSearch = UIComponents.CreateSearchBox("Search patient or test...", "Search lab orders", 220, 0);
        txtSearch.TextChanged += (_, _) => ApplyFilter();

        cmbStatus = UIComponents.CreateFilterCombo(
            "Filter by lab order status",
            140,
            1,
            ["All", .. LabOrderStatuses.All]
        );
        cmbStatus.SelectedIndexChanged += (_, _) => ApplyFilter();

        btnViewResult = UIComponents.CreateActionButton(
            "View Test Result", Color.FromArgb(5, 150, 105), 140, "View Test Result", 2
        );

        Button btnRefresh = UIComponents.CreateActionButton(
            "Refresh", Color.FromArgb(107, 114, 128), 90, "Refresh", 3
        );

        btnViewResult.Click += async (_, _) => await ViewTestResultAsync();
        btnRefresh.Click += async (_, _) => await LoadLabOrdersAsync();

        lblCount = UIComponents.CreateCountLabel("0 order(s)");

        actions.Controls.Add(txtSearch);
        actions.Controls.Add(cmbStatus);
        actions.Controls.Add(btnViewResult);
        actions.Controls.Add(btnRefresh);
        actions.Controls.Add(lblCount);

        panel.Controls.Add(actions);
        return panel;
    }

    private void ConfigureGridColumns()
    {
        UIComponents.AddColumn(grid, nameof(LabOrder.LabOrderId), "Order", 10);
        UIComponents.AddColumn(grid, nameof(LabOrder.PatientName), "Patient", 25);
        UIComponents.AddColumn(grid, nameof(LabOrder.TestName), "Test", 30);
        UIComponents.AddColumn(grid, nameof(LabOrder.Status), "Status", 15);

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(
            grid, nameof(LabOrder.OrderedAt), "Ordered", 20
        );
        dateColumn.DefaultCellStyle.Format = "dd MMM yyyy hh:mm tt";

        UIComponents.AddColumn(grid, nameof(LabOrder.Instructions), "Instructions", 25);

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnViewResult.Enabled)
            {
                await ViewTestResultAsync();
            }
        };
    }

    private async Task LoadLabOrdersAsync()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Loading laboratory orders...");

        try
        {
            allOrders = await service.GetLabOrdersAsync(ct);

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
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Could not load laboratory orders.");
            ShowError($"Could not load laboratory orders: {ex.Message}");
        }
    }

    private void ApplyFilter()
    {
        string keyword = txtSearch.Text.Trim();
        string status = cmbStatus.SelectedItem?.ToString() ?? "All";

        IEnumerable<LabOrder> filtered = allOrders;
        if (status != "All")
        {
            filtered = filtered.Where(o => o.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            filtered = filtered.Where(o =>
                o.PatientName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                o.TestName.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        List<LabOrder> list = filtered.ToList();
        grid.DataSource = null;
        grid.DataSource = list;
        grid.ClearSelection();

        lblCount.Text = $"{list.Count} order(s)";
        UIComponents.UpdateEmptyState(grid, lblOverlay, "No laboratory orders found.");
    }

    private LabOrder? GetSelectedOrder() => grid.CurrentRow?.DataBoundItem as LabOrder;

    private async Task ViewTestResultAsync()
    {
        LabOrder? order = GetSelectedOrder();
        if (order == null)
        {
            return;
        }

        if (order.Status != LabOrderStatuses.Completed)
        {
            ShowError("The laboratory result is not available yet. The test must be completed first.");
            return;
        }

        try
        {
            LabResult? result = await service.GetLabResultAsync(order.LabOrderId);
            if (result == null)
            {
                ShowError("The result could not be found for this laboratory order.");
                return;
            }

            using LabResultDialog dialog = new(result);
            dialog.ShowDialog(FindForm());
        }
        catch (SqliteException ex)
        {
            ShowError($"Could not retrieve the result: {ex.Message}");
        }
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(message, "Doctor Workspace", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
