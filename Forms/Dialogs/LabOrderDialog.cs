using HMS.Data;
using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class LabOrderDialog : ScaledForm
{
    private sealed record LabTestOption(LabTest Test)
    {
        public override string ToString()
        {
            return Test.Price > 0
                ? $"{Test.Name}  ({Test.Price:N2})"
                : Test.Name;
        }
    }

    private readonly ComboBox cmbTestName = new();
    private readonly TextBox txtInstructions = new();
    private readonly Label lblPrice = new();

    public string TestName
    {
        get
        {
            if (cmbTestName.SelectedItem is LabTestOption option)
            {
                return option.Test.Name;
            }

            return cmbTestName.Text.Trim();
        }
    }

    public string Instructions => txtInstructions.Text.Trim();

    public LabOrderDialog(string patientName)
    {
        Text = "Order Laboratory Test";

        Size = new Size(580, 440);
        MinimumSize = new Size(580, 440);
        MaximumSize = new Size(580, 440);

        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 10);

        BuildInterface(patientName);
    }

    private void BuildInterface(string patientName)
    {
        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            ColumnCount = 2,
            RowCount = 4
        };

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 30)
        );

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 70)
        );

        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 65));

        Label lblPatient = new()
        {
            Text = patientName,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            TextAlign = ContentAlignment.MiddleLeft
        };

        cmbTestName.Dock = DockStyle.Fill;
        cmbTestName.Font = new Font("Segoe UI", 10);
        cmbTestName.DropDownStyle = ComboBoxStyle.DropDown;
        cmbTestName.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        cmbTestName.AutoCompleteSource = AutoCompleteSource.ListItems;
        cmbTestName.AccessibleName = "Test Name";

        LoadCatalogue();

        cmbTestName.SelectedIndexChanged += (_, _) =>
        {
            if (cmbTestName.SelectedItem is LabTestOption option)
            {
                lblPrice.Text = option.Test.Price > 0
                    ? $"Catalogue price: {option.Test.Price:N2}. " +
                      "A bill will be created automatically."
                    : "This test has no catalogue price; no bill will be created.";
            }
            else
            {
                lblPrice.Text = string.Empty;
            }
        };

        lblPrice.Dock = DockStyle.Fill;
        lblPrice.Font = new Font("Segoe UI", 8.5f);
        lblPrice.ForeColor = UIHelper.TextMuted;
        lblPrice.AutoSize = false;
        lblPrice.TextAlign = ContentAlignment.MiddleLeft;

        txtInstructions.Dock = DockStyle.Fill;
        txtInstructions.Multiline = true;
        txtInstructions.ScrollBars = ScrollBars.Vertical;
        txtInstructions.MaxLength = 2000;
        txtInstructions.Font = new Font("Segoe UI", 10);
        txtInstructions.BorderStyle = BorderStyle.FixedSingle;
        txtInstructions.PlaceholderText =
            "Optional clinical instructions or notes";

        TableLayoutPanel testPanel = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(3, 4, 3, 4)
        };

        testPanel.RowStyles.Add(
            new RowStyle(SizeType.Percent, 100)
        );

        testPanel.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 22)
        );

        cmbTestName.Margin = Padding.Empty;
        lblPrice.Margin = Padding.Empty;

        testPanel.Controls.Add(cmbTestName, 0, 0);
        testPanel.Controls.Add(lblPrice, 0, 1);

        AddField(layout, 0, "Patient", lblPatient);
        AddField(layout, 1, "Test Name", testPanel);
        AddField(layout, 2, "Instructions", txtInstructions);

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnSave = CreateButton(
            "Submit Test Order", UIHelper.Primary, Color.White
        );

        Button btnCancel = CreateButton(
            "Cancel",
            Color.FromArgb(243, 244, 246),
            UIHelper.TextDark
        );

        btnSave.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(TestName))
            {
                MessageBox.Show(
                    "Please select or enter the test name.",
                    "Validation",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );

                cmbTestName.Focus();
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

        layout.Controls.Add(buttons, 0, 3);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void LoadCatalogue()
    {
        try
        {
            foreach (LabTest test in new LabTestRepository().GetActive())
            {
                cmbTestName.Items.Add(new LabTestOption(test));
            }
        }
        catch (Exception ex) when (
            ex is UnauthorizedAccessException or
                InvalidOperationException or
                Microsoft.Data.Sqlite.SqliteException)
        {
            // A missing catalogue should not block a clinician from
            // ordering a test by name.
        }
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
            Dock = DockStyle.Fill,
            ForeColor = UIHelper.TextMuted,
            Font = new Font("Segoe UI", 9),
            TextAlign = ContentAlignment.MiddleLeft
        };

        input.Margin = new Padding(3, 7, 3, 7);

        layout.Controls.Add(label, 0, row);
        layout.Controls.Add(input, 1, row);
    }

    private static Button CreateButton(
        string text,
        Color background,
        Color foreground)
    {
        return new Button
        {
            Text = text,
            Size = new Size(145, 38),
            BackColor = background,
            ForeColor = foreground,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(5)
        };
    }
}