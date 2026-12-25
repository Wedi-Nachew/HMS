namespace HMS.Models;

public class ReceptionistDashboardData
{
    public int TotalPatients { get; set; }

    public int NewPatientsToday { get; set; }

    public int TodayAppointments { get; set; }

    public int ActiveAdmissions { get; set; }

    public int PendingBills { get; set; }

    public decimal OutstandingBalance { get; set; }

    public decimal PaymentsToday { get; set; }

    public List<ReceptionistAppointmentItem> TodayAppointmentList
    { get; set; } = new();

    public List<ReceptionistAdmissionItem> RecentAdmissions
    { get; set; } = new();
}

public class ReceptionistAppointmentItem
{
    public int AppointmentId { get; set; }

    public string PatientName { get; set; } = string.Empty;

    public string DoctorName { get; set; } = string.Empty;

    public DateTime AppointmentDate { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;
}

public class ReceptionistAdmissionItem
{
    public int AdmissionId { get; set; }

    public string PatientName { get; set; } = string.Empty;

    public string Ward { get; set; } = string.Empty;

    public string RoomNumber { get; set; } = string.Empty;

    public DateTime AdmissionDate { get; set; }

    public string Status { get; set; } = string.Empty;
}