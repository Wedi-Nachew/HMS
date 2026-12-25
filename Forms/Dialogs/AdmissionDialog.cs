using HMS.Data;
using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class AdmissionDialog : ScaledForm
{
    private readonly ComboBox cmbPatient = new();
    private readonly TextBox txtWard = new();
    private readonly TextBox txtRoomNumber = new();
    private readonly DateTimePicker dtpAdmissionDate = new();
    private readonly DateTimePicker dtpDischargeDate = new();
    private readonly ComboBox cmbStatus = new();

    private readonly Label lblDischargeDate = new();

    public Admission Admission { get; private set; } = new();

    public AdmissionDialog(Admission? existingAdmission = null)
    {
        Text = existingAdmission == null
            ? "New Admission"
            : "Edit Admission";

        Size = new Size(560, 510);
        MinimumSize = new Size(560, 510);
        MaximumSize = new Size(560, 510);

        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 10);

        BuildInterface();

        LoadPatients(existingAdmission);

        if (existingAdmission != null)
        {
            LoadExistingAdmission(existingAdmission);
        }

        cmbStatus.SelectedIndexChanged += (_, _) =>
        {
            UpdateDischargeControls();
        };

        UpdateDischargeControls();
    }

    private void BuildInterface()
    {
        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(25),
            ColumnCount = 2,
            RowCount = 7
        };

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 32)
        );

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 68)
        );

        for (int i = 0; i < 6; i++)
        {
            layout.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 55)
            );
        }

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 65)
        );

        ConfigureComboBox(cmbPatient);
        ConfigureTextBox(txtWard);
        ConfigureTextBox(txtRoomNumber);

        ConfigureDatePicker(dtpAdmissionDate);
        ConfigureDatePicker(dtpDischargeDate);

        cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbStatus.Dock = DockStyle.Fill;
        cmbStatus.Items.AddRange(
            new object[] { AdmissionStatuses.Admitted, AdmissionStatuses.Discharged }
        );

        cmbStatus.SelectedItem = AdmissionStatuses.Admitted;

        AddField(layout, 0, "Patient", cmbPatient);
        AddField(layout, 1, "Ward", txtWard);
        AddField(layout, 2, "Room Number", txtRoomNumber);
        AddField(layout, 3, "Admission Date", dtpAdmissionDate);
        AddField(layout, 4, "Status", cmbStatus);
        AddField(layout, 5, "Discharge Date", dtpDischargeDate);

        lblDischargeDate.Text = "Discharge Date";
        lblDischargeDate.ForeColor = UIHelper.TextMuted;
        lblDischargeDate.Font = new Font("Segoe UI", 9);
        lblDischargeDate.Dock = DockStyle.Fill;
        lblDischargeDate.TextAlign = ContentAlignment.MiddleLeft;

        // Replace the automatically created label in the discharge row.
        Control? previousLabel = layout.GetControlFromPosition(0, 5);

        if (previousLabel != null)
        {
            layout.Controls.Remove(previousLabel);
        }

        layout.Controls.Add(lblDischargeDate, 0, 5);

        FlowLayoutPanel buttonPanel = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnSave = CreateButton(
            "Save Admission",
            UIHelper.Primary,
            UIHelper.White
        );

        Button btnCancel = CreateButton(
            "Cancel",
            Color.FromArgb(243, 244, 246),
            UIHelper.TextDark
        );

        btnSave.Click += (_, _) => SaveAdmission();

        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttonPanel.Controls.Add(btnSave);
        buttonPanel.Controls.Add(btnCancel);

        layout.Controls.Add(buttonPanel, 0, 6);
        layout.SetColumnSpan(buttonPanel, 2);

        Controls.Add(layout);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void LoadPatients(Admission? existingAdmission)
    {
        List<Patient> patients = new PatientRepository().GetAll();

        cmbPatient.DataSource = patients;
        cmbPatient.DisplayMember = nameof(Patient.FullName);
        cmbPatient.ValueMember = nameof(Patient.PatientId);

        if (existingAdmission != null)
        {
            cmbPatient.SelectedValue = existingAdmission.PatientId;
        }
    }

    private void LoadExistingAdmission(Admission admission)
    {
        cmbPatient.SelectedValue = admission.PatientId;

        txtWard.Text = admission.Ward;
        txtRoomNumber.Text = admission.RoomNumber;

        dtpAdmissionDate.Value = admission.AdmissionDate.Date;

        cmbStatus.SelectedItem = admission.Status;

        if (admission.DischargeDate.HasValue)
        {
            dtpDischargeDate.Value =
                admission.DischargeDate.Value.Date;
        }
        else
        {
            dtpDischargeDate.Value = admission.AdmissionDate.Date;
        }
    }

    private void UpdateDischargeControls()
    {
        bool isDischarged =
            cmbStatus.SelectedItem?.ToString() == AdmissionStatuses.Discharged;

        dtpDischargeDate.Enabled = isDischarged;
        lblDischargeDate.Enabled = isDischarged;
    }

    private void SaveAdmission()
    {
        if (cmbPatient.SelectedValue == null)
        {
            MessageBox.Show(
                "Please select a patient.",
                "Validation",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );

            return;
        }

        if (string.IsNullOrWhiteSpace(txtWard.Text))
        {
            ShowValidationMessage("Please enter the ward.");
            txtWard.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(txtRoomNumber.Text))
        {
            ShowValidationMessage("Please enter the room number.");
            txtRoomNumber.Focus();
            return;
        }

        string status = cmbStatus.SelectedItem?.ToString() ?? "";

        if (status == AdmissionStatuses.Discharged &&
            dtpDischargeDate.Value.Date < dtpAdmissionDate.Value.Date)
        {
            ShowValidationMessage(
                "The discharge date cannot be earlier than the admission date."
            );

            return;
        }

        DateTime? dischargeDate = status == AdmissionStatuses.Discharged
            ? dtpDischargeDate.Value.Date
            : null;

        Admission = new Admission
        {
            PatientId = Convert.ToInt32(cmbPatient.SelectedValue),
            Ward = txtWard.Text.Trim(),
            RoomNumber = txtRoomNumber.Text.Trim(),
            AdmissionDate = dtpAdmissionDate.Value.Date,
            DischargeDate = dischargeDate,
            Status = status
        };

        DialogResult = DialogResult.OK;
        Close();
    }

    private static void ShowValidationMessage(string message)
    {
        MessageBox.Show(
            message,
            "Validation",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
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

    private static void ConfigureTextBox(TextBox textBox)
    {
        textBox.Font = new Font("Segoe UI", 10);
        textBox.BorderStyle = BorderStyle.FixedSingle;
    }

    private static void ConfigureComboBox(ComboBox comboBox)
    {
        comboBox.Font = new Font("Segoe UI", 10);
        comboBox.DropDownStyle = ComboBoxStyle.DropDownList;
    }

    private static void ConfigureDatePicker(DateTimePicker picker)
    {
        picker.Format = DateTimePickerFormat.Custom;
        picker.CustomFormat = "dd MMM yyyy";
        picker.MinDate = new DateTime(1900, 1, 1);
        picker.MaxDate = DateTime.Today;
        picker.Value = DateTime.Today;
    }

    private static Button CreateButton(
        string text,
        Color background,
        Color foreground)
    {
        return new Button
        {
            Text = text,
            Size = new Size(125, 38),
            BackColor = background,
            ForeColor = foreground,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(5)
        };
    }
}