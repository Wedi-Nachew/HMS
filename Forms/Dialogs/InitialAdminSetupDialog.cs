using HMS.Data;
using HMS.Services;

namespace HMS.Forms.Dialogs;

/// <summary>
/// Shown on first launch when no administrator account exists in the database,
/// avoiding any hardcoded default credentials in production builds.
/// </summary>
public class InitialAdminSetupDialog : ScaledForm
{
    private readonly TextBox txtFullName = new();
    private readonly TextBox txtUsername = new();
    private readonly TextBox txtPassword = new();
    private readonly TextBox txtConfirm = new();

    public InitialAdminSetupDialog()
    {
        Text = "HMS First-Time Administrator Setup";
        Size = new Size(520, 460);
        MinimumSize = new Size(520, 460);
        MaximumSize = new Size(520, 460);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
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
            Padding = new Padding(24),
            ColumnCount = 2,
            RowCount = 7
        };

        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));

        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
        for (int i = 0; i < 4; i++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        }
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));

        Label lblIntro = new()
        {
            Text = "No administrator account exists yet.\nCreate the initial system administrator account to continue.",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(lblIntro, 0, 0);
        layout.SetColumnSpan(lblIntro, 2);

        ConfigureTextBox(txtFullName, "System Administrator", "Full Name", 0);
        txtFullName.Text = "System Admin";

        ConfigureTextBox(txtUsername, "admin", "Username", 1);
        txtUsername.Text = "admin";

        ConfigureTextBox(txtPassword, "Strong password", "Password", 2);
        txtPassword.UseSystemPasswordChar = true;

        ConfigureTextBox(txtConfirm, "Re-enter password", "Confirm Password", 3);
        txtConfirm.UseSystemPasswordChar = true;

        AddField(layout, 1, "Full Name", txtFullName);
        AddField(layout, 2, "Username", txtUsername);
        AddField(layout, 3, "Password", txtPassword);
        AddField(layout, 4, "Confirm", txtConfirm);

        Label lblPolicy = new()
        {
            Text = PasswordPolicy.Requirements,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9),
            ForeColor = UIHelper.TextMuted,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(lblPolicy, 0, 5);
        layout.SetColumnSpan(lblPolicy, 2);

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnSave = UIComponents.CreateActionButton("Create Admin", UIHelper.Primary, 145, "Create Administrator", 4);
        Button btnCancel = UIComponents.CreateActionButton("Exit", Color.FromArgb(107, 114, 128), 95, "Exit Application", 5);

        btnSave.Click += (_, _) => SaveAdmin();
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttons.Controls.Add(btnSave);
        buttons.Controls.Add(btnCancel);

        layout.Controls.Add(buttons, 0, 6);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void SaveAdmin()
    {
        if (txtPassword.Text != txtConfirm.Text)
        {
            MessageBox.Show(
                "Password and confirmation do not match.",
                "Validation",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );
            txtConfirm.Focus();
            return;
        }

        try
        {
            Database.CreateInitialAdministrator(
                txtFullName.Text,
                txtUsername.Text,
                txtPassword.Text
            );

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(
                ex.Message,
                "Administrator Setup",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );
        }
    }

    private static void ConfigureTextBox(TextBox tb, string placeholder, string accessibleName, int tabIndex)
    {
        tb.Dock = DockStyle.Fill;
        tb.Font = new Font("Segoe UI", 10);
        tb.BorderStyle = BorderStyle.FixedSingle;
        tb.PlaceholderText = placeholder;
        tb.AccessibleName = accessibleName;
        tb.TabIndex = tabIndex;
        tb.Margin = new Padding(3, 8, 3, 8);
    }

    private static void AddField(TableLayoutPanel layout, int row, string labelText, Control input)
    {
        Label label = new()
        {
            Text = labelText,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = UIHelper.TextMuted,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(label, 0, row);
        layout.Controls.Add(input, 1, row);
    }
}
