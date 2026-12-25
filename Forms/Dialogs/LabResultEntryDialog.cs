using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class LabResultEntryDialog : ScaledForm
{
    private readonly LabOrder order;

    private readonly TextBox txtResult = new();

    public string ResultText => txtResult.Text.Trim();

    public LabResultEntryDialog(LabOrder order)
    {
        this.order = order;

        Text = "Enter Laboratory Result";
        Size = new Size(650, 540);
        MinimumSize = new Size(650, 540);
        MaximumSize = new Size(650, 540);

        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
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
            Padding = new Padding(20),
            ColumnCount = 1,
            RowCount = 4
        };

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100)
        );

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 110)
        );

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 35)
        );

        layout.RowStyles.Add(
            new RowStyle(SizeType.Percent, 100)
        );

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 65)
        );

        Panel orderDetails = new()
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(243, 246, 250),
            Padding = new Padding(12)
        };

        Label lblPatient = CreateDetailLabel(
            $"Patient: {order.PatientName}", 5
        );

        Label lblDoctor = CreateDetailLabel(
            $"Requesting Doctor: {order.DoctorName}", 30
        );

        Label lblTest = CreateDetailLabel(
            $"Test: {order.TestName}", 55
        );

        orderDetails.Controls.Add(lblPatient);
        orderDetails.Controls.Add(lblDoctor);
        orderDetails.Controls.Add(lblTest);

        Label lblResult = new()
        {
            Text = "Laboratory Result",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            TextAlign = ContentAlignment.MiddleLeft
        };

        txtResult.Dock = DockStyle.Fill;
        txtResult.Multiline = true;
        txtResult.MaxLength = 10000;
        txtResult.ScrollBars = ScrollBars.Vertical;
        txtResult.Font = new Font("Segoe UI", 10);
        txtResult.BorderStyle = BorderStyle.FixedSingle;
        txtResult.PlaceholderText =
            "Enter the test result and any relevant observations...";

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 10, 0, 0),
            WrapContents = false
        };

        Button btnSave = CreateButton(
            "Submit Result",
            UIHelper.Primary,
            Color.White
        );

        Button btnCancel = CreateButton(
            "Cancel",
            Color.FromArgb(243, 244, 246),
            UIHelper.TextDark
        );

        btnSave.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtResult.Text))
            {
                MessageBox.Show(
                    "Please enter the laboratory result.",
                    "Validation",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );

                txtResult.Focus();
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

        buttons.Controls.Add(btnSave);
        buttons.Controls.Add(btnCancel);

        layout.Controls.Add(orderDetails, 0, 0);
        layout.Controls.Add(lblResult, 0, 1);
        layout.Controls.Add(txtResult, 0, 2);
        layout.Controls.Add(buttons, 0, 3);

        Controls.Add(layout);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private static Label CreateDetailLabel(
        string text,
        int top)
    {
        return new Label
        {
            Text = text,
            Location = new Point(12, top),
            AutoSize = true,
            Font = new Font("Segoe UI", 9),
            ForeColor = UIHelper.TextDark
        };
    }

    private static Button CreateButton(
        string text,
        Color background,
        Color foreground)
    {
        return new Button
        {
            Text = text,
            Size = new Size(130, 38),
            BackColor = background,
            ForeColor = foreground,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(5)
        };
    }
}