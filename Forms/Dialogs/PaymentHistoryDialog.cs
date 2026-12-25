using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Forms.Dialogs;

/// <summary>
/// Payment management for a single bill: record, edit, void and refund
/// payments without deleting historical financial records.
/// </summary>
public class PaymentHistoryDialog : ScaledForm
{
    private readonly BillingService service;
    private readonly Action? onChanged;

    private Bill bill;
    private List<Payment> payments;
    private bool isDirty;

    private readonly DataGridView grid = new();
    private readonly Label lblPatient = new();
    private readonly Label lblAmounts = new();
    private Panel notificationBanner = null!;
    private Label lblNotification = null!;

    private Button btnAdd = null!;
    private Button btnEdit = null!;
    private Button btnVoid = null!;
    private Button btnRefund = null!;

    public PaymentHistoryDialog(
        Bill bill,
        List<Payment> payments,
        Action? onChanged = null,
        AppUser? currentUser = null)
    {
        this.bill = bill;
        this.payments = payments;
        this.onChanged = onChanged;
        service = new BillingService(currentUser);

        Text = $"Payments - Bill #{bill.BillId}";
        Size = new Size(880, 540);
        MinimumSize = new Size(740, 440);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 9.5f);

        BuildInterface();
        ApplyLoadedState(invokeCallback: false);
    }

    private void BuildInterface()
    {
        notificationBanner = UIComponents.CreateNotificationBanner(out lblNotification);

        Panel summary = new()
        {
            Dock = DockStyle.Top,
            Height = 88,
            Padding = new Padding(20),
            BackColor = Color.FromArgb(243, 246, 250)
        };

        lblPatient.Location = new Point(20, 12);
        lblPatient.AutoSize = true;
        lblPatient.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        lblPatient.ForeColor = UIHelper.TextDark;

        lblAmounts.Location = new Point(20, 43);
        lblAmounts.AutoSize = true;
        lblAmounts.Font = new Font("Segoe UI", 9.5f);
        lblAmounts.ForeColor = UIHelper.TextMuted;

        summary.Controls.Add(lblPatient);
        summary.Controls.Add(lblAmounts);

        Panel toolbar = new()
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = UIHelper.White,
            Padding = new Padding(16, 6, 16, 6)
        };

        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        btnAdd = UIComponents.CreateActionButton(
            "Add Payment", Color.FromArgb(5, 150, 105), 115, "Add Payment", 0
        );

        btnEdit = UIComponents.CreateActionButton(
            "Edit", Color.FromArgb(75, 85, 99), 75, "Edit Payment", 1
        );

        btnVoid = UIComponents.CreateActionButton(
            "Void", Color.FromArgb(220, 38, 38), 75, "Void Payment", 2
        );

        btnRefund = UIComponents.CreateActionButton(
            "Issue Refund", Color.FromArgb(217, 119, 6), 115, "Issue Refund", 3
        );

        Button btnRefresh = UIComponents.CreateActionButton(
            "Refresh", UIHelper.Primary, 90, "Refresh Payments", 4
        );

        Button btnClose = UIComponents.CreateActionButton(
            "Close", Color.FromArgb(107, 114, 128), 85, "Close", 5
        );

        btnAdd.Click += async (_, _) => await AddPaymentAsync();
        btnEdit.Click += async (_, _) => await EditPaymentAsync();
        btnVoid.Click += async (_, _) => await VoidPaymentAsync();
        btnRefund.Click += async (_, _) => await IssueRefundAsync();
        btnRefresh.Click += async (_, _) => await ReloadAsync();
        btnClose.Click += (_, _) => Close();

        actions.Controls.Add(btnAdd);
        actions.Controls.Add(btnEdit);
        actions.Controls.Add(btnVoid);
        actions.Controls.Add(btnRefund);
        actions.Controls.Add(btnRefresh);
        actions.Controls.Add(btnClose);

        toolbar.Controls.Add(actions);

        ConfigureGrid();
        UIComponents.BindSelectionButtons(grid, btnEdit, btnVoid);

        Controls.Add(grid);
        Controls.Add(toolbar);
        Controls.Add(notificationBanner);
        Controls.Add(summary);

        CancelButton = btnClose;
    }

    private void ConfigureGrid()
    {
        UIComponents.ConfigureGrid(grid, "Payment history table");

        UIComponents.AddColumn(grid, nameof(Payment.PaymentId), "ID", 10);
        UIComponents.AddColumn(grid, nameof(Payment.EntryType), "Type", 14);

        DataGridViewTextBoxColumn amountColumn = UIComponents.AddColumn(
            grid, nameof(Payment.Amount), "Amount", 18
        );
        amountColumn.DefaultCellStyle.Format = "N2";

        DataGridViewTextBoxColumn dateColumn = UIComponents.AddColumn(
            grid, nameof(Payment.PaymentDate), "Date", 20
        );
        dateColumn.DefaultCellStyle.Format = "dd MMM yyyy";

        UIComponents.AddColumn(grid, nameof(Payment.PaymentMethod), "Method", 16);
        UIComponents.AddColumn(grid, nameof(Payment.Status), "Status", 12);
        UIComponents.AddColumn(grid, nameof(Payment.VoidReason), "Reason / Notes", 26);

        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && btnEdit.Enabled)
            {
                await EditPaymentAsync();
            }
        };
    }

    private Payment? GetSelectedPayment()
    {
        return grid.CurrentRow?.DataBoundItem as Payment;
    }

    private async Task AddPaymentAsync()
    {
        if (bill.IsVoided)
        {
            ShowError("Cannot record a payment on a voided bill.");
            return;
        }

        if (bill.Balance <= 0)
        {
            ShowError("This bill has already been fully paid.");
            return;
        }

        using PaymentDialog dialog = new(bill);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        await ExecuteAsync(
            () => service.AddPaymentAsync(dialog.Payment),
            "Payment recorded successfully."
        );
    }

    private async Task EditPaymentAsync()
    {
        Payment? selected = GetSelectedPayment();
        if (selected == null)
        {
            ShowError("Please select a payment to edit.");
            return;
        }

        if (selected.IsVoided || selected.EntryType == PaymentEntryTypes.Refund)
        {
            ShowError("Voided payments and refunds cannot be edited.");
            return;
        }

        using PaymentDialog dialog = new(bill, selected);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        await ExecuteAsync(
            () => service.UpdatePaymentAsync(dialog.Payment),
            "Payment updated successfully."
        );
    }

    private async Task VoidPaymentAsync()
    {
        Payment? selected = GetSelectedPayment();
        if (selected == null)
        {
            ShowError("Please select a payment to void.");
            return;
        }

        if (selected.IsVoided)
        {
            ShowError("This payment has already been voided.");
            return;
        }

        using VoidPaymentDialog dialog = new(selected.PaymentId, selected.Amount);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        await ExecuteAsync(
            () => service.VoidPaymentAsync(selected.PaymentId, dialog.Reason),
            "Payment voided successfully."
        );
    }

    private async Task IssueRefundAsync()
    {
        if (bill.IsVoided)
        {
            ShowError("Cannot issue a refund on a voided bill.");
            return;
        }

        if (bill.TotalPaid <= 0)
        {
            ShowError("There is no net paid balance available to refund.");
            return;
        }

        using RefundPaymentDialog dialog = new(bill);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        int? linkedPaymentId = GetSelectedPayment() is { IsVoided: false, EntryType: PaymentEntryTypes.Payment } p
            ? p.PaymentId
            : null;

        await ExecuteAsync(
            () => service.RecordRefundAsync(
                bill.BillId,
                dialog.RefundAmount,
                dialog.PaymentMethod,
                dialog.Reason,
                linkedPaymentId
            ),
            "Refund recorded successfully."
        );
    }

    private async Task ExecuteAsync(Func<Task> action, string successMessage)
    {
        try
        {
            await action();
            isDirty = true;
            await ReloadAsync();
            UIComponents.ShowNotification(this, notificationBanner, lblNotification, successMessage);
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

    private async Task ReloadAsync(bool invokeCallback = true)
    {
        Bill? latestBill = await service.GetBillAsync(bill.BillId);
        if (latestBill != null)
        {
            bill = latestBill;
        }

        payments = await service.GetPaymentsAsync(bill.BillId);
        ApplyLoadedState(invokeCallback);
    }

    private void ApplyLoadedState(bool invokeCallback)
    {
        grid.DataSource = null;
        grid.DataSource = payments;
        grid.ClearSelection();

        lblPatient.Text = $"Patient: {bill.PatientName}    Bill #{bill.BillId} ({bill.Status})";
        lblAmounts.Text =
            $"Description: {bill.Description}    " +
            $"Total: {bill.TotalAmount:N2}    " +
            $"Net Paid: {bill.TotalPaid:N2}    " +
            $"Balance: {bill.Balance:N2}";

        btnAdd.Enabled = !bill.IsVoided && bill.Balance > 0;
        btnRefund.Enabled = !bill.IsVoided && bill.TotalPaid > 0;

        if (invokeCallback && isDirty)
        {
            onChanged?.Invoke();
        }
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(
            message,
            "Payments",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}
