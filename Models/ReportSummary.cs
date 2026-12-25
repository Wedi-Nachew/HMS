namespace HMS.Models;

public class ReportSummary
{
    public int TotalPatients { get; set; }

    public int TotalDoctors { get; set; }

    public int AppointmentsInPeriod { get; set; }

    public int ActiveAdmissions { get; set; }

    public decimal BilledInPeriod { get; set; }

    public decimal CollectedInPeriod { get; set; }

    public decimal OutstandingBalance { get; set; }

    public decimal Overdue90PlusBalance { get; set; }

    public double? AverageLabTurnaroundHours { get; set; }
}

public static class ReportTypes
{
    public const string Appointments = "Appointments";
    public const string Admissions = "Admissions";
    public const string Billing = "Billing";
    public const string Payments = "Payments";
    public const string AgingReceivables = "Aging Receivables";
    public const string RevenueByDepartment = "Revenue by Department";
    public const string RevenueByDoctor = "Revenue by Doctor";
    public const string DailyCashReconciliation = "Daily Cash Reconciliation";
    public const string LabTurnaroundTime = "Lab Turnaround Time";

    public static readonly string[] All =
    [
        Appointments,
        Admissions,
        Billing,
        Payments,
        AgingReceivables,
        RevenueByDepartment,
        RevenueByDoctor,
        DailyCashReconciliation,
        LabTurnaroundTime
    ];
}
