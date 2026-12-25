using HMS.Services;
using HMS.Data;
using HMS.Models;
using System.Net.Mail;

namespace HMS.Forms.Dialogs;

public class DoctorDialog : ScaledForm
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
    private readonly TextBox txtSpecialization = new();
    private readonly TextBox txtPhone = new();
    private readonly TextBox txtEmail = new();
    private readonly ComboBox cmbDepartment = new();

    public Doctor Doctor { get; private set; }

    public DoctorDialog(Doctor? existingDoctor = null)
    {
        Doctor = existingDoctor is null
            ? new Doctor()
            : new Doctor
            {
                DoctorId = existingDoctor.DoctorId,
                FullName = existingDoctor.FullName,
                Gender = existingDoctor.Gender,
                Specialization = existingDoctor.Specialization,
                Phone = existingDoctor.Phone,
                Email = existingDoctor.Email,
                DepartmentId = existingDoctor.DepartmentId,
                DepartmentName = existingDoctor.DepartmentName
            };

        InitializeDialog();

        LoadDepartments();

        if (existingDoctor is not null)
        {
            txtFullName.Text = existingDoctor.FullName;
            rbMale.Checked = existingDoctor.Gender == "Male";
            rbFemale.Checked = existingDoctor.Gender == "Female";
            txtSpecialization.Text = existingDoctor.Specialization;
            txtPhone.Text = existingDoctor.Phone;
            txtEmail.Text = existingDoctor.Email;
            cmbDepartment.SelectedValue = existingDoctor.DepartmentId;
        }
    }

    private void InitializeDialog()
    {
        Text = Doctor.DoctorId == 0
            ? "Add Doctor"
            : "Edit Doctor";

        Size = new Size(620, 590);
        MinimumSize = new Size(620, 590);
        MaximumSize = new Size(620, 590);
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

        ConfigureTextBox(txtFullName, "Doctor's full name");
        ConfigureTextBox(txtSpecialization, "Specialization");
        ConfigureTextBox(txtPhone, "Phone number");
        ConfigureTextBox(txtEmail, "Email address");

        FlowLayoutPanel genderPanel = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(5, 10, 0, 0)
        };

        genderPanel.Controls.Add(rbMale);
        genderPanel.Controls.Add(rbFemale);

        ConfigureComboBox(cmbDepartment);

        AddField(fields, "Full Name", txtFullName, 0);
        AddField(fields, "Gender", genderPanel, 1);
        AddField(fields, "Specialization", txtSpecialization, 2);
        AddField(fields, "Phone", txtPhone, 3);
        AddField(fields, "Email", txtEmail, 4);
        AddField(fields, "Department", cmbDepartment, 5);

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
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            Margin = new Padding(8, 0, 0, 0)
        };

        btnSave.FlatAppearance.BorderSize = 0;
        btnSave.Click += SaveDoctor;

        Button btnCancel = new()
        {
            Text = "Cancel",
            Width = 110,
            Height = 38,
            BackColor = Color.White,
            ForeColor = UIHelper.TextDark,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(8, 0, 0, 0),
            DialogResult = DialogResult.Cancel
        };

        buttons.Controls.Add(btnSave);
        buttons.Controls.Add(btnCancel);

        layout.Controls.Add(buttons, 0, 2);

        Controls.Add(layout);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private static void ConfigureTextBox(TextBox textBox, string placeholder)
    {
        textBox.Dock = DockStyle.Fill;
        textBox.Font = new Font("Segoe UI", 10);
        textBox.BorderStyle = BorderStyle.FixedSingle;
        textBox.PlaceholderText = placeholder;
        textBox.Margin = new Padding(5, 10, 5, 10);
    }

    private static void ConfigureComboBox(ComboBox comboBox)
    {
        comboBox.Dock = DockStyle.Fill;
        comboBox.Font = new Font("Segoe UI", 10);
        comboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        comboBox.Margin = new Padding(5, 10, 5, 10);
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

    private void LoadDepartments()
    {
        List<Department> departments =
            new DepartmentRepository().GetAll();

        cmbDepartment.DataSource = departments;
        cmbDepartment.DisplayMember = nameof(Department.Name);
        cmbDepartment.ValueMember = nameof(Department.DepartmentId);
        cmbDepartment.SelectedIndex = -1;
    }

    private void SaveDoctor(object? sender, EventArgs e)
    {
        string fullName = txtFullName.Text.Trim();
        string specialization = txtSpecialization.Text.Trim();
        string phone = txtPhone.Text.Trim();
        string email = txtEmail.Text.Trim();

        if (string.IsNullOrWhiteSpace(fullName))
        {
            ShowValidationError("Please enter the doctor's full name.");
            txtFullName.Focus();
            return;
        }

        if (!rbMale.Checked && !rbFemale.Checked)
        {
            ShowValidationError("Please select the doctor's gender.");
            return;
        }

        if (string.IsNullOrWhiteSpace(specialization))
        {
            ShowValidationError("Please enter the specialization.");
            txtSpecialization.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(phone))
        {
            ShowValidationError("Please enter a phone number.");
            txtPhone.Focus();
            return;
        }

        if (!string.IsNullOrWhiteSpace(email))
        {
            try
            {
                _ = new MailAddress(email);
            }
            catch (FormatException)
            {
                ShowValidationError("Please enter a valid email address.");
                txtEmail.Focus();
                return;
            }
        }

        if (cmbDepartment.SelectedValue is not int departmentId)
        {
            ShowValidationError("Please select a department.");
            return;
        }

        string gender = rbMale.Checked ? "Male" : "Female";

        Doctor.FullName = fullName;
        Doctor.Gender = gender;
        Doctor.Specialization = specialization;
        Doctor.Phone = phone;
        Doctor.Email = email;
        Doctor.DepartmentId = departmentId;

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
