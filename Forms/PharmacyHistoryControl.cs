using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class PharmacyHistoryControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly PharmacyService service;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private CheckBox chkDateFilter = null!;
    private DateTimePicker dtpFrom = null!;
    private DateTimePicker dtpTo = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Button btnView = null!;

    private List<Prescription> allDispensed = [];
    private CancellationTokenSource? loadCts;

    public PharmacyHistoryControl(AppUser currentUser)
    {
        this.currentUser = AppSession.RequirePharmacist(currentUser);
        service = new PharmacyService(this.currentUser);

        Dock = DockStyle.Fill;
        BackColor = UIHelper.Background;

        BuildInterface();
        _ = LoadHistoryAsync();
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
                "Dispensing History",
                "Prescriptions that have been dispensed and billed."
            ),
            0, 0
        );

        root.Controls.Add(BuildToolbar(), 0, 1);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Dispensing history table");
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

        txtSearch = UIComponents.CreateSearchBox("Search patient or doctor...", "Search dispensing history", 210, 0);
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

        btnView = UIComponents.CreateActionButton("View Prescription", Color.FromArgb(75, 85, 99), 140, "View Prescription", 4);
        Button btnRefresh = UIComponents.CreateActionButton("Refresh", UIHelper.Primary, 90, "Refresh", 5);

        btnView.Click += async (_, _) => await ViewPrescriptionAsync();
        btnRefresh.Click += async (_, _) => await LoadHistoryAsync();

        lblCount = UIComponents.CreateCountLabel("0 record(s)");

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
        UIComponents.AddColumn(grid, nameof(Prescription.PrescriptionId), "Prescription ID", 11);
        UIComponents.AddColumn(grid, nameof(Prescription.PatientName), "Patient", 22);
        UIComponents.AddColumn(grid, nameof(Prescription.DoctorName), "Doctor", 20);

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(
            grid, nameof(Prescription.PrescriptionDate), "Prescribed Date", 18
        );
        dateColumn.DefaultCellStyle.Format = "dd MMM yyyy";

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

    private async Task LoadHistoryAsync()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Loading dispensing history...");

        try
        {
            allDispensed = (await service.GetAllPrescriptionsAsync(ct))
                .Where(p => p.Status == PrescriptionStatuses.Dispensed)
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
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Could not load dispensing history.");
            ShowError($"Could not load dispensing history: {ex.Message}");
        }
    }

    private void ApplyFilter()
    {
        string keyword = txtSearch.Text.Trim();

        IEnumerable<Prescription> filtered = allDispensed;

        if (chkDateFilter.Checked)
        {
            DateTime from = dtpFrom.Value.Date;
            DateTime to = dtpTo.Value.Date;
            filtered = filtered.Where(p => p.PrescriptionDate.Date >= from && p.PrescriptionDate.Date <= to);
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

        lblCount.Text = $"{list.Count} record(s)";
        UIComponents.UpdateEmptyState(grid, lblOverlay, "No dispensed prescriptions found.");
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
        MessageBox.Show(message, "Dispensing History", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
