using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class PaymentDialog : ScaledForm
{
    private readonly Bill bill;
    private readonly Payment? existingPayment;

    private readonly NumericUpDown numAmount = new();
    private readonly ComboBox cmbMethod = new();
    private readonly DateTimePicker dtpPaymentDate = new();

    public Payment Payment { get; private set; } = new();

    public PaymentDialog(Bill selectedBill, Payment? existingPayment = null)
    {
        bill = selectedBill;
        this.existingPayment = existingPayment;

        Text = existingPayment == null
            ? "Record Payment"
            : "Edit Payment";
        Size = new Size(520, 390);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 10);

        BuildInterface();
    }

    private void BuildInterface()
    {
        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(25),
            ColumnCount = 2,
            RowCount = 5
        };

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 35)
        );

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 65)
        );

        for (int i = 0; i < 4; i++)
        {
            layout.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 55)
            );
        }

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 65)
        );

        Label lblBalance = new()
        {
            Text = bill.Balance.ToString("N2"),
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            ForeColor = UIHelper.Primary,
            TextAlign = ContentAlignment.MiddleLeft,
            Dock = DockStyle.Fill
        };

        decimal maximumAmount = existingPayment == null
            ? bill.Balance
            : bill.Balance + existingPayment.Amount;

        if (maximumAmount < 0.01m)
        {
            maximumAmount = 0.01m;
        }

        numAmount.DecimalPlaces = 2;
        numAmount.Minimum = 0.01m;
        numAmount.Maximum = maximumAmount;

        decimal initialAmount = existingPayment == null
            ? maximumAmount
            : Math.Min(existingPayment.Amount, maximumAmount);

        if (initialAmount < 0.01m)
        {
            initialAmount = 0.01m;
        }

        numAmount.Value = initialAmount;
        numAmount.ThousandsSeparator = true;
        numAmount.Dock = DockStyle.Fill;

        cmbMethod.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbMethod.Items.AddRange(new object[]
        {
            "Cash",
            "Bank Transfer",
            "Mobile Payment",
            "Card",
            "Other"
        });
        cmbMethod.SelectedIndex = 0;
        cmbMethod.Dock = DockStyle.Fill;

        if (existingPayment != null)
        {
            int methodIndex = cmbMethod.Items.IndexOf(
                existingPayment.PaymentMethod
            );

            if (methodIndex >= 0)
            {
                cmbMethod.SelectedIndex = methodIndex;
            }
            else
            {
                cmbMethod.Items.Add(existingPayment.PaymentMethod);
                cmbMethod.SelectedItem = existingPayment.PaymentMethod;
            }
        }

        dtpPaymentDate.Format = DateTimePickerFormat.Custom;
        dtpPaymentDate.CustomFormat = "dd MMM yyyy";
        dtpPaymentDate.MaxDate = DateTime.Today;
        dtpPaymentDate.Dock = DockStyle.Fill;

        if (existingPayment != null)
        {
            dtpPaymentDate.Value = existingPayment.PaymentDate.Date >
                DateTime.Today
                ? DateTime.Today
                : existingPayment.PaymentDate.Date;
        }

        AddField(layout, 0, "Outstanding Balance", lblBalance);
        AddField(layout, 1, "Payment Amount", numAmount);
        AddField(layout, 2, "Payment Method", cmbMethod);
        AddField(layout, 3, "Payment Date", dtpPaymentDate);

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnSave = new()
        {
            Text = existingPayment == null
                ? "Record Payment"
                : "Save Changes",
            Size = new Size(135, 38),
            BackColor = UIHelper.Primary,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(5)
        };

        Button btnCancel = new()
        {
            Text = "Cancel",
            Size = new Size(100, 38),
            BackColor = Color.FromArgb(243, 244, 246),
            ForeColor = UIHelper.TextDark,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(5)
        };

        btnSave.Click += (_, _) => SavePayment();

        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttons.Controls.Add(btnSave);
        buttons.Controls.Add(btnCancel);

        layout.Controls.Add(buttons, 0, 4);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void SavePayment()
    {
        Payment = new Payment
        {
            PaymentId = existingPayment?.PaymentId ?? 0,
            BillId = bill.BillId,
            Amount = numAmount.Value,
            PaymentMethod = cmbMethod.SelectedItem?.ToString() ?? "",
            PaymentDate = dtpPaymentDate.Value.Date
        };

        DialogResult = DialogResult.OK;
        Close();
    }

    private static void AddField(
        TableLayoutPanel layout,
        int row,
        string labelText,
        Control input)
    {
        Label label = new()
        {
            Text = labelText,
            ForeColor = UIHelper.TextMuted,
            Font = new Font("Segoe UI", 9),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        input.Dock = DockStyle.Fill;
        input.Margin = new Padding(3, 8, 3, 8);

        layout.Controls.Add(label, 0, row);
        layout.Controls.Add(input, 1, row);
    }
}