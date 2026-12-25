using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class MedicationDialog : ScaledForm
{
    private readonly TextBox txtMedication = new();
    private readonly TextBox txtDosage = new();
    private readonly TextBox txtFrequency = new();
    private readonly TextBox txtDuration = new();
    private readonly TextBox txtInstructions = new();

    private readonly NumericUpDown numQuantity = new();

    public PrescriptionItem Item { get; private set; } = new();

    public MedicationDialog()
    {
        Text = "Add Medication";
        Size = new Size(550, 495);
        MinimumSize = new Size(550, 495);
        MaximumSize = new Size(550, 495);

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
            ColumnCount = 2,
            RowCount = 7
        };

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 33)
        );

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 67)
        );

        for (int i = 0; i < 5; i++)
        {
            layout.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 52)
            );
        }

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 65)
        );

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 65)
        );

        ConfigureTextBox(txtMedication, "Medication name");
        ConfigureTextBox(txtDosage, "e.g. 500 mg");
        ConfigureTextBox(txtFrequency, "e.g. Twice daily");
        ConfigureTextBox(txtDuration, "e.g. 5 days");
        ConfigureTextBox(txtInstructions, "Additional instructions (optional)");

        numQuantity.Minimum = 1;
        numQuantity.Maximum = 100000;
        numQuantity.Value = 1;
        numQuantity.Dock = DockStyle.Fill;
        numQuantity.ThousandsSeparator = true;

        AddField(layout, 0, "Medication", txtMedication);
        AddField(layout, 1, "Dosage", txtDosage);
        AddField(layout, 2, "Frequency", txtFrequency);
        AddField(layout, 3, "Duration", txtDuration);
        AddField(layout, 4, "Quantity", numQuantity);
        AddField(layout, 5, "Instructions", txtInstructions);

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnSave = CreateButton("Add Medication", UIHelper.Primary);
        Button btnCancel = CreateButton(
            "Cancel",
            Color.FromArgb(243, 244, 246),
            UIHelper.TextDark
        );

        btnSave.Click += (_, _) => SaveMedication();

        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttons.Controls.Add(btnSave);
        buttons.Controls.Add(btnCancel);

        layout.Controls.Add(buttons, 0, 6);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void SaveMedication()
    {
        if (string.IsNullOrWhiteSpace(txtMedication.Text) ||
            string.IsNullOrWhiteSpace(txtDosage.Text) ||
            string.IsNullOrWhiteSpace(txtFrequency.Text) ||
            string.IsNullOrWhiteSpace(txtDuration.Text))
        {
            MessageBox.Show(
                "Medication, dosage, frequency, and duration are required.",
                "Validation",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );

            return;
        }

        Item = new PrescriptionItem
        {
            MedicationName = txtMedication.Text.Trim(),
            Dosage = txtDosage.Text.Trim(),
            Frequency = txtFrequency.Text.Trim(),
            Duration = txtDuration.Text.Trim(),
            Quantity = (int)numQuantity.Value,
            Instructions = txtInstructions.Text.Trim()
        };

        DialogResult = DialogResult.OK;
        Close();
    }

    private static void ConfigureTextBox(
        TextBox textBox,
        string placeholder)
    {
        textBox.Font = new Font("Segoe UI", 10);
        textBox.BorderStyle = BorderStyle.FixedSingle;
        textBox.PlaceholderText = placeholder;
        textBox.Dock = DockStyle.Fill;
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
        Color? foreground = null)
    {
        return new Button
        {
            Text = text,
            Size = new Size(125, 38),
            BackColor = background,
            ForeColor = foreground ?? Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(5)
        };
    }
}