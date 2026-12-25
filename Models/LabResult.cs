namespace HMS.Models;

public class LabResult
{
    public int LabResultId { get; set; }

    public int LabOrderId { get; set; }

    public string ResultText { get; set; } = string.Empty;

    public int EnteredByUserId { get; set; }

    public string TechnicianName { get; set; } = string.Empty;

    public DateTime ResultDate { get; set; }

    public string PatientName { get; set; } = string.Empty;

    public string DoctorName { get; set; } = string.Empty;

    public string TestName { get; set; } = string.Empty;
}