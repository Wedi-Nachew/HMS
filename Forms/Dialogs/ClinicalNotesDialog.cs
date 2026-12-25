using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class ClinicalNotesDialog : ScaledForm
{
    public ClinicalNotesDialog(
        string patientName,
        List<ClinicalNote> notes)
    {
        Text = $"Consultation History - {patientName}";

        Size = new Size(760, 480);
        StartPosition = FormStartPosition.CenterParent;

        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 9);

        BuildInterface(patientName, notes);
    }

    private void BuildInterface(
        string patientName,
        List<ClinicalNote> notes)
    {
        Label header = new()
        {
            Text = $"Consultation notes for {patientName}",
            Dock = DockStyle.Top,
            Height = 55,
            Padding = new Padding(15, 15, 0, 0),
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        DataGridView grid = new()
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false,
            BackgroundColor = UIHelper.White,
            BorderStyle = BorderStyle.None,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EnableHeadersVisualStyles = false,
            ColumnHeadersHeight = 40,
            RowTemplate = { Height = 65 }
        };

        grid.ColumnHeadersDefaultCellStyle.BackColor =
            Color.FromArgb(243, 246, 250);

        grid.ColumnHeadersDefaultCellStyle.ForeColor =
            UIHelper.TextDark;

        grid.ColumnHeadersDefaultCellStyle.Font =
            new Font("Segoe UI", 9, FontStyle.Bold);

        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ClinicalNote.CreatedAt),
            HeaderText = "Date",
            FillWeight = 25,
            DefaultCellStyle = { Format = "dd MMM yyyy hh:mm tt" }
        });

        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ClinicalNote.Notes),
            HeaderText = "Consultation Notes",
            FillWeight = 75,
            DefaultCellStyle =
            {
                WrapMode = DataGridViewTriState.True
            }
        });

        grid.DataSource = notes;

        Panel content = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(15, 0, 15, 15)
        };

        content.Controls.Add(grid);

        Controls.Add(content);
        Controls.Add(header);
    }
}