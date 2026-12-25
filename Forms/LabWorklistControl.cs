using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class LabWorklistControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly LaboratoryService service;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private ComboBox cmbStatus = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Panel notificationBanner = null!;
    private Label lblNotification = null!;

    private Button btnStart = null!;
    private Button btnEnterResult = null!;

    private List<LabOrder> allOrders = [];
    private CancellationTokenSource? loadCts;

    public LabWorklistControl(AppUser currentUser)
    {
        this.currentUser = AppSession.RequireLaboratoryTechnician(currentUser);
        service = new LaboratoryService(this.currentUser);

        Dock = DockStyle.Fill;
        BackColor = UIHelper.Background;

        BuildInterface();
        _ = LoadWorklistAsync();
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
                "Test Worklist",
                "Start pending tests and record results. Completed tests move to the results page."
            ),
            0, 0
        );

        root.Controls.Add(BuildToolbar(), 0, 1);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Lab worklist table");
        ConfigureGridColumns();
        root.Controls.Add(gridContainer, 0, 2);

        UIComponents.BindSelectionButtons(grid, btnStart, btnEnterResult);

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

        txtSearch = UIComponents.CreateSearchBox("Search patient, doctor or test...", "Search worklist", 220, 0);
        txtSearch.TextChanged += (_, _) => ApplyFilter();

        cmbStatus = UIComponents.CreateFilterCombo(
            "Filter by worklist status",
            140,
            1,
            "All Active",
            LabOrderStatuses.Pending,
            LabOrderStatuses.InProgress
        );
        cmbStatus.SelectedIndexChanged += (_, _) => ApplyFilter();

        btnStart = UIComponents.CreateActionButton("Start Test", Color.FromArgb(37, 99, 235), 105, "Start Test", 2);
        btnEnterResult = UIComponents.CreateActionButton("Enter Result", Color.FromArgb(5, 150, 105), 120, "Enter Result", 3);
        Button btnRefresh = UIComponents.CreateActionButton("Refresh", Color.FromArgb(107, 114, 128), 90, "Refresh", 4);

        btnStart.Click += async (_, _) => await StartSelectedTestAsync();
        btnEnterResult.Click += async (_, _) => await EnterSelectedResultAsync();
        btnRefresh.Click += async (_, _) => await LoadWorklistAsync();

        lblCount = UIComponents.CreateCountLabel("0 order(s)");

        actions.Controls.Add(txtSearch);
        actions.Controls.Add(cmbStatus);
        actions.Controls.Add(btnStart);
        actions.Controls.Add(btnEnterResult);
        actions.Controls.Add(btnRefresh);
        actions.Controls.Add(lblCount);

        panel.Controls.Add(actions);
        return panel;
    }

    private void ConfigureGridColumns()
    {
        UIComponents.AddColumn(grid, nameof(LabOrder.LabOrderId), "Order ID", 8);
        UIComponents.AddColumn(grid, nameof(LabOrder.PatientName), "Patient", 19);
        UIComponents.AddColumn(grid, nameof(LabOrder.DoctorName), "Requesting Doctor", 19);
        UIComponents.AddColumn(grid, nameof(LabOrder.TestName), "Test", 19);

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(
            grid, nameof(LabOrder.OrderedAt), "Order Date", 15
        );
        dateColumn.DefaultCellStyle.Format = "dd MMM yyyy hh:mm tt";

        UIComponents.AddColumn(grid, nameof(LabOrder.Status), "Status", 12);
        UIComponents.AddColumn(grid, nameof(LabOrder.Instructions), "Instructions", 18);
    }

    private async Task LoadWorklistAsync()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Loading laboratory worklist...");

        try
        {
            allOrders = (await service.GetAllOrdersAsync(ct))
                .Where(o => o.Status != LabOrderStatuses.Completed)
                .ToList();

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
        string status = cmbStatus.SelectedItem?.ToString() ?? "All Active";

        IEnumerable<LabOrder> filtered = allOrders;
        if (status != "All Active")
        {
            filtered = filtered.Where(o => o.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            filtered = filtered.Where(o =>
                o.PatientName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                o.DoctorName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                o.TestName.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        List<LabOrder> list = filtered.ToList();
        grid.DataSource = null;
        grid.DataSource = list;
        grid.ClearSelection();

        lblCount.Text = $"{list.Count} order(s)";
        UIComponents.UpdateEmptyState(grid, lblOverlay, "No active laboratory orders found.");
    }

    private LabOrder? GetSelectedOrder() => grid.CurrentRow?.DataBoundItem as LabOrder;

    private async Task StartSelectedTestAsync()
    {
        LabOrder? order = GetSelectedOrder();
        if (order == null)
        {
            return;
        }

        if (order.Status != LabOrderStatuses.Pending)
        {
            ShowError("Only pending laboratory orders can be started.");
            return;
        }

        DialogResult confirmation = MessageBox.Show(
            $"Start the {order.TestName} test for {order.PatientName}?",
            "Start Test",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question
        );

        if (confirmation != DialogResult.Yes)
        {
            return;
        }

        try
        {
            await service.StartTestAsync(order.LabOrderId);
            await LoadWorklistAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Test marked as In Progress.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or SqliteException)
        {
            ShowError(ex.Message);
        }
    }

    private async Task EnterSelectedResultAsync()
    {
        LabOrder? order = GetSelectedOrder();
        if (order == null)
        {
            return;
        }

        if (order.Status != LabOrderStatuses.InProgress)
        {
            ShowError("Start the test before entering its result.");
            return;
        }

        using LabResultEntryDialog dialog = new(order);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.CompleteTestAsync(order.LabOrderId, dialog.ResultText);
            await LoadWorklistAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Result recorded and test completed.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or SqliteException)
        {
            ShowError(ex.Message);
        }
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(message, "Laboratory Worklist", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
