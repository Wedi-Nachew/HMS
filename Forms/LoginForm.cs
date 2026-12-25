using HMS.Services;
using HMS.Models;
using HMS.Forms.Dialogs;
using System.Drawing;

namespace HMS.Forms;

public class LoginForm : ScaledForm
{
    private readonly AuthService _authService = new();


    private TextBox txtUsername = null!;
    private TextBox txtPassword = null!;
    private CheckBox chkShowPassword = null!;
    private Button btnLogin = null!;

    public AppUser? AuthenticatedUser { get; private set; }
    public string LoggedInUsername { get; private set; } = "";

    public LoginForm()
    {
        InitializeLoginForm();
    }

    private void InitializeLoginForm()
    {
        Text = "HMS - Login";
        Size = new Size(1000, 650);
        MinimumSize = new Size(850, 550);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UIHelper.Background;
        Font = UIHelper.NormalFont;

        Panel mainPanel = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.White,
        };

        Panel leftPanel = new()
        {
            Dock = DockStyle.Left,
            Width = 430,
            BackColor = UIHelper.Sidebar
        };

        Label logo = new()
        {
            Text = "✚  MEDCARE",
            Font = new Font("Segoe UI", 24, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(65, 85)
        };

        Label welcome = new()
        {
            Text = "Hospital Management\nSystem",
            Font = new Font("Segoe UI", 25, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(65, 190)
        };

        Label description = new()
        {
            Text = "A smarter way to manage hospital\noperations and patient information.",
            Font = new Font("Segoe UI", 11),
            ForeColor = Color.LightGray,
            AutoSize = true,
            Location = new Point(68, 300)
        };

        Label footer = new()
        {
            Text = "HMS | SWE Group 1",
            Font = UIHelper.SmallFont,
            ForeColor = Color.LightGray,
            AutoSize = true,
            Location = new Point(65, 520)
        };

        leftPanel.Controls.AddRange([logo, welcome, description, footer]);

        Panel loginPanel = new()
        {
            Size = new Size(400, 400),
            BackColor = UIHelper.White,
            Anchor = AnchorStyles.None
        };

        Label title = new()
        {
            Text = "Welcome back",
            Font = new Font("Segoe UI", 23, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            AutoSize = true,
            Location = new Point(10, 10)
        };

        Label subtitle = new()
        {
            Text = "Sign in to access your dashboard",
            Font = UIHelper.NormalFont,
            ForeColor = UIHelper.TextMuted,
            AutoSize = true,
            Location = new Point(12, 55)
        };

        Label usernameLabel = CreateFieldLabel("Username", 110);

        txtUsername = new TextBox
        {
            Location = new Point(12, 137),
            Width = 350,
            Height = 38,
            Font = UIHelper.NormalFont
        };

        Label passwordLabel = CreateFieldLabel("Password", 195);

        txtPassword = new TextBox
        {
            Location = new Point(12, 222),
            Width = 350,
            Height = 38,
            Font = UIHelper.NormalFont,
            UseSystemPasswordChar = true
        };

        chkShowPassword = new CheckBox
        {
            Text = "Show password",
            Location = new Point(12, 270),
            AutoSize = true,
            Font = UIHelper.SmallFont,
            ForeColor = UIHelper.TextMuted
        };

        chkShowPassword.CheckedChanged += (_, _) =>
        {
            txtPassword.UseSystemPasswordChar =
                !chkShowPassword.Checked;
        };

        btnLogin = UIHelper.CreateButton(
            "Sign In",
            UIHelper.Primary,
            Color.White,
            350,
            45
        );

        btnLogin.Location = new Point(12, 315);
        btnLogin.Click += BtnLogin_Click;

        loginPanel.Controls.AddRange([title, subtitle, usernameLabel, txtUsername, passwordLabel, txtPassword, chkShowPassword, btnLogin]);

        mainPanel.Controls.Add(loginPanel);
        mainPanel.Controls.Add(leftPanel);

        Controls.Add(mainPanel);

        Shown += (_, _) =>
        {
            loginPanel.Location = new Point(
                leftPanel.Width + (mainPanel.ClientSize.Width - leftPanel.Width - loginPanel.Width) / 2, (mainPanel.ClientSize.Height - loginPanel.Height) / 2
            );
        };

        AcceptButton = btnLogin;
    }

    private Label CreateFieldLabel(string text, int top)
    {
        return new Label
        {
            Text = text,
            Location = new Point(12, top),
            AutoSize = true,
            Font = new Font("segoe UI", 10, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };
    }

    private void BtnLogin_Click(object? sender, EventArgs e)
    {
        string username = txtUsername.Text.Trim();
        string password = txtPassword.Text.Trim();


        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            MessageBox.Show(
                "Both username and password are required.",
                "Validation Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );

            return;
        }

        try
        {
            btnLogin.Enabled = false;


            AppUser? user = _authService.Authenticate(username, password);
            if (user == null)
            {
                MessageBox.Show(
                    "Invalid username or password.",
                    "Login Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );

                txtPassword.Clear();
                txtPassword.Focus();

                return;
            }

            AppSession.Start(user);

            if (user.MustChangePassword)
            {
                using ChangePasswordDialog dialog = new(
                    user,
                    requireCurrentPassword: false,
                    forced: true
                );

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    AppSession.End();
                    txtPassword.Clear();
                    txtPassword.Focus();
                    return;
                }

                _authService.ChangePassword(
                    user.UserId,
                    dialog.NewPassword
                );

                user.MustChangePassword = false;
            }

            AuthenticatedUser = user;
            LoggedInUsername = user.Username;

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"An error occured during login:\n{ex.Message}",
                "Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
        }
        finally
        {
            btnLogin.Enabled = true;
        }
    }
}