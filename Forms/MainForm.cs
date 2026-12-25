using HMS.Models;
using HMS.Services;
using System.Drawing;

namespace HMS.Forms;

public class MainForm : ScaledForm
{
    private readonly AppUser _currentuser;

    private Panel contentPanel = null!;
    private Panel pagePanel = null!;
    private Label pageTitle = null!;

    private readonly Dictionary<string, Button> navButtons = new();

    public MainForm(AppUser currentuser)
    {
        _currentuser = currentuser;

        InitializeMainForm();
        ShowDashboard();
    }

    private void InitializeMainForm()
    {
        Text = "HMS - Hospital Management System";
        Size = new Size(1250, 800);
        MinimumSize = new Size(1000, 650);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UIHelper.Background;
        Font = UIHelper.NormalFont;

        Panel sidebar = new()
        {
            Dock = DockStyle.Left,
            Width = 235,
            BackColor = UIHelper.Sidebar,
            AutoScroll = true,
            AccessibleName = "Navigation sidebar"
        };

        Label logo = new()
        {
            Text = "✚ MEDCARE",
            Font = new Font("Segoe UI", 19, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(25, 30),
            AutoSize = true
        };

        Label menuLabel = new()
        {
            Text = "MAIN MENU",
            Font = UIHelper.SmallFont,
            ForeColor = Color.LightGray,
            Location = new Point(25, 110),
            AutoSize = true
        };

        sidebar.Controls.Add(logo);
        sidebar.Controls.Add(menuLabel);

        List<string> menuItems = GetNavigationItems();

        int y = 150;
        int tabIdx = 0;

        foreach (string item in menuItems)
        {
            Button button = new()
            {
                Text = "   " + item,
                Location = new Point(15, y),
                Size = new Size(205, 43),
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                BackColor = item == "Dashboard"
                    ? UIHelper.Primary
                    : UIHelper.Sidebar,
                Font = UIHelper.NormalFont,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand,
                AccessibleName = item,
                TabIndex = tabIdx++
            };

            button.FlatAppearance.BorderSize = 0;
            button.Click += (_, _) => NavigateTo(item);

            navButtons[item] = button;
            sidebar.Controls.Add(button);

            y += 52;
        }

        Label version = new()
        {
            Text = "Hospital Management System\nVersion 1.0",
            ForeColor = Color.LightGray,
            Font = UIHelper.SmallFont,
            AutoSize = true,
            Dock = DockStyle.Bottom,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(20, 0, 0, 15)
        };

        sidebar.Controls.Add(version);

        contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.Background
        };

        Panel topBar = new()
        {
            Dock = DockStyle.Top,
            Height = 75,
            BackColor = Color.White,
            Padding = new Padding(25, 0, 25, 0)
        };

        pageTitle = new Label
        {
            Text = "Dashboard",
            Font = new Font("Segoe UI", 17, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            AutoSize = true,
            Location = new Point(25, 24),
            AccessibleName = "Current page title"
        };

        Label userLabel = new()
        {
            Text = $"Welcome, {_currentuser.FullName}. You are signed in as {_currentuser.Role}",
            Font = UIHelper.NormalFont,
            ForeColor = UIHelper.TextMuted,
            AutoSize = true
        };

        Button logoutButton = UIHelper.CreateButton(
            "Logout",
            Color.FromArgb(254, 226, 226),
            Color.FromArgb(185, 28, 28),
            90,
            38,
            "Logout"
        );
        logoutButton.TabIndex = tabIdx;

        logoutButton.Click += (_, _) =>
        {
            DialogResult result = MessageBox.Show(
                "Are you sure you want to log out?",
                "Logout",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (result == DialogResult.Yes)
            {
                AppSession.End();
                DialogResult = DialogResult.Retry;
                Close();
            }
        };

        userLabel.Margin = new Padding(0, 7, 18, 0);
        logoutButton.Margin = new Padding(0);

        FlowLayoutPanel topActions = new()
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 18, 0, 0)
        };

        topActions.Controls.Add(userLabel);
        topActions.Controls.Add(logoutButton);

        topBar.Controls.Add(topActions);
        topBar.Controls.Add(pageTitle);

        pagePanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(25),
            BackColor = UIHelper.Background
        };

