
using HMS.Data;
using HMS.Models;
using HMS.Services;

namespace HMS.Forms.Dialogs;

public class AppointmentDialog : ScaledForm
{
    private readonly ComboBox cmbPatient = new();
    private readonly ComboBox cmbDoctor = new();
    private readonly DateTimePicker dtpAppointmentDate = new();
    private readonly TextBox txtReason = new();
    private readonly ComboBox cmbStatus = new();

    public Appointment Appointment { get; private set; }

    public AppointmentDialog(Appointment? existingAppointment = null)
    {
        Appointment = existingAppointment is null
            ? new Appointment
            {
                AppointmentDate = DateTime.Now.AddDays(1),
                Status = AppointmentStatuses.Scheduled
            }
            : new Appointment
            {
                AppointmentId = existingAppointment.AppointmentId,
                PatientId = existingAppointment.PatientId,
                DoctorId = existingAppointment.DoctorId,
                AppointmentDate = existingAppointment.AppointmentDate,
                Reason = existingAppointment.Reason,
                Status = existingAppointment.Status,
                PatientName = existingAppointment.PatientName,
                DoctorName = existingAppointment.DoctorName
            };

        InitializeDialog();
        LoadPatientsAndDoctors();

        if (existingAppointment is not null)
        {
            cmbPatient.SelectedValue = existingAppointment.PatientId;
            cmbDoctor.SelectedValue = existingAppointment.DoctorId;

            dtpAppointmentDate.Value =
                existingAppointment.AppointmentDate;

            txtReason.Text = existingAppointment.Reason;
            cmbStatus.SelectedItem = existingAppointment.Status;
        }
        else
        {
            cmbStatus.SelectedItem = AppointmentStatuses.Scheduled;
        }
    }

    private void InitializeDialog()
    {
        Text = Appointment.AppointmentId == 0
            ? "Schedule Appointment"
            : "Edit Appointment";

        Size = new Size(650, 580);
        MinimumSize = new Size(650, 580);
        MaximumSize = new Size(650, 580);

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
            RowCount = 5
        };

        fields.ColumnStyles.Add(
            new ColumnStyle(SizeType.Absolute, 155)
        );

        fields.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100)
        );

        for (int i = 0; i < 5; i++)
        {
            fields.RowStyles.Add(
                new RowStyle(SizeType.Percent, 20)
            );
        }

        ConfigureComboBox(cmbPatient);
        ConfigureComboBox(cmbDoctor);
        ConfigureComboBox(cmbStatus);

        cmbStatus.Items.AddRange(new object[]
        {
            AppointmentStatuses.Scheduled,
            AppointmentStatuses.Completed,
            AppointmentStatuses.Cancelled
        });

        dtpAppointmentDate.Dock = DockStyle.Fill;
        dtpAppointmentDate.Format = DateTimePickerFormat.Custom;
        dtpAppointmentDate.CustomFormat = "dd MMM yyyy   hh:mm tt";
        dtpAppointmentDate.ShowUpDown = true;
        dtpAppointmentDate.Margin = new Padding(5, 10, 5, 10);

        txtReason.Dock = DockStyle.Fill;
        txtReason.Font = new Font("Segoe UI", 10);
        txtReason.BorderStyle = BorderStyle.FixedSingle;
        txtReason.Multiline = true;
        txtReason.ScrollBars = ScrollBars.Vertical;
        txtReason.PlaceholderText = "Enter the reason for the appointment";
        txtReason.Margin = new Padding(5, 10, 5, 10);

        AddField(fields, "Patient", cmbPatient, 0);
        AddField(fields, "Doctor", cmbDoctor, 1);
        AddField(fields, "Date and Time", dtpAppointmentDate, 2);
        AddField(fields, "Reason", txtReason, 3);
        AddField(fields, "Status", cmbStatus, 4);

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
        btnSave.Click += SaveAppointment;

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

    private static void ConfigureComboBox(ComboBox comboBox)
    {
        comboBox.Dock = DockStyle.Fill;
        comboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        comboBox.Font = new Font("Segoe UI", 10);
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

    private void LoadPatientsAndDoctors()
    {
        List<Patient> patients =
            new PatientRepository().GetAll();

        List<Doctor> doctors =
            new DoctorRepository().GetAll();

        cmbPatient.DataSource = patients;
        cmbPatient.DisplayMember = nameof(Patient.FullName);
        cmbPatient.ValueMember = nameof(Patient.PatientId);
        cmbPatient.SelectedIndex = -1;

        cmbDoctor.DataSource = doctors;
        cmbDoctor.DisplayMember = nameof(Doctor.FullName);
        cmbDoctor.ValueMember = nameof(Doctor.DoctorId);
        cmbDoctor.SelectedIndex = -1;
    }

    private void SaveAppointment(object? sender, EventArgs e)
    {
        if (cmbPatient.SelectedValue is not int patientId)
        {
            ShowValidationError("Please select a patient.");
            return;
        }

        if (cmbDoctor.SelectedValue is not int doctorId)
        {
            ShowValidationError("Please select a doctor.");
            return;
        }

        if (string.IsNullOrWhiteSpace(txtReason.Text))
        {
            ShowValidationError("Please enter the appointment reason.");
            txtReason.Focus();
            return;
        }

        if (cmbStatus.SelectedItem is not string status)
        {
            ShowValidationError("Please select an appointment status.");
            return;
        }

        Appointment.PatientId = patientId;
        Appointment.DoctorId = doctorId;
        Appointment.AppointmentDate = dtpAppointmentDate.Value;
        Appointment.Reason = txtReason.Text.Trim();
        Appointment.Status = status;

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
