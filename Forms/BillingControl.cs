using HMS.Forms.Dialogs;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms;

public class BillingControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly BillingService service;

    private readonly DataGridView grid = new();
    private TextBox txtSearch = null!;
    private ComboBox cmbStatus = null!;
    private Label lblCount = null!;
    private Label lblOverlay = null!;
    private Panel notificationBanner = null!;
    private Label lblNotification = null!;

    private Button btnAdd = null!;
    private Button btnEdit = null!;
    private Button btnPayment = null!;
    private Button btnHistory = null!;
    private Button btnVoid = null!;

    private CancellationTokenSource? loadCts;

    public BillingControl(AppUser? currentUser = null)
    {
        this.currentUser = AppSession.RequireBillingAccess(currentUser);
        service = new BillingService(this.currentUser);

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
            "Billing & Payments",
            "Manage patient bills, record payments, issue refunds and track balances."
        );

        FlowLayoutPanel toolbar = UIComponents.CreateToolbar();

        txtSearch = UIComponents.CreateSearchBox("Search patient or description...", "Search bills", 220, 0);
        txtSearch.TextChanged += async (_, _) => await RefreshGridAsync();

        cmbStatus = UIComponents.CreateFilterCombo(
            "Filter by bill status",
            145,
            1,
            ["All", .. BillStatuses.FilterAll]
        );
        cmbStatus.SelectedIndexChanged += async (_, _) => await RefreshGridAsync();

        btnAdd = UIComponents.CreateActionButton("+ New Bill", UIHelper.Primary, 105, "New Bill", 2);
        btnEdit = UIComponents.CreateActionButton("Edit", Color.FromArgb(75, 85, 99), 75, "Edit Bill", 3);
        btnPayment = UIComponents.CreateActionButton("Record Payment", Color.FromArgb(5, 150, 105), 130, "Record Payment", 4);
        btnHistory = UIComponents.CreateActionButton("Payments", Color.FromArgb(75, 85, 99), 95, "View Payments", 5);
        btnVoid = UIComponents.CreateActionButton("Void Bill", Color.FromArgb(220, 38, 38), 95, "Void Bill", 6);

        btnAdd.Click += async (_, _) => await AddBillAsync();
        btnEdit.Click += async (_, _) => await EditBillAsync();
        btnPayment.Click += async (_, _) => await RecordPaymentAsync();
        btnHistory.Click += async (_, _) => await ViewPaymentHistoryAsync();
        btnVoid.Click += async (_, _) => await VoidBillAsync();

        lblCount = UIComponents.CreateCountLabel("0 bill(s)");

        toolbar.Controls.Add(txtSearch);
        toolbar.Controls.Add(cmbStatus);
        toolbar.Controls.Add(btnAdd);
        toolbar.Controls.Add(btnEdit);
        toolbar.Controls.Add(btnPayment);
        toolbar.Controls.Add(btnHistory);
        toolbar.Controls.Add(btnVoid);
        toolbar.Controls.Add(lblCount);

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Bills table");

        UIComponents.AddColumn(grid, nameof(Bill.BillId), "Bill ID", 7);
        UIComponents.AddColumn(grid, nameof(Bill.PatientName), "Patient", 17);
        UIComponents.AddColumn(grid, nameof(Bill.Description), "Description", 20);

        DataGridViewTextBoxColumn totalColumn = UIComponents.AddColumn(grid, nameof(Bill.TotalAmount), "Total", 12);
        totalColumn.DefaultCellStyle.Format = "N2";

        DataGridViewTextBoxColumn paidColumn = UIComponents.AddColumn(grid, nameof(Bill.TotalPaid), "Paid", 12);
        paidColumn.DefaultCellStyle.Format = "N2";

        DataGridViewTextBoxColumn balanceColumn = UIComponents.AddColumn(grid, nameof(Bill.Balance), "Balance", 12);
        balanceColumn.DefaultCellStyle.Format = "N2";

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(grid, nameof(Bill.BillDate), "Bill Date", 10);
        dateColumn.DefaultCellStyle.Format = "dd MMM yyyy";

        UIComponents.AddColumn(grid, nameof(Bill.Status), "Status", 10);

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnEdit.Enabled)
            {
                await EditBillAsync();
            }
        };

        UIComponents.BindSelectionButtons(grid, btnEdit, btnPayment, btnHistory, btnVoid);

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

        UIComponents.SetLoadingState(lblOverlay, "Loading bills...");

        string keyword = txtSearch.Text.Trim();
        string? status = cmbStatus.SelectedItem?.ToString();

        try
        {
            List<Bill> bills =
                string.IsNullOrWhiteSpace(keyword) &&
                (string.IsNullOrWhiteSpace(status) || status == "All")
                    ? await service.GetAllBillsAsync(ct)
                    : await service.SearchBillsAsync(keyword, status, ct);

            if (ct.IsCancellationRequested || IsDisposed)
            {
                return;
            }

            grid.DataSource = null;
            grid.DataSource = bills;
            grid.ClearSelection();

            lblCount.Text = $"{bills.Count} bill(s)";
            UIComponents.UpdateEmptyState(grid, lblOverlay, "No bills match the current filter.");
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or UnauthorizedAccessException)
        {
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Unable to load bills.");
            ShowError(ex.Message);
        }
    }

    private Bill? GetSelectedBill() => grid.CurrentRow?.DataBoundItem as Bill;

    private async Task AddBillAsync()
    {
        try
        {
            if (!(await new PatientService(currentUser).GetAllAsync()).Any())
            {
                ShowError("Please register a patient before creating a bill.");
                return;
            }
        }
        catch (Exception ex) when (ex is SqliteException or UnauthorizedAccessException)
        {
            ShowError(ex.Message);
            return;
        }

        using BillDialog dialog = new();
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.AddBillAsync(dialog.Bill);
            await RefreshGridAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Bill created successfully.");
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

    private async Task EditBillAsync()
    {
        Bill? selected = GetSelectedBill();
        if (selected == null)
        {
            return;
        }

        if (selected.IsVoided)
        {
            ShowError("Voided bills cannot be edited.");
            return;
        }

        using BillDialog dialog = new(selected);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        dialog.Bill.BillId = selected.BillId;

        try
        {
            await service.UpdateBillAsync(dialog.Bill);
            await RefreshGridAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Bill updated successfully.");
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

    private async Task RecordPaymentAsync()
    {
        Bill? selected = GetSelectedBill();
        if (selected == null)
        {
            return;
        }

        if (selected.IsVoided)
        {
            ShowError("Cannot record a payment against a voided bill.");
            return;
        }

        if (selected.Balance <= 0)
        {
            ShowError("This bill has already been fully paid.");
            return;
        }

        using PaymentDialog dialog = new(selected);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.AddPaymentAsync(dialog.Payment);
            await RefreshGridAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, "Payment recorded successfully.");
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

    private async Task ViewPaymentHistoryAsync()
    {
        Bill? selected = GetSelectedBill();
        if (selected == null)
        {
            return;
        }

        try
        {
            Bill? latestBill = await service.GetBillAsync(selected.BillId);
            if (latestBill == null)
            {
                ShowError("The selected bill could not be found.");
                return;
            }

            List<Payment> payments = await service.GetPaymentsAsync(latestBill.BillId);

            using PaymentHistoryDialog dialog = new(
                latestBill,
                payments,
                () => _ = RefreshGridAsync(),
                currentUser
            );

            dialog.ShowDialog(FindForm());
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            ShowError(ex.Message);
        }
    }

    private async Task VoidBillAsync()
    {
        Bill? selected = GetSelectedBill();
        if (selected == null)
        {
            return;
        }

        if (selected.IsVoided)
        {
            ShowError("This bill has already been voided.");
            return;
        }

        using VoidBillDialog dialog = new(selected.BillId, selected.PatientName, selected.TotalAmount);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await service.VoidBillAsync(selected.BillId, dialog.Reason);
            await RefreshGridAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, $"Bill #{selected.BillId} voided.");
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
            "Billing & Payments",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}
