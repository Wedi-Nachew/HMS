using HMS.Models;
using HMS.Services;
using System.Drawing;

namespace HMS.Forms.Dialogs;

public class DepartmentDialog : ScaledForm
{
    private readonly TextBox txtName;
    private readonly TextBox txtDescription;

    public Department Department { get; private set; }

    public DepartmentDialog(Department? existingDepartment = null)
    {
        Department = existingDepartment is null
        ? new Department()
        : new Department
        {
            DepartmentId = existingDepartment.DepartmentId,
            Name = existingDepartment.Name,
            Description = existingDepartment.Description
        };

        bool isEditing = existingDepartment is not null;

        Text = isEditing ? "Edit Department" : "Create Department";
        Size = new Size(480, 400);
        MinimumSize = new Size(480, 400);
        MaximumSize = new Size(480, 400);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;

        Label heading = new()
        {
            Text = isEditing ? "Edit Department" : "New Department",
            Font = new Font("Segoe UI", 19, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            Location = new Point(30, 25),
            AutoSize = true
        };

        Label nameLabel = new()
        {
            Text = "Department Name *",
            Location = new Point(30, 95),
            AutoSize = true,
            Font = UIHelper.SubHeadingFont
        };

        txtName = new TextBox
        {
            Location = new Point(30, 120),
            Size = new Size(400, 35),
            Font = UIHelper.NormalFont,
            Text = Department.Name,
            MaxLength = 100
        };

        Label descriptionLabel = new()
        {
            Text = "Description",
            Location = new Point(30, 175),
            AutoSize = true,
            Font = UIHelper.SubHeadingFont
        };

        txtDescription = new TextBox
        {
            Location = new Point(30, 200),
            Size = new Size(400, 65),
            Multiline = true,
            Font = UIHelper.NormalFont,
            Text = Department.Description,
            MaxLength = 500,
            ScrollBars = ScrollBars.Vertical
        };

        Button btnCancel = UIHelper.CreateButton(
           "Cancel",
           Color.FromArgb(243, 244, 246),
           UIHelper.TextDark,
           100,
           40
       );

        btnCancel.Location = new Point(210, 300);
        btnCancel.DialogResult = DialogResult.Cancel;

        Button btnSave = UIHelper.CreateButton(
           isEditing ? "Update" : "Save",
           UIHelper.Primary,
           Color.White,
           120,
           40
       );

        btnSave.Location = new Point(320, 300);
        btnSave.Click += SaveDepartment;

        Controls.AddRange(
        [
            heading,
            nameLabel,
            txtName,
            descriptionLabel,
            txtDescription,
            btnCancel,
            btnSave
        ]);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void SaveDepartment(object? sender, EventArgs e)
    {
        string name = txtName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show(
                "Department name is required",
                "Validation Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );

            txtName.Focus();
            return;
        }

        Department.Name = name;
        Department.Description = txtDescription.Text.Trim();

        DialogResult = DialogResult.OK;
        Close();
    }
}