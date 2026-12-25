using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;
using System.Data;

namespace HMS.Data;

public class ReportsRepository
{
    private static readonly HashSet<string> MoneyColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "Total Amount",
        "Amount Paid",
        "Outstanding Balance",
        "Payment Amount",
        "Total Billed",
        "Total Collected",
        "Payments Collected",
        "Refunds Issued",
        "Voided Amount",
        "Net Cash Collected"
    };

    private static readonly HashSet<string> IntegerColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "Appointment ID",
        "Admission ID",
        "Bill ID",
        "Payment ID",
        "Order ID",
        "Bill Count",
        "Days Outstanding",
        "Active Transactions",
        "Voided Count"
    };

    public ReportSummary GetSummary(
        DateTime startDate,
        DateTime endDate,
        AppUser? actingUser = null)
        => GetSummaryAsync(startDate, endDate, actingUser).GetAwaiter().GetResult();

    public async Task<ReportSummary> GetSummaryAsync(
        DateTime startDate,
        DateTime endDate,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireAdministrator(actingUser);
        ValidateDates(startDate, endDate);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT
                (SELECT COUNT(*) FROM Patients),

                (SELECT COUNT(*) FROM Doctors),

                (
                    SELECT COUNT(*)
                    FROM Appointments
                    WHERE AppointmentDate >= $startDate
                      AND AppointmentDate < $endDate
                ),

                (
                    SELECT COUNT(*)
                    FROM Admissions
                    WHERE Status = '{AdmissionStatuses.Admitted}'
                ),

                (
                    SELECT COALESCE(SUM(TotalAmount), 0)
                    FROM Bills
                    WHERE IsVoided = 0
                      AND BillDate >= $startDate
                      AND BillDate < $endDate
                ),

                (
                    SELECT COALESCE(SUM(
                        CASE
                            WHEN IsVoided = 1 THEN 0
                            WHEN EntryType = 'Refund' THEN -Amount
                            ELSE Amount
                        END
                    ), 0)
                    FROM Payments
                    WHERE PaymentDate >= $startDate
                      AND PaymentDate < $endDate
                ),

                (
                    SELECT COALESCE(
                        SUM(MAX(0, b.TotalAmount - COALESCE(p.TotalPaid, 0))),
                        0
                    )
                    FROM Bills b
                    LEFT JOIN
                    (
                        SELECT
                            BillId,
                            SUM(
                                CASE
                                    WHEN IsVoided = 1 THEN 0
                                    WHEN EntryType = 'Refund' THEN -Amount
                                    ELSE Amount
                                END
                            ) AS TotalPaid
                        FROM Payments
                        GROUP BY BillId
                    ) p ON b.BillId = p.BillId
                    WHERE b.IsVoided = 0
                ),

                (
                    SELECT COALESCE(
                        SUM(MAX(0, b.TotalAmount - COALESCE(p.TotalPaid, 0))),
                        0
                    )
                    FROM Bills b
                    LEFT JOIN
                    (
                        SELECT
                            BillId,
                            SUM(
                                CASE
                                    WHEN IsVoided = 1 THEN 0
                                    WHEN EntryType = 'Refund' THEN -Amount
                                    ELSE Amount
                                END
                            ) AS TotalPaid
                        FROM Payments
                        GROUP BY BillId
                    ) p ON b.BillId = p.BillId
                    WHERE b.IsVoided = 0
                      AND CAST(julianday($endDateOnly) - julianday(substr(b.BillDate, 1, 10)) AS INTEGER) > 90
                ),

                (
                    SELECT AVG((julianday(r.ResultDate) - julianday(l.OrderedAt)) * 24.0)
                    FROM LabOrders l
                    INNER JOIN LabResults r ON l.LabOrderId = r.LabOrderId
                    WHERE l.OrderedAt >= $startDate
                      AND l.OrderedAt < $endDate
                )
            """;

        AddDateParameters(command, startDate, endDate);

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            return new ReportSummary();
        }

        return new ReportSummary
        {
            TotalPatients = Convert.ToInt32(reader.GetValue(0)),
            TotalDoctors = Convert.ToInt32(reader.GetValue(1)),
            AppointmentsInPeriod = Convert.ToInt32(reader.GetValue(2)),
            ActiveAdmissions = Convert.ToInt32(reader.GetValue(3)),
            BilledInPeriod = Money.FromDatabase(reader.GetValue(4)),
            CollectedInPeriod = Money.FromDatabase(reader.GetValue(5)),
            OutstandingBalance = Money.FromDatabase(reader.GetValue(6)),
            Overdue90PlusBalance = Money.FromDatabase(reader.GetValue(7)),
            AverageLabTurnaroundHours = reader.IsDBNull(8)
                ? null
                : Math.Round(Convert.ToDouble(reader.GetValue(8)), 2)
        };
    }

    public DataTable GetReportData(
        string reportType,
        DateTime startDate,
        DateTime endDate,
        AppUser? actingUser = null)
        => GetReportDataAsync(reportType, startDate, endDate, actingUser).GetAwaiter().GetResult();

    public async Task<DataTable> GetReportDataAsync(
        string reportType,
        DateTime startDate,
        DateTime endDate,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireAdministrator(actingUser);
        ValidateDates(startDate, endDate);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = GetReportSql(reportType);

        AddDateParameters(command, startDate, endDate);

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadTypedDataTableAsync(reader, cancellationToken);
    }

    private static string GetReportSql(string reportType) => reportType switch
    {
        ReportTypes.Appointments => """
            SELECT
                a.AppointmentId AS [Appointment ID],
                p.FullName AS [Patient],
                d.FullName AS [Doctor],
                strftime('%d/%m/%Y %H:%M', a.AppointmentDate) AS [Appointment Date],
                a.Reason AS [Reason],
                a.Status AS [Status]
            FROM Appointments a
            INNER JOIN Patients p ON a.PatientId = p.PatientId
            INNER JOIN Doctors d ON a.DoctorId = d.DoctorId
            WHERE a.AppointmentDate >= $startDate
              AND a.AppointmentDate < $endDate
            ORDER BY a.AppointmentDate DESC
            """,

        ReportTypes.Admissions => """
            SELECT
                a.AdmissionId AS [Admission ID],
                p.FullName AS [Patient],
                a.Ward AS [Ward],
                a.RoomNumber AS [Room Number],
                strftime('%d/%m/%Y', a.AdmissionDate) AS [Admission Date],
                COALESCE(strftime('%d/%m/%Y', a.DischargeDate), '') AS [Discharge Date],
                a.Status AS [Status]
            FROM Admissions a
            INNER JOIN Patients p ON a.PatientId = p.PatientId
            WHERE a.AdmissionDate >= $startDate
              AND a.AdmissionDate < $endDate
            ORDER BY a.AdmissionDate DESC
            """,

        ReportTypes.Billing => """
            SELECT
                b.BillId AS [Bill ID],
                p.FullName AS [Patient],
                b.Description AS [Description],
                b.TotalAmount AS [Total Amount],
                COALESCE(SUM(
                    CASE
                        WHEN pay.IsVoided = 1 THEN 0
                        WHEN pay.EntryType = 'Refund' THEN -pay.Amount
                        ELSE pay.Amount
                    END
                ), 0) AS [Amount Paid],
                MAX(0, b.TotalAmount - COALESCE(SUM(
                    CASE
                        WHEN pay.IsVoided = 1 THEN 0
                        WHEN pay.EntryType = 'Refund' THEN -pay.Amount
                        ELSE pay.Amount
                    END
                ), 0)) AS [Outstanding Balance],
                strftime('%d/%m/%Y', b.BillDate) AS [Bill Date],
                b.Status AS [Status]
            FROM Bills b
            INNER JOIN Patients p ON b.PatientId = p.PatientId
            LEFT JOIN Payments pay ON b.BillId = pay.BillId
            WHERE b.IsVoided = 0
              AND b.BillDate >= $startDate
              AND b.BillDate < $endDate
            GROUP BY b.BillId
            ORDER BY b.BillDate DESC
            """,

        ReportTypes.Payments => """
            SELECT
                pay.PaymentId AS [Payment ID],
                pay.BillId AS [Bill ID],
                p.FullName AS [Patient],
                b.Description AS [Bill Description],
                pay.EntryType AS [Type],
                pay.Amount AS [Payment Amount],
                strftime('%d/%m/%Y %H:%M', pay.PaymentDate) AS [Payment Date],
                pay.PaymentMethod AS [Payment Method],
                CASE WHEN pay.IsVoided = 1 THEN 'Voided' ELSE 'Active' END AS [Status]
            FROM Payments pay
            INNER JOIN Bills b ON pay.BillId = b.BillId
            INNER JOIN Patients p ON b.PatientId = p.PatientId
            WHERE pay.PaymentDate >= $startDate
              AND pay.PaymentDate < $endDate
            ORDER BY pay.PaymentDate DESC, pay.PaymentId DESC
            """,

        ReportTypes.AgingReceivables => """
            WITH BillBalances AS (
                SELECT
                    b.BillId,
                    p.FullName AS PatientName,
                    b.Description,
                    b.BillDate,
                    b.TotalAmount,
                    COALESCE(SUM(
                        CASE
                            WHEN pay.IsVoided = 1 THEN 0
                            WHEN pay.EntryType = 'Refund' THEN -pay.Amount
                            ELSE pay.Amount
                        END
                    ), 0) AS AmountPaid,
                    MAX(0, CAST(julianday($endDateOnly) - julianday(substr(b.BillDate, 1, 10)) AS INTEGER)) AS DaysOutstanding,
                    b.Status
                FROM Bills b
                INNER JOIN Patients p ON b.PatientId = p.PatientId
                LEFT JOIN Payments pay ON b.BillId = pay.BillId
                WHERE b.IsVoided = 0
                  AND b.BillDate < $endDate
                GROUP BY b.BillId
            )
            SELECT
                BillId AS [Bill ID],
                PatientName AS [Patient],
                Description AS [Description],
                strftime('%d/%m/%Y', BillDate) AS [Bill Date],
                DaysOutstanding AS [Days Outstanding],
                CASE
                    WHEN DaysOutstanding <= 30 THEN '0-30 Days'
                    WHEN DaysOutstanding <= 60 THEN '31-60 Days'
                    WHEN DaysOutstanding <= 90 THEN '61-90 Days'
                    ELSE '90+ Days'
                END AS [Aging Bucket],
                TotalAmount AS [Total Amount],
                AmountPaid AS [Amount Paid],
                (TotalAmount - AmountPaid) AS [Outstanding Balance],
                Status AS [Status]
            FROM BillBalances
            WHERE TotalAmount > AmountPaid
            ORDER BY DaysOutstanding DESC, BillId DESC
            """,

        ReportTypes.RevenueByDepartment => """
            WITH BillAttribution AS (
                SELECT
                    b.BillId,
                    b.TotalAmount,
                    COALESCE(depLab.Name, depRx.Name, 'General / Direct Billing') AS DepartmentName
                FROM Bills b
                LEFT JOIN LabOrders lo ON lo.BillId = b.BillId
                LEFT JOIN Doctors dLab ON lo.DoctorId = dLab.DoctorId
                LEFT JOIN Departments depLab ON dLab.DepartmentId = depLab.DepartmentId
                LEFT JOIN Prescriptions pr ON pr.BillId = b.BillId
                LEFT JOIN Doctors dRx ON pr.DoctorId = dRx.DoctorId
                LEFT JOIN Departments depRx ON dRx.DepartmentId = depRx.DepartmentId
                WHERE b.IsVoided = 0
                  AND b.BillDate >= $startDate
                  AND b.BillDate < $endDate
            ),
            PaidByBill AS (
                SELECT
                    BillId,
                    SUM(
                        CASE
                            WHEN IsVoided = 1 THEN 0
                            WHEN EntryType = 'Refund' THEN -Amount
                            ELSE Amount
                        END
                    ) AS NetPaid
                FROM Payments
                GROUP BY BillId
            )
            SELECT
                ba.DepartmentName AS [Department],
                COUNT(*) AS [Bill Count],
                COALESCE(SUM(ba.TotalAmount), 0) AS [Total Billed],
                COALESCE(SUM(COALESCE(pb.NetPaid, 0)), 0) AS [Total Collected],
                COALESCE(SUM(MAX(0, ba.TotalAmount - COALESCE(pb.NetPaid, 0))), 0) AS [Outstanding Balance]
            FROM BillAttribution ba
            LEFT JOIN PaidByBill pb ON ba.BillId = pb.BillId
            GROUP BY ba.DepartmentName
            ORDER BY [Total Billed] DESC, ba.DepartmentName ASC
            """,

        ReportTypes.RevenueByDoctor => """
            WITH BillAttribution AS (
                SELECT
                    b.BillId,
                    b.TotalAmount,
                    COALESCE(dLab.FullName, dRx.FullName, 'Direct / Unassigned') AS DoctorName,
                    COALESCE(depLab.Name, depRx.Name, 'General / Direct Billing') AS DepartmentName
                FROM Bills b
                LEFT JOIN LabOrders lo ON lo.BillId = b.BillId
                LEFT JOIN Doctors dLab ON lo.DoctorId = dLab.DoctorId
                LEFT JOIN Departments depLab ON dLab.DepartmentId = depLab.DepartmentId
                LEFT JOIN Prescriptions pr ON pr.BillId = b.BillId
                LEFT JOIN Doctors dRx ON pr.DoctorId = dRx.DoctorId
                LEFT JOIN Departments depRx ON dRx.DepartmentId = depRx.DepartmentId
                WHERE b.IsVoided = 0
                  AND b.BillDate >= $startDate
                  AND b.BillDate < $endDate
            ),
            PaidByBill AS (
                SELECT
                    BillId,
                    SUM(
                        CASE
                            WHEN IsVoided = 1 THEN 0
                            WHEN EntryType = 'Refund' THEN -Amount
                            ELSE Amount
                        END
                    ) AS NetPaid
                FROM Payments
                GROUP BY BillId
            )
            SELECT
                ba.DoctorName AS [Doctor],
                ba.DepartmentName AS [Department],
                COUNT(*) AS [Bill Count],
                COALESCE(SUM(ba.TotalAmount), 0) AS [Total Billed],
                COALESCE(SUM(COALESCE(pb.NetPaid, 0)), 0) AS [Total Collected],
                COALESCE(SUM(MAX(0, ba.TotalAmount - COALESCE(pb.NetPaid, 0))), 0) AS [Outstanding Balance]
            FROM BillAttribution ba
            LEFT JOIN PaidByBill pb ON ba.BillId = pb.BillId
            GROUP BY ba.DoctorName, ba.DepartmentName
            ORDER BY [Total Billed] DESC, ba.DoctorName ASC
            """,

        ReportTypes.DailyCashReconciliation => """
            SELECT
                substr(pay.PaymentDate, 1, 10) AS [Date],
                pay.PaymentMethod AS [Payment Method],
                SUM(CASE WHEN pay.IsVoided = 0 THEN 1 ELSE 0 END) AS [Active Transactions],
                COALESCE(SUM(CASE WHEN pay.IsVoided = 0 AND pay.EntryType = 'Payment' THEN pay.Amount ELSE 0 END), 0) AS [Payments Collected],
                COALESCE(SUM(CASE WHEN pay.IsVoided = 0 AND pay.EntryType = 'Refund' THEN pay.Amount ELSE 0 END), 0) AS [Refunds Issued],
                SUM(CASE WHEN pay.IsVoided = 1 THEN 1 ELSE 0 END) AS [Voided Count],
                COALESCE(SUM(CASE WHEN pay.IsVoided = 1 THEN pay.Amount ELSE 0 END), 0) AS [Voided Amount],
                COALESCE(SUM(
                    CASE
                        WHEN pay.IsVoided = 1 THEN 0
                        WHEN pay.EntryType = 'Refund' THEN -pay.Amount
                        ELSE pay.Amount
                    END
                ), 0) AS [Net Cash Collected]
            FROM Payments pay
            WHERE pay.PaymentDate >= $startDate
              AND pay.PaymentDate < $endDate
            GROUP BY substr(pay.PaymentDate, 1, 10), pay.PaymentMethod
            ORDER BY [Date] DESC, pay.PaymentMethod ASC
            """,

        ReportTypes.LabTurnaroundTime => """
            SELECT
                l.LabOrderId AS [Order ID],
                p.FullName AS [Patient],
                d.FullName AS [Doctor],
                l.TestName AS [Test Name],
                strftime('%d/%m/%Y %H:%M', l.OrderedAt) AS [Ordered At],
                COALESCE(strftime('%d/%m/%Y %H:%M', r.ResultDate), '') AS [Completed At],
                CASE
                    WHEN r.ResultDate IS NOT NULL
                    THEN ROUND((julianday(r.ResultDate) - julianday(l.OrderedAt)) * 24.0, 2)
                    ELSE NULL
                END AS [Turnaround (Hours)],
                l.Status AS [Status]
            FROM LabOrders l
            INNER JOIN Patients p ON l.PatientId = p.PatientId
            INNER JOIN Doctors d ON l.DoctorId = d.DoctorId
            LEFT JOIN LabResults r ON l.LabOrderId = r.LabOrderId
            WHERE l.OrderedAt >= $startDate
              AND l.OrderedAt < $endDate
            ORDER BY l.OrderedAt DESC
            """,

        _ => throw new ArgumentException(
            "The selected report type is not supported.",
            nameof(reportType)
        )
    };

    private static async Task<DataTable> ReadTypedDataTableAsync(
        SqliteDataReader reader,
        CancellationToken cancellationToken)
    {
        DataTable table = new();
        int fieldCount = reader.FieldCount;
        bool[] isMoney = new bool[fieldCount];
        bool[] isInt = new bool[fieldCount];
        bool[] isDouble = new bool[fieldCount];

        for (int i = 0; i < fieldCount; i++)
        {
            string name = reader.GetName(i);
            if (MoneyColumns.Contains(name))
            {
                isMoney[i] = true;
                table.Columns.Add(name, typeof(decimal));
            }
            else if (IntegerColumns.Contains(name))
            {
                isInt[i] = true;
                table.Columns.Add(name, typeof(long));
            }
            else if (name.Equals("Turnaround (Hours)", StringComparison.OrdinalIgnoreCase))
            {
                isDouble[i] = true;
                DataColumn col = table.Columns.Add(name, typeof(double));
                col.AllowDBNull = true;
            }
            else
            {
                table.Columns.Add(name, typeof(string));
            }
        }

        while (await reader.ReadAsync(cancellationToken))
        {
            object[] values = new object[fieldCount];
            for (int i = 0; i < fieldCount; i++)
            {
                if (await reader.IsDBNullAsync(i, cancellationToken))
                {
                    values[i] = DBNull.Value;
                }
                else if (isMoney[i])
                {
                    values[i] = Money.FromDatabase(reader.GetValue(i));
                }
                else if (isInt[i])
                {
                    values[i] = Convert.ToInt64(reader.GetValue(i));
                }
                else if (isDouble[i])
                {
                    values[i] = Math.Round(Convert.ToDouble(reader.GetValue(i)), 2);
                }
                else
                {
                    values[i] = Convert.ToString(reader.GetValue(i)) ?? string.Empty;
                }
            }

            table.Rows.Add(values);
        }

        return table;
    }

    private static void AddDateParameters(
        SqliteCommand command,
        DateTime startDate,
        DateTime endDate)
    {
        command.Parameters.AddWithValue(
            "$startDate",
            DateHelper.ToTimestampString(startDate.Date)
        );

        // Exclusive upper bound includes the entire selected end date.
        command.Parameters.AddWithValue(
            "$endDate",
            DateHelper.ToTimestampString(endDate.Date.AddDays(1))
        );

        command.Parameters.AddWithValue(
            "$endDateOnly",
            DateHelper.ToDateOnlyString(endDate.Date)
        );
    }

    private static void ValidateDates(DateTime startDate, DateTime endDate)
    {
        if (startDate.Date > endDate.Date)
        {
            throw new ArgumentException(
                "The starting date cannot be later than the ending date."
            );
        }
    }
}
