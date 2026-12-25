using HMS.Data;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

/// <summary>
/// Pharmacist overview page. The prescription queue and dispensing
/// history live on their own pages.
/// </summary>
public class PharmacistDashboardControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly Action<string> navigateTo;

    private readonly PharmacyService service;

    private readonly FlowLayoutPanel summaryPanel = new();
    private readonly DataGridView pendingGrid = new();

    private List<Prescription> prescriptions = new();

    public PharmacistDashboardControl(
        AppUser currentUser,
        Action<string> navigateTo)
    {
        this.currentUser = currentUser;
        this.navigateTo = navigateTo;

        if (currentUser.Role != UserRoles.Pharmacist)
        {
            throw new UnauthorizedAccessException(
                "A pharmacist account is required."
            );
        }

        service = new PharmacyService(currentUser);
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
                "Pharmacy overview. Open the prescription queue or dispensing history from the sidebar."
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

        Button btnQueue = UIComponents.CreateActionButton(
            "Prescription Queue", UIHelper.Primary, 150
        );

        Button btnHistory = UIComponents.CreateActionButton(
            "Dispensing History", Color.FromArgb(5, 150, 105), 145
        );

        Button btnRefresh = UIComponents.CreateActionButton(
            "Refresh", Color.FromArgb(107, 114, 128), 90
        );

        btnQueue.Click += (_, _) => navigateTo("Prescription Queue");
        btnHistory.Click += (_, _) => navigateTo("Dispensing History");
        btnRefresh.Click += async (_, _) => await LoadDashboardAsync();

        actions.Controls.Add(btnQueue);
        actions.Controls.Add(btnHistory);
        actions.Controls.Add(btnRefresh);

        panel.Controls.Add(actions);

        return panel;
    }

    private Control BuildWorkspace()
    {
        ConfigureGrid();

        return UIComponents.CreateSection(
            "Prescription Queue", pendingGrid
        );
    }

    private void ConfigureGrid()
    {
        UIComponents.ConfigureGrid(pendingGrid);

        UIComponents.AddColumn(
            pendingGrid, nameof(Prescription.PrescriptionId), "ID", 10
        );

        UIComponents.AddColumn(
            pendingGrid, nameof(Prescription.PatientName), "Patient", 25
        );

        UIComponents.AddColumn(
            pendingGrid, nameof(Prescription.DoctorName), "Doctor", 25
        );

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(
            pendingGrid, nameof(Prescription.PrescriptionDate), "Prescribed", 22
        );

        dateColumn.DefaultCellStyle.Format = "dd MMM yyyy hh:mm tt";

        UIComponents.AddColumn(
            pendingGrid, nameof(Prescription.Status), "Status", 15
        );

        pendingGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                navigateTo("Prescription Queue");
            }
        };
    }

    private async Task LoadDashboardAsync()
    {
        try
        {
            prescriptions = await service.GetAllPrescriptionsAsync();
            if (IsDisposed) return;

            pendingGrid.DataSource = null;
            pendingGrid.DataSource = prescriptions
                .Where(p => p.Status == PrescriptionStatuses.Pending)
                .ToList();

            pendingGrid.ClearSelection();

            UpdateSummaryCards();
        }
        catch (SqliteException ex)
        {
            ShowError($"Could not load prescriptions: {ex.Message}");
        }
    }

    private void UpdateSummaryCards()
    {
        summaryPanel.Controls.Clear();

        int pending = prescriptions.Count(p => p.Status == PrescriptionStatuses.Pending);
        int dispensed = prescriptions.Count(p => p.Status == PrescriptionStatuses.Dispensed);
        int cancelled = prescriptions.Count(p => p.Status == PrescriptionStatuses.Cancelled);

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "Pending Prescriptions",
                pending.ToString("N0"),
                Color.FromArgb(217, 119, 6)
            )
        );

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "Dispensed Prescriptions",
                dispensed.ToString("N0"),
                Color.FromArgb(5, 150, 105)
            )
        );

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "Cancelled Prescriptions",
                cancelled.ToString("N0"),
                Color.FromArgb(220, 38, 38)
            )
        );

        summaryPanel.Controls.Add(
            UIComponents.CreateSummaryCard(
                "Total Prescriptions",
                prescriptions.Count.ToString("N0"),
                Color.FromArgb(75, 85, 99)
            )
        );
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(
            message,
            "Pharmacist Dashboard",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}
