using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class ReceptionistDashboardRepository
{
    public ReceptionistDashboardData GetDashboardData(AppUser? actingUser = null)
        => GetDashboardDataAsync(actingUser).GetAwaiter().GetResult();

    public async Task<ReceptionistDashboardData> GetDashboardDataAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireClinicalAccess(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        ReceptionistDashboardData data = new();

        DateTime localToday = DateTime.Today;
        DateTime utcToday = DateTime.UtcNow.Date;

        string localStart = DateHelper.ToTimestampString(localToday);
        string localEnd = DateHelper.ToTimestampString(localToday.AddDays(1));
        string utcStart = DateHelper.ToTimestampString(utcToday);
        string utcEnd = DateHelper.ToTimestampString(utcToday.AddDays(1));

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT
                (SELECT COUNT(*) FROM Patients),

                (
                    SELECT COUNT(*)
                    FROM Patients
                    WHERE CreatedAt >= $utcStart
                      AND CreatedAt < $utcEnd
                ),

                (
                    SELECT COUNT(*)
                    FROM Appointments
                    WHERE AppointmentDate >= $localStart
                      AND AppointmentDate < $localEnd
                ),

                (
                    SELECT COUNT(*)
                    FROM Admissions
                    WHERE Status = '{AdmissionStatuses.Admitted}'
                ),

                (
                    SELECT COUNT(*)
                    FROM Bills
                    WHERE IsVoided = 0
                      AND Status IN ('{BillStatuses.Unpaid}', '{BillStatuses.PartiallyPaid}')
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
                    SELECT COALESCE(SUM(
                        CASE
                            WHEN IsVoided = 1 THEN 0
                            WHEN EntryType = 'Refund' THEN -Amount
                            ELSE Amount
                        END
                    ), 0)
                    FROM Payments
                    WHERE PaymentDate >= $localStart
                      AND PaymentDate < $localEnd
                )
            """;

        command.Parameters.AddWithValue("$utcStart", utcStart);
        command.Parameters.AddWithValue("$utcEnd", utcEnd);
        command.Parameters.AddWithValue("$localStart", localStart);
        command.Parameters.AddWithValue("$localEnd", localEnd);

        using (SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                data.TotalPatients = Convert.ToInt32(reader.GetValue(0));
                data.NewPatientsToday = Convert.ToInt32(reader.GetValue(1));
                data.TodayAppointments = Convert.ToInt32(reader.GetValue(2));
                data.ActiveAdmissions = Convert.ToInt32(reader.GetValue(3));
                data.PendingBills = Convert.ToInt32(reader.GetValue(4));
                data.OutstandingBalance = Money.FromDatabase(reader.GetValue(5));
                data.PaymentsToday = Money.FromDatabase(reader.GetValue(6));
            }
        }

        data.TodayAppointmentList = await GetTodayAppointmentsAsync(
            connection, localStart, localEnd, cancellationToken
        );
        data.RecentAdmissions = await GetRecentAdmissionsAsync(connection, cancellationToken);

        return data;
    }

    private static async Task<List<ReceptionistAppointmentItem>> GetTodayAppointmentsAsync(
        SqliteConnection connection,
        string localStart,
        string localEnd,
        CancellationToken cancellationToken)
    {
        List<ReceptionistAppointmentItem> appointments = [];

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                a.AppointmentId,
                p.FullName,
                d.FullName,
                a.AppointmentDate,
                a.Reason,
                a.Status
            FROM Appointments a
            INNER JOIN Patients p
                ON a.PatientId = p.PatientId
            INNER JOIN Doctors d
                ON a.DoctorId = d.DoctorId
            WHERE a.AppointmentDate >= $localStart
              AND a.AppointmentDate < $localEnd
            ORDER BY a.AppointmentDate ASC
            """;

        command.Parameters.AddWithValue("$localStart", localStart);
        command.Parameters.AddWithValue("$localEnd", localEnd);

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            appointments.Add(new ReceptionistAppointmentItem
            {
                AppointmentId = reader.GetInt32(0),
                PatientName = reader.GetString(1),
                DoctorName = reader.GetString(2),
                AppointmentDate = DateHelper.Parse(reader.GetString(3)),
                Reason = reader.GetString(4),
                Status = reader.GetString(5)
            });
        }

        return appointments;
    }

    private static async Task<List<ReceptionistAdmissionItem>> GetRecentAdmissionsAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        List<ReceptionistAdmissionItem> admissions = [];

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                a.AdmissionId,
                p.FullName,
                a.Ward,
                a.RoomNumber,
                a.AdmissionDate,
                a.Status
            FROM Admissions a
            INNER JOIN Patients p
                ON a.PatientId = p.PatientId
            ORDER BY a.AdmissionDate DESC
            LIMIT 8
            """;

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            admissions.Add(new ReceptionistAdmissionItem
            {
                AdmissionId = reader.GetInt32(0),
                PatientName = reader.GetString(1),
                Ward = reader.GetString(2),
                RoomNumber = reader.GetString(3),
                AdmissionDate = DateHelper.Parse(reader.GetString(4)),
                Status = reader.GetString(5)
            });
        }

        return admissions;
    }
}
