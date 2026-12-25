namespace HMS.Models;

public class Bill
{
    public int BillId { get; set; }

    public int PatientId { get; set; }

    public string PatientName { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public decimal TotalAmount { get; set; }

    public decimal TotalPaid { get; set; }

    public decimal Balance => IsVoided
        ? 0m
        : Services.BillingRules.Balance(TotalAmount, TotalPaid);

    public bool IsSettled => IsVoided || Balance <= 0;

    public DateTime BillDate { get; set; }

    public string Status { get; set; } = BillStatuses.Unpaid;

    public bool IsVoided { get; set; }

    public DateTime? VoidedAt { get; set; }

    public int? VoidedByUserId { get; set; }

    public string VoidReason { get; set; } = string.Empty;

    public int? CreatedByUserId { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int? ModifiedByUserId { get; set; }

    public DateTime? ModifiedAt { get; set; }
}
