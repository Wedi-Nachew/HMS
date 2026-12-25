namespace HMS.Models;

public class PrescriptionItem
{
    public int PrescriptionItemId { get; set; }

    public int PrescriptionId { get; set; }

    public string MedicationName { get; set; } = string.Empty;

    public string Dosage { get; set; } = string.Empty;

    public string Frequency { get; set; } = string.Empty;

    public string Duration { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public string Instructions { get; set; } = string.Empty;

    public int DispensedQuantity { get; set; }

    public decimal? UnitPrice { get; set; }

    public decimal LineTotal =>
        (UnitPrice ?? 0) * DispensedQuantity;
}