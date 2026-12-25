using HMS.Models;

namespace HMS.Services;

/// <summary>
/// Shared billing rules so repository writes, reports and tests all
/// agree on how a bill status is derived.
/// </summary>
public static class BillingRules
{
    public static string CalculateStatus(
        decimal totalAmount,
        decimal totalPaid)
    {
        totalAmount = Money.Round(totalAmount);
        totalPaid = Money.Round(totalPaid);

        if (totalPaid <= 0)
        {
            return BillStatuses.Unpaid;
        }

        if (totalPaid >= totalAmount)
        {
            return BillStatuses.Paid;
        }

        return BillStatuses.PartiallyPaid;
    }

    public static decimal Balance(
        decimal totalAmount,
        decimal totalPaid)
    {
        return Money.Round(
            Math.Max(0m, totalAmount - totalPaid)
        );
    }
}
