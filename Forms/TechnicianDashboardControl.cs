using HMS.Data;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

/// <summary>
/// Laboratory technician overview page. The daily worklist and
/// completed results live on their own pages.
/// </summary>
public class LabTechnicianDashboardControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly Action<string> navigateTo;

    private readonly LaboratoryService service;

    private readonly FlowLayoutPanel summaryPanel = new();
    private readonly DataGridView pendingGrid = new();

    private List<LabOrder> orders = new();

    public LabTechnicianDashboardControl(
        AppUser currentUser,
        Action<string> navigateTo)
    {
        this.currentUser = currentUser;
        this.navigateTo = navigateTo;

        if (currentUser.Role != UserRoles.LaboratoryTechnician)
        {
            throw new UnauthorizedAccessException(
                "A laboratory technician account is required."
            );
        }

        service = new LaboratoryService(currentUser);
        Dock = DockStyle.Fill;
        BackColor = UIHelper.Background;

        BuildInterface();
        _ = LoadDashboardAsync();
    }

    private void BuildInterface()
    {
        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(5),
            BackColor = UIHelper.Background
        };

        root.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100)
        );

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 95));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(
            UIComponents.CreatePageHeader(
                $"Welcome, {currentUser.FullName}",
                "Laboratory overview. Open the worklist or completed results from the sidebar."
            ),
            0, 0
        );

        summaryPanel.Dock = DockStyle.Fill;
        summaryPanel.FlowDirection = FlowDirection.LeftToRight;
        summaryPanel.WrapContents = false;
        summaryPanel.AutoScroll = true;
        summaryPanel.BackColor = UIHelper.Background;
        summaryPanel.Padding = new Padding(0, 5, 0, 5);

        root.Controls.Add(summaryPanel, 0, 1);
        root.Controls.Add(BuildQuickActions(), 0, 2);
        root.Controls.Add(BuildWorkspace(), 0, 3);

        Controls.Add(root);
    }

    private Panel BuildQuickActions()
    {
        Panel panel = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.Background
        };

        FlowLayoutPanel actions = UIComponents.CreateToolbar();

        Button btnWorklist = UIComponents.CreateActionButton(
            "Test Worklist", UIHelper.Primary, 130
        );

        Button btnResults = UIComponents.CreateActionButton(
            "Completed Results", Color.FromArgb(5, 150, 105), 145
        );

        Button btnRefresh = UIComponents.CreateActionButton(
            "Refresh", Color.FromArgb(107, 114, 128), 90
        );

        btnWorklist.Click += (_, _) => navigateTo("Test Worklist");
        btnResults.Click += (_, _) => navigateTo("Completed Results");
        btnRefresh.Click += async (_, _) => await LoadDashboardAsync();

        actions.Controls.Add(btnWorklist);
        actions.Controls.Add(btnResults);
        actions.Controls.Add(btnRefresh);

        panel.Controls.Add(actions);

        return panel;
    }

    private Control BuildWorkspace()
    {
        ConfigureGrid();

        return UIComponents.CreateSection(
            "Active Worklist", pendingGrid
        );
    }

    private void ConfigureGrid()
    {
        UIComponents.ConfigureGrid(pendingGrid);

        UIComponents.AddColumn(
            pendingGrid, nameof(LabOrder.LabOrderId), "Order", 10
        );

        UIComponents.AddColumn(
            pendingGrid, nameof(LabOrder.PatientName), "Patient", 25
        );

        UIComponents.AddColumn(
            pendingGrid, nameof(LabOrder.DoctorName), "Requesting Doctor", 25
        );

        UIComponents.AddColumn(
            pendingGrid, nameof(LabOrder.TestName), "Test", 25
        );

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(
            pendingGrid, nameof(LabOrder.OrderedAt), "Ordered", 20
        );

        dateColumn.DefaultCellStyle.Format = "dd MMM hh:mm tt";

        UIComponents.AddColumn(
            pendingGrid, nameof(LabOrder.Status), "Status", 15
        );

        pendingGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                navigateTo("Test Worklist");
            }
        };
    }

    private async Task LoadDashboardAsync()
    {
        try
        {
            orders = await service.GetAllOrdersAsync();
            if (IsDisposed) return;

            pendingGrid.DataSource = null;
            pendingGrid.DataSource = orders
                .Where(o => o.Status != LabOrderStatuses.Completed)
                .ToList();

            pendingGrid.ClearSelection();

            UpdateSummaryCards();
        }
        catch (SqliteException ex)
        {
            ShowError(
                $"Could not load laboratory orders: {ex.Message}"
            );
        }
    }

    private void UpdateSummaryCards()
    {
        summaryPanel.Controls.Clear();

        int pending = orders.Count(o => o.Status == LabOrderStatuses.Pending);
        int inProgress = orders.Count(o => o.Status == LabOrderStatuses.InProgress);
        int completed = orders.Count(o => o.Status == LabOrderStatuses.Completed);

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "Pending Tests",
                pending.ToString("N0"),
                Color.FromArgb(217, 119, 6)
            )
        );

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "In Progress",
                inProgress.ToString("N0"),
                UIHelper.Primary
            )
        );

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "Completed",
                completed.ToString("N0"),
                Color.FromArgb(5, 150, 105)
            )
        );

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "Total Orders",
                orders.Count.ToString("N0"),
                Color.FromArgb(75, 85, 99)
            )
        );
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(
            message,
            "Laboratory Dashboard",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}
