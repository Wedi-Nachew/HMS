using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class LabResultsControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly LaboratoryService service;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private DateTimePicker dtpFrom = null!;
    private DateTimePicker dtpTo = null!;
    private CheckBox chkDateFilter = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Button btnView = null!;

    private List<LabOrder> allOrders = [];
    private CancellationTokenSource? loadCts;

    public LabResultsControl(AppUser currentUser)
    {
        this.currentUser = AppSession.RequireLaboratoryTechnician(currentUser);
        service = new LaboratoryService(this.currentUser);

        Dock = DockStyle.Fill;
        BackColor = UIHelper.Background;

        BuildInterface();
        _ = LoadResultsAsync();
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
                "Completed Results",
                "Review results that have already been entered and released."
            ),
            0, 0
        );

        root.Controls.Add(BuildToolbar(), 0, 1);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Completed lab results table");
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

        txtSearch = UIComponents.CreateSearchBox("Search patient, doctor or test...", "Search completed results", 215, 0);
        txtSearch.TextChanged += (_, _) => ApplyFilter();

        chkDateFilter = new CheckBox
        {
            Text = "Date range",
            AutoSize = true,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            ForeColor = UIHelper.TextMuted,
            Margin = new Padding(4, 10, 4, 0),
            AccessibleName = "Enable date filter",
            TabIndex = 1
        };

        dtpFrom = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "dd MMM yyyy",
            Size = new Size(120, 34),
            Value = DateTime.Today.AddDays(-29),
            Enabled = false,
            Font = new Font("Segoe UI", 9.5f),
            Margin = new Padding(2, 4, 4, 3),
            AccessibleName = "From date",
            TabIndex = 2
        };

        dtpTo = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "dd MMM yyyy",
            Size = new Size(120, 34),
            Value = DateTime.Today,
            Enabled = false,
            Font = new Font("Segoe UI", 9.5f),
            Margin = new Padding(2, 4, 8, 3),
            AccessibleName = "To date",
            TabIndex = 3
        };

        chkDateFilter.CheckedChanged += (_, _) =>
        {
            dtpFrom.Enabled = chkDateFilter.Checked;
            dtpTo.Enabled = chkDateFilter.Checked;
            ApplyFilter();
        };
        dtpFrom.ValueChanged += (_, _) => ApplyFilter();
        dtpTo.ValueChanged += (_, _) => ApplyFilter();

        btnView = UIComponents.CreateActionButton("View Result", Color.FromArgb(5, 150, 105), 115, "View Result", 4);
        Button btnRefresh = UIComponents.CreateActionButton("Refresh", Color.FromArgb(107, 114, 128), 90, "Refresh", 5);

        btnView.Click += async (_, _) => await ViewSelectedResultAsync();
        btnRefresh.Click += async (_, _) => await LoadResultsAsync();

        lblCount = UIComponents.CreateCountLabel("0 result(s)");

        actions.Controls.Add(txtSearch);
        actions.Controls.Add(chkDateFilter);
        actions.Controls.Add(dtpFrom);
        actions.Controls.Add(dtpTo);
        actions.Controls.Add(btnView);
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

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnView.Enabled)
            {
                await ViewSelectedResultAsync();
            }
        };
    }

    private async Task LoadResultsAsync()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Loading completed results...");

        try
        {
            allOrders = (await service.GetAllOrdersAsync(ct))
                .Where(o => o.Status == LabOrderStatuses.Completed)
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
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Could not load completed results.");
            ShowError($"Could not load completed results: {ex.Message}");
        }
    }

    private void ApplyFilter()
    {
        string keyword = txtSearch.Text.Trim();

        IEnumerable<LabOrder> filtered = allOrders;

        if (chkDateFilter.Checked)
        {
            DateTime from = dtpFrom.Value.Date;
            DateTime to = dtpTo.Value.Date;
            filtered = filtered.Where(o => o.OrderedAt.Date >= from && o.OrderedAt.Date <= to);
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

        lblCount.Text = $"{list.Count} result(s)";
        UIComponents.UpdateEmptyState(grid, lblOverlay, "No completed results found.");
    }

    private LabOrder? GetSelectedOrder() => grid.CurrentRow?.DataBoundItem as LabOrder;

    private async Task ViewSelectedResultAsync()
    {
        LabOrder? order = GetSelectedOrder();
        if (order == null)
        {
            return;
        }

        try
        {
            LabResult? result = await service.GetResultAsync(order.LabOrderId);
            if (result == null)
            {
                ShowError("The test is marked completed, but no result was found.");
                return;
            }

            using LabResultDialog dialog = new(result);
            dialog.ShowDialog(FindForm());
        }
        catch (SqliteException ex)
        {
            ShowError($"Could not load the result: {ex.Message}");
        }
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(message, "Laboratory Results", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
