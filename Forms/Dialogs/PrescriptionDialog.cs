using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class PrescriptionDialog : ScaledForm
{
    private readonly Appointment appointment;

    private readonly DataGridView grid = new();
    private readonly TextBox txtNotes = new();

    private readonly List<PrescriptionItem> items = new();

    public List<PrescriptionItem> Items => items;

    public string Notes => txtNotes.Text.Trim();

    public PrescriptionDialog(Appointment appointment)
    {
        this.appointment = appointment;

        Text = "Create Prescription";

        Size = new Size(850, 570);
        MinimumSize = new Size(850, 570);
        MaximumSize = new Size(850, 570);

        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 9);

        BuildInterface();
    }

    private void BuildInterface()
    {
        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            ColumnCount = 1,
            RowCount = 5
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));

        Label lblPatient = new()
        {
            Text = $"Patient: {appointment.PatientName}    " +
                   $"Appointment: #{appointment.AppointmentId}",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            TextAlign = ContentAlignment.MiddleLeft
        };

        FlowLayoutPanel medicationToolbar = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        Label lblMedication = new()
        {
            Text = "Prescribed Medications",
            AutoSize = true,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            Margin = new Padding(0, 9, 15, 0)
        };

        Button btnAddMedication = CreateButton(
            "+ Add Medication",
            UIHelper.Primary,
            135
        );

        Button btnRemove = CreateButton(
            "Remove Selected",
            Color.FromArgb(75, 85, 99),
            130
        );

        btnAddMedication.Click += (_, _) => AddMedication();
        btnRemove.Click += (_, _) => RemoveMedication();

        medicationToolbar.Controls.Add(lblMedication);
        medicationToolbar.Controls.Add(btnAddMedication);
        medicationToolbar.Controls.Add(btnRemove);

        ConfigureGrid();

        Label lblNotes = new()
        {
            Text = "Prescription Notes",
            Dock = DockStyle.Top,
            Height = 28,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        txtNotes.Dock = DockStyle.Fill;
        txtNotes.Multiline = true;
        txtNotes.MaxLength = 2000;
        txtNotes.ScrollBars = ScrollBars.Vertical;
        txtNotes.BorderStyle = BorderStyle.FixedSingle;
        txtNotes.Font = new Font("Segoe UI", 9);
        txtNotes.PlaceholderText = "Optional additional prescription instructions...";

        Panel notesPanel = new()
        {
            Dock = DockStyle.Fill
        };

        notesPanel.Controls.Add(txtNotes);
        notesPanel.Controls.Add(lblNotes);

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnSave = CreateButton(
            "Submit Prescription",
            UIHelper.Primary,
            150
        );

        Button btnCancel = CreateButton(
            "Cancel",
            Color.FromArgb(243, 244, 246),
            100,
            UIHelper.TextDark
        );

        btnSave.Click += (_, _) => SavePrescription();

        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttons.Controls.Add(btnSave);
        buttons.Controls.Add(btnCancel);

        root.Controls.Add(lblPatient, 0, 0);
        root.Controls.Add(medicationToolbar, 0, 1);
        root.Controls.Add(grid, 0, 2);
        root.Controls.Add(notesPanel, 0, 3);
        root.Controls.Add(buttons, 0, 4);

        Controls.Add(root);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void ConfigureGrid()
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;

        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

        grid.AutoGenerateColumns = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

        grid.RowHeadersVisible = false;
        grid.BackgroundColor = UIHelper.White;
        grid.BorderStyle = BorderStyle.None;

        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersHeight = 40;
        grid.RowTemplate.Height = 36;

        grid.ColumnHeadersDefaultCellStyle.BackColor =
            Color.FromArgb(243, 246, 250);

        grid.ColumnHeadersDefaultCellStyle.ForeColor =
            UIHelper.TextDark;

        grid.ColumnHeadersDefaultCellStyle.Font =
            new Font("Segoe UI", 8.5f, FontStyle.Bold);

        AddColumn(nameof(PrescriptionItem.MedicationName), "Medication", 22);
        AddColumn(nameof(PrescriptionItem.Dosage), "Dosage", 15);
        AddColumn(nameof(PrescriptionItem.Frequency), "Frequency", 18);
        AddColumn(nameof(PrescriptionItem.Duration), "Duration", 15);
        AddColumn(nameof(PrescriptionItem.Quantity), "Quantity", 10);
        AddColumn(nameof(PrescriptionItem.Instructions), "Instructions", 20);
    }

    private void AddColumn(
        string property,
        string heading,
        float weight)
    {
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = property,
            HeaderText = heading,
            FillWeight = weight
        });
    }

    private void AddMedication()
    {
        using MedicationDialog dialog = new();

        if (ShowDialog(dialog) != DialogResult.OK)
        {
            return;
        }

        items.Add(dialog.Item);
        RefreshGrid();
    }

    private void RemoveMedication()
    {
        if (grid.CurrentRow == null)
        {
            MessageBox.Show(
                "Please select a medication to remove.",
                "Prescription",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );

            return;
        }

        int index = grid.CurrentRow.Index;

        if (index >= 0 && index < items.Count)
        {
            items.RemoveAt(index);
            RefreshGrid();
        }
    }

    private void RefreshGrid()
    {
        grid.DataSource = null;
        grid.DataSource = items.ToList();
        grid.ClearSelection();
    }

    private void SavePrescription()
    {
        if (items.Count == 0)
        {
            MessageBox.Show(
                "Add at least one medication before submitting the prescription.",
                "Prescription",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );

            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private DialogResult ShowDialog(Form dialog)
    {
        Form? owner = FindForm();

        return owner == null
            ? dialog.ShowDialog()
            : dialog.ShowDialog(owner);
    }

    private static Button CreateButton(
        string text,
        Color background,
        int width,
        Color? foreground = null)
    {
        return new Button
        {
            Text = text,
            Size = new Size(width, 35),
            BackColor = background,
            ForeColor = foreground ?? Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(4)
        };
    }
}