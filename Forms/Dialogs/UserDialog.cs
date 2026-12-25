using HMS.Data;
using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class UserDialog : ScaledForm
{
    private readonly ComboBox cmbRole = new();
    private readonly ComboBox cmbDoctor = new();

    private readonly TextBox txtFullName = new();
    private readonly TextBox txtUsername = new();
    private readonly TextBox txtPassword = new();
    private readonly TextBox txtConfirmPassword = new();
    private readonly CheckBox chkMustChangePassword = new();

    private readonly AppUser? existingUser;

    public AppUser User { get; private set; } = new();

    public string NewPassword { get; private set; } = string.Empty;

    public UserDialog(AppUser? existingUser = null)
    {
        this.existingUser = existingUser;

        Text = existingUser == null
            ? "Create User Account"
            : "Edit User Account";

        Size = new Size(570, 540);
        MinimumSize = new Size(570, 540);
        MaximumSize = new Size(570, 540);

        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;

        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 10);

        BuildInterface();
        LoadAvailableDoctors();
        LoadExistingUser();

        cmbRole.SelectedIndexChanged += (_, _) =>
        {
            UpdateDoctorSelection();
        };

        UpdateDoctorSelection();
    }

    private void BuildInterface()
    {
        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(25),
            ColumnCount = 2,
            RowCount = 8
        };

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 34)
        );

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 66)
        );

        for (int i = 0; i < 7; i++)
        {
            layout.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 55)
            );
        }

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 65)
        );

        ConfigureTextBox(txtFullName);
        ConfigureTextBox(txtUsername);

        ConfigureTextBox(txtPassword);
        ConfigureTextBox(txtConfirmPassword);

        txtPassword.UseSystemPasswordChar = true;
        txtConfirmPassword.UseSystemPasswordChar = true;

        cmbRole.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbRole.Font = new Font("Segoe UI", 10);
        cmbRole.Items.AddRange(UserRoles.All);

        cmbDoctor.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbDoctor.Font = new Font("Segoe UI", 10);

        AddField(layout, 0, "Full Name", txtFullName);
        AddField(layout, 1, "Username", txtUsername);
        AddField(layout, 2, "Role", cmbRole);
        AddField(layout, 3, "Doctor Record", cmbDoctor);
        AddField(layout, 4, "Password", txtPassword);
        AddField(layout, 5, "Confirm Password", txtConfirmPassword);

        chkMustChangePassword.Text =
            "Require a password change at next sign-in";

        chkMustChangePassword.Font = new Font("Segoe UI", 9);
        chkMustChangePassword.ForeColor = UIHelper.TextMuted;
        chkMustChangePassword.Dock = DockStyle.Fill;
        chkMustChangePassword.Margin = new Padding(3, 8, 3, 8);

        layout.Controls.Add(chkMustChangePassword, 1, 6);

        if (existingUser != null)
        {
            txtPassword.PlaceholderText =
                "Leave blank to keep existing password";

            txtConfirmPassword.PlaceholderText =
                "Repeat new password";

            chkMustChangePassword.Checked =
                existingUser.MustChangePassword;
        }
        else
        {
            txtPassword.PlaceholderText =
                "At least 8 characters, mixed case, number, symbol";
        }

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnSave = CreateButton(
            "Save Account",
            UIHelper.Primary,
            Color.White
        );

        Button btnCancel = CreateButton(
            "Cancel",
            Color.FromArgb(243, 244, 246),
            UIHelper.TextDark
        );

        btnSave.Click += (_, _) => SaveUser();

        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttons.Controls.Add(btnSave);
        buttons.Controls.Add(btnCancel);

        layout.Controls.Add(buttons, 0, 7);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void LoadAvailableDoctors()
    {
        List<Doctor> doctors =
            new UserRepository().GetAvailableDoctors(
                existingUser?.UserId
            );

        cmbDoctor.DataSource = doctors;
        cmbDoctor.DisplayMember = nameof(Doctor.FullName);
        cmbDoctor.ValueMember = nameof(Doctor.DoctorId);
    }

    private void LoadExistingUser()
    {
        if (existingUser == null)
        {
            cmbRole.SelectedItem = UserRoles.Receptionist;
            return;
        }

        txtFullName.Text = existingUser.FullName;
        txtUsername.Text = existingUser.Username;

        cmbRole.SelectedItem = UserRoles.Normalize(existingUser.Role);

        if (existingUser.DoctorId.HasValue)
        {
            cmbDoctor.SelectedValue = existingUser.DoctorId.Value;
        }
    }

    private void UpdateDoctorSelection()
    {
        bool isDoctor =
            cmbRole.SelectedItem?.ToString() == UserRoles.Doctor;

        cmbDoctor.Enabled = isDoctor;
    }

    private void SaveUser()
    {
        if (string.IsNullOrWhiteSpace(txtFullName.Text))
        {
            ShowValidation("Please enter the full name.");
            txtFullName.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(txtUsername.Text) ||
            txtUsername.Text.Trim().Length < 3)
        {
            ShowValidation(
                "Username must contain at least 3 characters."
            );
            txtUsername.Focus();
            return;
        }

        string role = cmbRole.SelectedItem?.ToString() ?? "";

        if (string.IsNullOrWhiteSpace(role))
        {
            ShowValidation("Please select a role.");
            return;
        }

        int? doctorId = null;

        if (role == UserRoles.Doctor)
        {
            if (cmbDoctor.SelectedValue == null)
            {
                ShowValidation(
                    "Please select the doctor record associated with this account."
                );
                return;
            }

            doctorId = Convert.ToInt32(cmbDoctor.SelectedValue);
        }

        string password = txtPassword.Text;
        string confirmation = txtConfirmPassword.Text;

        if (existingUser == null || password.Length > 0)
        {
            try
            {
                PasswordPolicy.EnsureValid(password);
            }
            catch (InvalidOperationException ex)
            {
                ShowValidation(ex.Message);
                txtPassword.Focus();
                return;
            }

            if (password != confirmation)
            {
                ShowValidation("The passwords do not match.");
                txtConfirmPassword.Focus();
                return;
            }
        }

        User = new AppUser
        {
            UserId = existingUser?.UserId ?? 0,
            FullName = txtFullName.Text.Trim(),
            Username = txtUsername.Text.Trim(),
            Role = role,
            DoctorId = doctorId,
            MustChangePassword = chkMustChangePassword.Checked
        };

        NewPassword = password;

        DialogResult = DialogResult.OK;
        Close();
    }

    private static void ConfigureTextBox(TextBox textBox)
    {
        textBox.Font = new Font("Segoe UI", 10);
        textBox.BorderStyle = BorderStyle.FixedSingle;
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

    private static void ShowValidation(string message)
    {
        MessageBox.Show(
            message,
            "User Account Validation",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}