using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class RefundPaymentDialog : ScaledForm
{
    private readonly NumericUpDown numAmount = new();
    private readonly ComboBox cmbMethod = new();
    private readonly TextBox txtReason = new();
    private readonly decimal maxRefundable;

    public decimal RefundAmount => numAmount.Value;
    public string PaymentMethod => cmbMethod.SelectedItem?.ToString() ?? "Cash";
    public string Reason => txtReason.Text.Trim();

    public RefundPaymentDialog(Bill bill)
    {
        maxRefundable = Money.Round(bill.TotalPaid);

        Text = $"Issue Refund - Bill #{bill.BillId}";
        Size = new Size(500, 380);
        MinimumSize = new Size(500, 380);
        MaximumSize = new Size(500, 380);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 10);

        BuildInterface(bill);
    }

    private void BuildInterface(Bill bill)
    {
        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            ColumnCount = 2,
            RowCount = 5
        };

        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));

        Label lblInfo = new()
        {
            Text = $"Patient: {bill.PatientName}   |   Net Paid: {maxRefundable:N2}",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(lblInfo, 0, 0);
        layout.SetColumnSpan(lblInfo, 2);

        numAmount.Dock = DockStyle.Fill;
        numAmount.DecimalPlaces = 2;
        numAmount.Minimum = 0.01m;
        numAmount.Maximum = Math.Max(0.01m, maxRefundable);
        numAmount.Value = Math.Max(0.01m, maxRefundable);
        numAmount.Font = new Font("Segoe UI", 10);
        numAmount.AccessibleName = "Refund Amount";
        numAmount.TabIndex = 0;

        cmbMethod.Dock = DockStyle.Fill;
        cmbMethod.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbMethod.Font = new Font("Segoe UI", 10);
        cmbMethod.Items.AddRange(["Cash", "Card", "Bank Transfer", "Mobile Money"]);
        cmbMethod.SelectedIndex = 0;
        cmbMethod.AccessibleName = "Refund Method";
        cmbMethod.TabIndex = 1;

        txtReason.Dock = DockStyle.Fill;
        txtReason.Multiline = true;
        txtReason.MaxLength = 500;
        txtReason.Font = new Font("Segoe UI", 10);
        txtReason.BorderStyle = BorderStyle.FixedSingle;
        txtReason.PlaceholderText = "Reason for issuing refund";
        txtReason.AccessibleName = "Refund Reason";
        txtReason.TabIndex = 2;

        AddField(layout, 1, "Refund Amount", numAmount);
        AddField(layout, 2, "Refund Method", cmbMethod);
        AddField(layout, 3, "Reason", txtReason);

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnRefund = UIComponents.CreateActionButton(
            "Issue Refund", Color.FromArgb(217, 119, 6), 130, "Issue Refund", 3
        );
        Button btnCancel = UIComponents.CreateActionButton(
            "Cancel", Color.FromArgb(107, 114, 128), 95, "Cancel", 4
        );

        btnRefund.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(Reason))
            {
                MessageBox.Show(
                    "Please enter a reason for the refund.",
                    "Validation",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                txtReason.Focus();
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        };

        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttons.Controls.Add(btnRefund);
        buttons.Controls.Add(btnCancel);
        layout.Controls.Add(buttons, 0, 4);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);

        AcceptButton = btnRefund;
        CancelButton = btnCancel;
    }

    private static void AddField(TableLayoutPanel layout, int row, string labelText, Control input)
    {
        Label label = new()
        {
            Text = labelText,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = UIHelper.TextMuted,
            TextAlign = ContentAlignment.MiddleLeft
        };
        input.Margin = new Padding(3, 7, 3, 7);
        layout.Controls.Add(label, 0, row);
        layout.Controls.Add(input, 1, row);
    }
}
