namespace HMS.Models;

public class Payment
{
    public int PaymentId { get; set; }

    public int BillId { get; set; }

    public decimal Amount { get; set; }

    public DateTime PaymentDate { get; set; }

    public string PaymentMethod { get; set; } = string.Empty;

    public string EntryType { get; set; } = PaymentEntryTypes.Payment;

    public int? RefundOfPaymentId { get; set; }

    public bool IsVoided { get; set; }

    public DateTime? VoidedAt { get; set; }

    public int? VoidedByUserId { get; set; }

    public string VoidReason { get; set; } = string.Empty;

    public int? CreatedByUserId { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int? ModifiedByUserId { get; set; }

    public DateTime? ModifiedAt { get; set; }

    public string Status => IsVoided
        ? PaymentStatuses.Voided
        : (EntryType == PaymentEntryTypes.Refund
            ? PaymentStatuses.Refund
            : PaymentStatuses.Active);
}
