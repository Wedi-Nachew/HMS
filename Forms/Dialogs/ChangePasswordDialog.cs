using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

/// <summary>
/// Used for the mandatory first-login password change and for future
/// voluntary password changes.
/// </summary>
public class ChangePasswordDialog : ScaledForm
{
    private readonly AppUser user;
    private readonly bool requireCurrentPassword;
    private readonly bool forced;

    private readonly TextBox txtCurrentPassword = new();
    private readonly TextBox txtNewPassword = new();
    private readonly TextBox txtConfirmPassword = new();

    public string NewPassword { get; private set; } = string.Empty;

    public ChangePasswordDialog(
        AppUser user,
        bool requireCurrentPassword = false,
        bool forced = false)
    {
        this.user = user;
        this.requireCurrentPassword = requireCurrentPassword;
        this.forced = forced;

        Text = forced
            ? "Password Change Required"
            : "Change Password";

        Size = new Size(540, requireCurrentPassword ? 430 : 360);
        MinimumSize = Size;
        MaximumSize = Size;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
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
            Padding = new Padding(26),
            ColumnCount = 2,
            RowCount = 10
        };

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 34)
        );

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 66)
        );

        Label title = new()
        {
            Text = forced
                ? "Choose a new password"
                : "Update your password",
            Font = new Font("Segoe UI", 15, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6)
        };

        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 2);

        Label subtitle = new()
        {
            Text = forced
                ? $"Signed in as {user.Username}. The default administrator " +
                  "password must be replaced before you can continue."
                : "Enter your new password below.",
            Font = new Font("Segoe UI", 9),
            ForeColor = UIHelper.TextMuted,
            AutoSize = true,
            MaximumSize = new Size(460, 0),
            Margin = new Padding(0, 0, 0, 10)
        };

        layout.Controls.Add(subtitle, 0, 1);
        layout.SetColumnSpan(subtitle, 2);

        int row = 2;

        if (requireCurrentPassword)
        {
            AddField(
                layout,
                row++,
                "Current Password",
                txtCurrentPassword
            );
        }

        AddField(layout, row++, "New Password", txtNewPassword);
        AddField(
            layout,
            row++,
            "Confirm Password",
            txtConfirmPassword
        );

        Label hint = new()
        {
            Text = PasswordPolicy.Requirements,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = UIHelper.TextMuted,
            AutoSize = true,
            MaximumSize = new Size(460, 0),
            Margin = new Padding(0, 6, 0, 10)
        };

        layout.Controls.Add(hint, 0, row++);
        layout.SetColumnSpan(hint, 2);

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };

        Button btnSave = CreateButton(
            "Save Password",
            UIHelper.Primary,
            Color.White
        );

        Button btnCancel = CreateButton(
            "Cancel",
            Color.FromArgb(243, 244, 246),
            UIHelper.TextDark
        );

        btnSave.Click += (_, _) => SavePassword();

        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttons.Controls.Add(btnSave);
        buttons.Controls.Add(btnCancel);

        layout.Controls.Add(buttons, 0, row);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void SavePassword()
    {
        string newPassword = txtNewPassword.Text;

        if (requireCurrentPassword)
        {
            AppUser? authenticated = new AuthService().Authenticate(
                user.Username,
                txtCurrentPassword.Text
            );

            if (authenticated == null)
            {
                ShowValidation(
                    "The current password is incorrect."
                );
                txtCurrentPassword.Focus();
                return;
            }
        }

        try
        {
            PasswordPolicy.EnsureValid(newPassword);
        }
        catch (InvalidOperationException ex)
        {
            ShowValidation(ex.Message);
            txtNewPassword.Focus();
            return;
        }

        if (newPassword != txtConfirmPassword.Text)
        {
            ShowValidation("The passwords do not match.");
            txtConfirmPassword.Focus();
            return;
        }

        NewPassword = newPassword;
        DialogResult = DialogResult.OK;
        Close();
    }

    private static void AddField(
        TableLayoutPanel layout,
        int row,
        string labelText,
        TextBox input)
    {
        Label label = new()
        {
            Text = labelText,
            ForeColor = UIHelper.TextMuted,
            Font = new Font("Segoe UI", 9),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        input.Font = new Font("Segoe UI", 10);
        input.BorderStyle = BorderStyle.FixedSingle;
        input.UseSystemPasswordChar = true;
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
            Size = new Size(135, 38),
            BackColor = background,
            ForeColor = foreground,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(5),
            FlatAppearance = { BorderSize = 0 }
        };
    }

    private static void ShowValidation(string message)
    {
        MessageBox.Show(
            message,
            "Password Change",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}
