namespace HMS.Models;

public class Prescription
{
    public int PrescriptionId { get; set; }

    public int PatientId { get; set; }

    public int DoctorId { get; set; }

    public int? AppointmentId { get; set; }

    public DateTime PrescriptionDate { get; set; }

    public string Notes { get; set; } = string.Empty;

    public string Status { get; set; } = PrescriptionStatuses.Pending;

    public int? BillId { get; set; }

    public string PatientName { get; set; } = string.Empty;

    public string DoctorName { get; set; } = string.Empty;

    public List<PrescriptionItem> Items { get; set; } = new();
}
