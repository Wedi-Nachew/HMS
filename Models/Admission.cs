namespace HMS.Models;

public class Admission
{
    public int AdmissionId { get; set; }

    public int PatientId { get; set; }

    public DateTime AdmissionDate { get; set; }

    public DateTime? DischargeDate { get; set; }

    public string Ward { get; set; } = string.Empty;

    public string RoomNumber { get; set; } = string.Empty;

    public string Status { get; set; } = AdmissionStatuses.Admitted;

    public int? CreatedByUserId { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int? ModifiedByUserId { get; set; }

    public DateTime? ModifiedAt { get; set; }

    // Display-only property populated through the Patients table.
    public string PatientName { get; set; } = string.Empty;
}
