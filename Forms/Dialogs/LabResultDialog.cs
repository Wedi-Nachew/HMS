using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class LabResultDialog : ScaledForm
{
    public LabResultDialog(LabResult result)
    {
        Text = $"Laboratory Result - Order #{result.LabOrderId}";

        Size = new Size(650, 500);
        MinimumSize = new Size(650, 500);
        MaximumSize = new Size(650, 500);

        StartPosition = FormStartPosition.CenterParent;
        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 10);

        BuildInterface(result);
    }

    private void BuildInterface(LabResult result)
    {
        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            ColumnCount = 1,
            RowCount = 3
        };

        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 135));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));

        Panel details = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            BackColor = Color.FromArgb(243, 246, 250)
        };

        string[] information =
        {
            $"Patient: {result.PatientName}",
            $"Test: {result.TestName}",
            $"Requesting Doctor: {result.DoctorName}",
            $"Entered By: {result.TechnicianName}",
            $"Result Date: {result.ResultDate:dd MMM yyyy hh:mm tt}"
        };

        int top = 8;

        foreach (string item in information)
        {
            Label label = new()
            {
                Text = item,
                Location = new Point(12, top),
                AutoSize = true,
                Font = new Font("Segoe UI", 9),
                ForeColor = UIHelper.TextDark
            };

            details.Controls.Add(label);
            top += 23;
        }

        Panel resultPanel = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 12, 0, 5)
        };

        Label lblResult = new()
        {
            Text = "Recorded Laboratory Result",
            Dock = DockStyle.Top,
            Height = 32,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        TextBox txtResult = new()
        {
            Text = result.ResultText,
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Segoe UI", 10),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.White
        };

        resultPanel.Controls.Add(txtResult);
        resultPanel.Controls.Add(lblResult);

        Button btnClose = new()
        {
            Text = "Close",
            Size = new Size(95, 35),
            BackColor = Color.FromArgb(243, 244, 246),
            ForeColor = UIHelper.TextDark,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Anchor = AnchorStyles.Right | AnchorStyles.Top
        };

        btnClose.Click += (_, _) =>
        {
            Close();
        };

        Panel footer = new()
        {
            Dock = DockStyle.Fill
        };

        footer.Controls.Add(btnClose);

        footer.Resize += (_, _) =>
        {
            btnClose.Location = new Point(
                footer.ClientSize.Width - btnClose.Width,
                5
            );
        };

        layout.Controls.Add(details, 0, 0);
        layout.Controls.Add(resultPanel, 0, 1);
        layout.Controls.Add(footer, 0, 2);

        Controls.Add(layout);
    }
}