namespace HMS.Models;

public static class BillStatuses
{
    public const string Unpaid = "Unpaid";
    public const string PartiallyPaid = "Partially Paid";
    public const string Paid = "Paid";
    public const string Voided = "Voided";

    public static readonly string[] All =
    [
        Unpaid,
        PartiallyPaid,
        Paid
    ];

    public static readonly string[] FilterAll =
    [
        Unpaid,
        PartiallyPaid,
        Paid,
        Voided
    ];
}

public static class AppointmentStatuses
{
    public const string Scheduled = "Scheduled";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Scheduled,
        Completed,
        Cancelled
    ];

    public static bool IsValid(string? status) =>
        status != null && All.Contains(status, StringComparer.Ordinal);
}

public static class LabOrderStatuses
{
    public const string Pending = "Pending";
    public const string InProgress = "In Progress";
    public const string Completed = "Completed";

    public static readonly string[] All =
    [
        Pending,
        InProgress,
        Completed
    ];

    public static bool IsValid(string? status) =>
        status != null && All.Contains(status, StringComparer.Ordinal);
}

public static class PrescriptionStatuses
{
    public const string Pending = "Pending";
    public const string Dispensed = "Dispensed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Pending,
        Dispensed,
        Cancelled
    ];

    public static bool IsValid(string? status) =>
        status != null && All.Contains(status, StringComparer.Ordinal);
}

public static class AdmissionStatuses
{
    public const string Admitted = "Admitted";
    public const string Discharged = "Discharged";

    public static readonly string[] All =
    [
        Admitted,
        Discharged
    ];

    public static bool IsValid(string? status) =>
        status != null && All.Contains(status, StringComparer.Ordinal);
}

public static class PaymentEntryTypes
{
    public const string Payment = "Payment";
    public const string Refund = "Refund";

    public static readonly string[] All =
    [
        Payment,
        Refund
    ];
}

public static class PaymentStatuses
{
    public const string Active = "Active";
    public const string Voided = "Voided";
    public const string Refund = "Refund";
}