        contentPanel.Controls.Add(pagePanel);
        contentPanel.Controls.Add(topBar);

        Controls.Add(contentPanel);
        Controls.Add(sidebar);
    }

    private void NavigateTo(string page)
    {
        if (!CanAccessPage(page))
        {
            MessageBox.Show(
                "You do not have permission to access this module.",
                "Access Denied",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );

            return;
        }

        if (page == "Dashboard")
        {
            ShowDashboard();
            return;
        }

        UpdateNavigationHighlight(page);
        pageTitle.Text = page;
        pagePanel.Controls.Clear();

        UserControl? control = page switch
        {
            "My Appointments" => new DoctorAppointmentsControl(_currentuser),
            "Laboratory Orders" => new DoctorLabOrdersControl(_currentuser),
            "My Prescriptions" => new DoctorPrescriptionsControl(_currentuser),
            "Test Worklist" => new LabWorklistControl(_currentuser),
            "Completed Results" => new LabResultsControl(_currentuser),
            "Prescription Queue" => new PharmacyPrescriptionsControl(_currentuser),
            "Dispensing History" => new PharmacyHistoryControl(_currentuser),
            "Departments" => new DepartmentsControl(_currentuser),
            "Doctors" => new DoctorsControl(_currentuser),
            "Patients" => new PatientsControl(_currentuser),
            "Appointments" => new AppointmentsControl(_currentuser),
            "Admissions" => new AdmissionsControl(_currentuser),
            "Billing" => new BillingControl(_currentuser),
            "Reports" => new ReportsControl(_currentuser),
            "Users" => new UsersControl(_currentuser),
            _ => null
        };

        if (control != null)
        {
            control.Dock = DockStyle.Fill;
            pagePanel.Controls.Add(control);
            return;
        }

        Label message = new()
        {
            Text = $"{page} module\n\nThis module will be implemented in an upcoming milestone.",
            Font = new Font("Segoe UI", 15, FontStyle.Regular),
            ForeColor = UIHelper.TextMuted,
            AutoSize = true,
            Location = new Point(30, 40)
        };

        pagePanel.Controls.Add(message);
    }

    private void ShowDashboard()
    {
        pageTitle.Text = "Dashboard";
        pagePanel.Controls.Clear();
        UpdateNavigationHighlight("Dashboard");

        UserControl dashboard = _currentuser.Role switch
        {
            UserRoles.Doctor => new DoctorDashboardControl(_currentuser, NavigateTo),
            UserRoles.LaboratoryTechnician => new LabTechnicianDashboardControl(_currentuser, NavigateTo),
            UserRoles.Receptionist => new ReceptionistDashboardControl(_currentuser, NavigateTo),
            UserRoles.Pharmacist => new PharmacistDashboardControl(_currentuser, NavigateTo),
            _ => new DashboardControl(_currentuser)
        };

        dashboard.Dock = DockStyle.Fill;
        pagePanel.Controls.Add(dashboard);
    }

    private void UpdateNavigationHighlight(string page)
    {
        foreach (KeyValuePair<string, Button> entry in navButtons)
        {
            entry.Value.BackColor = entry.Key == page
                ? UIHelper.Primary
                : UIHelper.Sidebar;
        }
    }

    private List<string> GetNavigationItems()
    {
        return _currentuser.Role switch
        {
            UserRoles.Administrator =>
            [
                "Dashboard",
                "Patients",
                "Doctors",
                "Departments",
                "Appointments",
                "Admissions",
                "Billing",
                "Reports",
                "Users"
            ],

            UserRoles.Receptionist =>
            [
                "Dashboard",
                "Patients",
                "Appointments",
                "Admissions",
                "Billing"
            ],

            UserRoles.Doctor =>
            [
                "Dashboard",
                "My Appointments",
                "Laboratory Orders",
                "My Prescriptions"
            ],

            UserRoles.LaboratoryTechnician =>
            [
                "Dashboard",
                "Test Worklist",
                "Completed Results"
            ],

            UserRoles.Pharmacist =>
            [
                "Dashboard",
                "Prescription Queue",
                "Dispensing History"
            ],

            _ => ["Dashboard"]
        };
    }

    private bool CanAccessPage(string page)
    {
        return GetNavigationItems().Contains(page);
    }
}
