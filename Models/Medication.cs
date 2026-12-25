namespace HMS.Models;

public class Medication
{
    public int MedicationId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public string Unit { get; set; } = "Unit";

    public int StockQuantity { get; set; }

    public int ReorderLevel { get; set; } = 10;

    public decimal UnitPrice { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsLowStock => StockQuantity <= ReorderLevel;

    public decimal StockValue => StockQuantity * UnitPrice;
}
