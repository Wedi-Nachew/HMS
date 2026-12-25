namespace HMS.Models;

public class LabOrder
{
    public int LabOrderId { get; set; }

    public int PatientId { get; set; }

    public int DoctorId { get; set; }

    public int? AppointmentId { get; set; }

    public string TestName { get; set; } = string.Empty;

    public string Instructions { get; set; } = string.Empty;

    public DateTime OrderedAt { get; set; }

    public string Status { get; set; } = LabOrderStatuses.Pending;

    public int? BillId { get; set; }

    public string PatientName { get; set; } = string.Empty;

    public string DoctorName { get; set; } = string.Empty;
}
