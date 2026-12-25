using HMS.Services;

namespace HMS.Forms.Dialogs;

public class ClinicalNoteDialog : ScaledForm
{
    private readonly TextBox txtNotes = new();

    public string Notes => txtNotes.Text.Trim();

    public ClinicalNoteDialog(string patientName)
    {
        Text = "Add Consultation Note";
        Size = new Size(620, 450);
        MinimumSize = new Size(620, 450);
        MaximumSize = new Size(620, 450);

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
        Label lblPatient = new()
        {
            Text = $"Patient: {patientName}",
            Dock = DockStyle.Top,
            Height = 45,
            Padding = new Padding(15, 12, 0, 0),
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        Label lblInstructions = new()
        {
            Text = "Consultation Notes",
            Dock = DockStyle.Top,
            Height = 35,
            Padding = new Padding(15, 5, 0, 0),
            ForeColor = UIHelper.TextMuted
        };

        txtNotes.Dock = DockStyle.Fill;
        txtNotes.Multiline = true;
        txtNotes.ScrollBars = ScrollBars.Vertical;
        txtNotes.MaxLength = 10000;
        txtNotes.Font = new Font("Segoe UI", 10);
        txtNotes.BorderStyle = BorderStyle.FixedSingle;
        txtNotes.Margin = new Padding(15);

        Panel editorPanel = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(15, 5, 15, 5)
        };

        editorPanel.Controls.Add(txtNotes);

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Bottom,
            Height = 65,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(10),
            WrapContents = false
        };

        Button btnSave = CreateButton(
            "Save Note", UIHelper.Primary, Color.White
        );

        Button btnCancel = CreateButton(
            "Cancel",
            Color.FromArgb(243, 244, 246),
            UIHelper.TextDark
        );

        btnSave.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtNotes.Text))
            {
                MessageBox.Show(
                    "Please enter consultation notes.",
                    "Validation",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );

                txtNotes.Focus();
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

        Controls.Add(editorPanel);
        Controls.Add(buttons);
        Controls.Add(lblInstructions);
        Controls.Add(lblPatient);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private static Button CreateButton(
        string text,
        Color background,
        Color foreground)
    {
        return new Button
        {
            Text = text,
            Size = new Size(115, 38),
            BackColor = background,
            ForeColor = foreground,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(5)
        };
    }
}