using HMS.Services;

namespace HMS.Forms.Dialogs;

/// <summary>
/// Asks for the reason that a payment is being voided. Payment rows are
/// never removed, so this reason becomes part of the permanent audit trail.
/// </summary>
public class VoidPaymentDialog : ScaledForm
{
    private readonly TextBox txtReason = new();

    public string Reason { get; private set; } = string.Empty;

    public VoidPaymentDialog(int paymentId, decimal amount)
    {
        Text = $"Void Payment #{paymentId}";
        Size = new Size(520, 300);
        MinimumSize = Size;
        MaximumSize = Size;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 10);

        BuildInterface(paymentId, amount);
    }

    private void BuildInterface(int paymentId, decimal amount)
    {
        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(26),
            ColumnCount = 1,
            RowCount = 5
        };

        Label title = new()
        {
            Text = $"Void payment of {amount:N2}?",
            Font = new Font("Segoe UI", 14, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6)
        };

        Label explanation = new()
        {
            Text =
                $"Payment #{paymentId} will stay in the payment history " +
                "marked as voided and will no longer count towards the " +
                "bill balance. This cannot be undone.",
            Font = new Font("Segoe UI", 9),
            ForeColor = UIHelper.TextMuted,
            AutoSize = true,
            MaximumSize = new Size(450, 0),
            Margin = new Padding(0, 0, 0, 12)
        };

        txtReason.Multiline = true;
        txtReason.Height = 70;
        txtReason.Dock = DockStyle.Fill;
        txtReason.BorderStyle = BorderStyle.FixedSingle;
        txtReason.PlaceholderText = "Reason for voiding this payment";

        Label reasonLabel = new()
        {
            Text = "Reason",
            ForeColor = UIHelper.TextMuted,
            Font = new Font("Segoe UI", 9),
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        };

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0, 12, 0, 0)
        };

        Button btnVoid = CreateButton(
            "Void Payment",
            Color.FromArgb(220, 38, 38)
        );

        Button btnCancel = CreateButton(
            "Cancel",
            Color.FromArgb(243, 244, 246),
            UIHelper.TextDark
        );

        btnVoid.Click += (_, _) => ConfirmVoid();
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttons.Controls.Add(btnVoid);
        buttons.Controls.Add(btnCancel);

        layout.Controls.Add(title, 0, 0);
        layout.Controls.Add(explanation, 0, 1);
        layout.Controls.Add(reasonLabel, 0, 2);
        layout.Controls.Add(txtReason, 0, 3);
        layout.Controls.Add(buttons, 0, 4);

        Controls.Add(layout);

        AcceptButton = btnVoid;
        CancelButton = btnCancel;
    }

    private void ConfirmVoid()
    {
        if (string.IsNullOrWhiteSpace(txtReason.Text))
        {
            MessageBox.Show(
                "Enter the reason for voiding this payment.",
                "Void Payment",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );

            txtReason.Focus();
            return;
        }

        Reason = txtReason.Text.Trim();
        DialogResult = DialogResult.OK;
        Close();
    }

    private static Button CreateButton(
        string text,
        Color background,
        Color? foreground = null)
    {
        return new Button
        {
            Text = text,
            Size = new Size(135, 38),
            BackColor = background,
            ForeColor = foreground ?? Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(5),
            FlatAppearance = { BorderSize = 0 }
        };
    }
}
