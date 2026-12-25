using HMS.Services;

namespace HMS.Forms.Dialogs;

public class VoidBillDialog : ScaledForm
{
    private readonly TextBox txtReason = new();

    public string Reason => txtReason.Text.Trim();

    public VoidBillDialog(int billId, string patientName, decimal totalAmount)
    {
        Text = $"Void Bill #{billId}";
        Size = new Size(490, 310);
        MinimumSize = new Size(490, 310);
        MaximumSize = new Size(490, 310);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 10);

        BuildInterface(billId, patientName, totalAmount);
    }

    private void BuildInterface(int billId, string patientName, decimal totalAmount)
    {
        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            ColumnCount = 1,
            RowCount = 4
        };

        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));

        Label lblWarning = new()
        {
            Text = $"Void bill #{billId} for {patientName} ({totalAmount:N2})?\n" +
                   "The bill remains in history as Voided so the audit trail stays intact.",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(153, 27, 27),
            TextAlign = ContentAlignment.MiddleLeft
        };

        Label lblReason = new()
        {
            Text = "Reason for voiding (required)",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = UIHelper.TextMuted,
            TextAlign = ContentAlignment.BottomLeft
        };

        txtReason.Dock = DockStyle.Fill;
        txtReason.Multiline = true;
        txtReason.MaxLength = 500;
        txtReason.Font = new Font("Segoe UI", 10);
        txtReason.BorderStyle = BorderStyle.FixedSingle;
        txtReason.PlaceholderText = "Enter reason (e.g., duplicate charge, entered for wrong patient)";
        txtReason.AccessibleName = "Void reason";
        txtReason.TabIndex = 0;

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnVoid = UIComponents.CreateActionButton(
            "Void Bill", Color.FromArgb(220, 38, 38), 115, "Confirm Void Bill", 1
        );
        Button btnCancel = UIComponents.CreateActionButton(
            "Cancel", Color.FromArgb(107, 114, 128), 95, "Cancel", 2
        );

        btnVoid.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(Reason))
            {
                MessageBox.Show(
                    "A reason is required to void a bill.",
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

        buttons.Controls.Add(btnVoid);
        buttons.Controls.Add(btnCancel);

        layout.Controls.Add(lblWarning, 0, 0);
        layout.Controls.Add(lblReason, 0, 1);
        layout.Controls.Add(txtReason, 0, 2);
        layout.Controls.Add(buttons, 0, 3);

        Controls.Add(layout);

        AcceptButton = btnVoid;
        CancelButton = btnCancel;
    }
}
