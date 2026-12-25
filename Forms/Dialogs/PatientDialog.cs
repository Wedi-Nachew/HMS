using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class PatientDialog : ScaledForm
{
    private readonly TextBox txtFullName = new();
    private readonly RadioButton rbMale = new()
    {
        Text = "Male",
        AutoSize = true
    };

    private readonly RadioButton rbFemale = new()
    {
        Text = "Female",
        AutoSize = true
    };

    private readonly DateTimePicker dtpDateOfBirth = new();
    private readonly TextBox txtPhone = new();
    private readonly TextBox txtAddress = new();
    private readonly ComboBox cmbBloodGroup = new();

    public Patient Patient { get; private set; }

    public PatientDialog(Patient? existingPatient = null)
    {
        Patient = existingPatient is null
            ? new Patient { DateOfBirth = new DateTime(2000, 1, 1) }
            : new Patient
            {
                PatientId = existingPatient.PatientId,
                FullName = existingPatient.FullName,
                Gender = existingPatient.Gender,
                DateOfBirth = existingPatient.DateOfBirth,
                Phone = existingPatient.Phone,
                Address = existingPatient.Address,
                BloodGroup = existingPatient.BloodGroup
            };

        InitializeDialog();

        if (existingPatient is not null)
        {
            txtFullName.Text = existingPatient.FullName;

            rbMale.Checked = existingPatient.Gender == "Male";
            rbFemale.Checked = existingPatient.Gender == "Female";

            dtpDateOfBirth.Value = existingPatient.DateOfBirth;
            txtPhone.Text = existingPatient.Phone;
            txtAddress.Text = existingPatient.Address;
            cmbBloodGroup.SelectedItem = existingPatient.BloodGroup;
        }
    }

    private void InitializeDialog()
    {
        Text = Patient.PatientId == 0
            ? "Register Patient"
            : "Edit Patient";

        Size = new Size(650, 650);
        MinimumSize = new Size(650, 650);
        MaximumSize = new Size(650, 650);

        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        BackColor = UIHelper.Background;
        Font = new Font("Segoe UI", 10);

        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(20)
        };

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 65)
        );

        layout.RowStyles.Add(
            new RowStyle(SizeType.Percent, 100)
        );

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 65)
        );

        Label heading = new()
        {
            Text = Text,
            Font = new Font("Segoe UI", 18, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        layout.Controls.Add(heading, 0, 0);

        TableLayoutPanel fields = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 6
        };

        fields.ColumnStyles.Add(
            new ColumnStyle(SizeType.Absolute, 155)
        );

        fields.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100)
        );

        for (int i = 0; i < 6; i++)
        {
            fields.RowStyles.Add(
                new RowStyle(SizeType.Percent, 100f / 6)
            );
        }

        ConfigureTextBox(txtFullName, "Patient's full name");
        ConfigureTextBox(txtPhone, "Phone number");

        txtAddress.Dock = DockStyle.Fill;
        txtAddress.Font = new Font("Segoe UI", 10);
        txtAddress.Multiline = true;
        txtAddress.ScrollBars = ScrollBars.Vertical;
        txtAddress.BorderStyle = BorderStyle.FixedSingle;
        txtAddress.PlaceholderText = "Patient's residential address";
        txtAddress.Margin = new Padding(5, 10, 5, 10);

        dtpDateOfBirth.Dock = DockStyle.Fill;
        dtpDateOfBirth.Format = DateTimePickerFormat.Custom;
        dtpDateOfBirth.CustomFormat = "dd MMMM yyyy";
        dtpDateOfBirth.MaxDate = DateTime.Today;
        dtpDateOfBirth.MinDate = new DateTime(1900, 1, 1);
        dtpDateOfBirth.Margin = new Padding(5, 10, 5, 10);

        FlowLayoutPanel genderPanel = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(5, 10, 0, 0)
        };

        genderPanel.Controls.Add(rbMale);
        genderPanel.Controls.Add(rbFemale);

        cmbBloodGroup.Dock = DockStyle.Fill;
        cmbBloodGroup.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbBloodGroup.Font = new Font("Segoe UI", 10);
        cmbBloodGroup.Margin = new Padding(5, 10, 5, 10);

        cmbBloodGroup.Items.AddRange(new object[]
        {
            "A+", "A-", "B+", "B-",
            "AB+", "AB-", "O+", "O-",
            "Unknown"
        });

        AddField(fields, "Full Name", txtFullName, 0);
        AddField(fields, "Gender", genderPanel, 1);
        AddField(fields, "Date of Birth", dtpDateOfBirth, 2);
        AddField(fields, "Phone", txtPhone, 3);
        AddField(fields, "Address", txtAddress, 4);
        AddField(fields, "Blood Group", cmbBloodGroup, 5);

        layout.Controls.Add(fields, 0, 1);

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnSave = new()
        {
            Text = "Save",
            Width = 110,
            Height = 38,
            BackColor = UIHelper.Primary,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10, FontStyle.Bold)
        };

        btnSave.FlatAppearance.BorderSize = 0;
        btnSave.Click += SavePatient;

        Button btnCancel = new()
        {
            Text = "Cancel",
            Width = 110,
            Height = 38,
            BackColor = Color.White,
            ForeColor = UIHelper.TextDark,
            FlatStyle = FlatStyle.Flat,
            DialogResult = DialogResult.Cancel
        };

        buttons.Controls.Add(btnSave);
        buttons.Controls.Add(btnCancel);

        layout.Controls.Add(buttons, 0, 2);

        Controls.Add(layout);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private static void ConfigureTextBox(
        TextBox textBox,
        string placeholder)
    {
        textBox.Dock = DockStyle.Fill;
        textBox.Font = new Font("Segoe UI", 10);
        textBox.BorderStyle = BorderStyle.FixedSingle;
        textBox.PlaceholderText = placeholder;
        textBox.Margin = new Padding(5, 10, 5, 10);
    }

    private static void AddField(
        TableLayoutPanel layout,
        string labelText,
        Control input,
        int row)
    {
        Label label = new()
        {
            Text = labelText,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = UIHelper.TextDark,
            Font = new Font("Segoe UI", 10, FontStyle.Bold)
        };

        layout.Controls.Add(label, 0, row);
        layout.Controls.Add(input, 1, row);
    }

    private void SavePatient(object? sender, EventArgs e)
    {
        string fullName = txtFullName.Text.Trim();
        string phone = txtPhone.Text.Trim();
        string address = txtAddress.Text.Trim();

        if (string.IsNullOrWhiteSpace(fullName))
        {
            ShowValidationError("Please enter the patient's full name.");
            txtFullName.Focus();
            return;
        }

        if (!rbMale.Checked && !rbFemale.Checked)
        {
            ShowValidationError("Please select the patient's gender.");
            return;
        }

        if (string.IsNullOrWhiteSpace(phone))
        {
            ShowValidationError("Please enter a phone number.");
            txtPhone.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(address))
        {
            ShowValidationError("Please enter the patient's address.");
            txtAddress.Focus();
            return;
        }

        if (cmbBloodGroup.SelectedItem is not string bloodGroup)
        {
            ShowValidationError("Please select a blood group.");
            return;
        }

        Patient.FullName = fullName;
        Patient.Gender = rbMale.Checked ? "Male" : "Female";
        Patient.DateOfBirth = dtpDateOfBirth.Value.Date;
        Patient.Phone = phone;
        Patient.Address = address;
        Patient.BloodGroup = bloodGroup;

        DialogResult = DialogResult.OK;
        Close();
    }

    private static void ShowValidationError(string message)
    {
        MessageBox.Show(
            message,
            "Validation",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}
