using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class PrescriptionDetailsDialog : ScaledForm
{
    public PrescriptionDetailsDialog(
        Prescription prescription,
        List<PrescriptionItem> items)
    {
        Text = $"Prescription #{prescription.PrescriptionId}";

        Size = new Size(800, 500);
        StartPosition = FormStartPosition.CenterParent;

        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 9);

        BuildInterface(prescription, items);
    }

    private void BuildInterface(
        Prescription prescription,
        List<PrescriptionItem> items)
    {
        Panel header = new()
        {
            Dock = DockStyle.Top,
            Height = 105,
            Padding = new Padding(15),
            BackColor = Color.FromArgb(243, 246, 250)
        };

        Label lblPatient = new()
        {
            Text = $"Patient: {prescription.PatientName}",
            Location = new Point(15, 10),
            AutoSize = true,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        Label lblDoctor = new()
        {
            Text = $"Prescribing Doctor: {prescription.DoctorName}",
            Location = new Point(15, 37),
            AutoSize = true,
            ForeColor = UIHelper.TextDark
        };

        Label lblDate = new()
        {
            Text = $"Date: {prescription.PrescriptionDate:dd MMM yyyy hh:mm tt}    " +
                   $"Status: {prescription.Status}",
            Location = new Point(15, 62),
            AutoSize = true,
            ForeColor = UIHelper.TextMuted
        };

        header.Controls.Add(lblPatient);
        header.Controls.Add(lblDoctor);
        header.Controls.Add(lblDate);

        DataGridView grid = new()
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = UIHelper.White,
            BorderStyle = BorderStyle.None,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };

        AddColumn(grid, nameof(PrescriptionItem.MedicationName), "Medication", 25);
        AddColumn(grid, nameof(PrescriptionItem.Dosage), "Dosage", 15);
        AddColumn(grid, nameof(PrescriptionItem.Frequency), "Frequency", 18);
        AddColumn(grid, nameof(PrescriptionItem.Duration), "Duration", 15);
        AddColumn(grid, nameof(PrescriptionItem.Quantity), "Quantity", 10);
        AddColumn(grid, nameof(PrescriptionItem.Instructions), "Instructions", 17);

        grid.DataSource = items;

        Panel content = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(15, 8, 15, 10)
        };

        content.Controls.Add(grid);

        Panel footer = new()
        {
            Dock = DockStyle.Bottom,
            Height = 72,
            Padding = new Padding(15)
        };

        Label lblNotes = new()
        {
            Text = $"Doctor's notes: {prescription.Notes}",
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            ForeColor = UIHelper.TextMuted
        };

        footer.Controls.Add(lblNotes);

        Controls.Add(content);
        Controls.Add(footer);
        Controls.Add(header);
    }

    private static void AddColumn(
        DataGridView grid,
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
}