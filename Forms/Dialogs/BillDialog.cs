using HMS.Data;
using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class BillDialog : ScaledForm
{
    private readonly ComboBox cmbPatient = new();
    private readonly TextBox txtDescription = new();
    private readonly NumericUpDown numAmount = new();
    private readonly DateTimePicker dtpBillDate = new();

    public Bill Bill { get; private set; } = new();

    public BillDialog(Bill? existingBill = null)
    {
        Text = existingBill == null ? "Create Bill" : "Edit Bill";

        Size = new Size(540, 390);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 10);

        BuildInterface();
        LoadPatients();

        if (existingBill != null)
        {
            LoadExistingBill(existingBill);
        }
    }

    private void BuildInterface()
    {
        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(25),
            ColumnCount = 2,
            RowCount = 5
        };

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 32)
        );

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 68)
        );

        for (int i = 0; i < 4; i++)
        {
            layout.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 55)
            );
        }

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 65)
        );

        cmbPatient.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbPatient.Font = new Font("Segoe UI", 10);

        txtDescription.Font = new Font("Segoe UI", 10);
        txtDescription.BorderStyle = BorderStyle.FixedSingle;

        numAmount.DecimalPlaces = 2;
        numAmount.Minimum = 0.01m;
        numAmount.Maximum = 100000000m;
        numAmount.ThousandsSeparator = true;
        numAmount.Dock = DockStyle.Fill;

        dtpBillDate.Format = DateTimePickerFormat.Custom;
        dtpBillDate.CustomFormat = "dd MMM yyyy";
        dtpBillDate.MaxDate = DateTime.Today;
        dtpBillDate.Dock = DockStyle.Fill;

        AddField(layout, 0, "Patient", cmbPatient);
        AddField(layout, 1, "Description", txtDescription);
        AddField(layout, 2, "Total Amount", numAmount);
        AddField(layout, 3, "Bill Date", dtpBillDate);

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnSave = CreateButton("Save Bill", UIHelper.Primary);
        Button btnCancel = CreateButton(
            "Cancel", Color.FromArgb(243, 244, 246), UIHelper.TextDark
        );

        btnSave.Click += (_, _) => SaveBill();

        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttons.Controls.Add(btnSave);
        buttons.Controls.Add(btnCancel);

        layout.Controls.Add(buttons, 0, 4);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void LoadPatients()
    {
        cmbPatient.DataSource = new PatientRepository().GetAll();
        cmbPatient.DisplayMember = nameof(Patient.FullName);
        cmbPatient.ValueMember = nameof(Patient.PatientId);
    }

    private void LoadExistingBill(Bill bill)
    {
        cmbPatient.SelectedValue = bill.PatientId;
        txtDescription.Text = bill.Description;
        numAmount.Value = bill.TotalAmount;
        dtpBillDate.Value = bill.BillDate.Date;
    }

    private void SaveBill()
    {
        if (cmbPatient.SelectedValue == null)
        {
            ShowValidation("Please select a patient.");
            return;
        }

        if (string.IsNullOrWhiteSpace(txtDescription.Text))
        {
            ShowValidation("Please enter a bill description.");
            txtDescription.Focus();
            return;
        }

        Bill = new Bill
        {
            PatientId = Convert.ToInt32(cmbPatient.SelectedValue),
            Description = txtDescription.Text.Trim(),
            TotalAmount = numAmount.Value,
            BillDate = dtpBillDate.Value.Date
        };

        DialogResult = DialogResult.OK;
        Close();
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
            ForeColor = UIHelper.TextMuted,
            Font = new Font("Segoe UI", 9),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        input.Dock = DockStyle.Fill;
        input.Margin = new Padding(3, 8, 3, 8);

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
            Size = new Size(115, 38),
            BackColor = background,
            ForeColor = foreground ?? Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(5)
        };
    }

    private static void ShowValidation(string message)
    {
        MessageBox.Show(
            message,
            "Validation",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}