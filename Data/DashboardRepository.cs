using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class DashboardRepository
{
    public DashboardData GetDashboardData(AppUser? actingUser = null)
        => GetDashboardDataAsync(actingUser).GetAwaiter().GetResult();

    public async Task<DashboardData> GetDashboardDataAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireAdministrator(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        DashboardData data = new();
        DateTime now = DateTime.Now;

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT
                (SELECT COUNT(*) FROM Patients),

                (SELECT COUNT(*) FROM Doctors),

                (SELECT COUNT(*) FROM Departments),

                (
                    SELECT COUNT(*)
                    FROM Appointments
                    WHERE AppointmentDate >= $todayStart
                      AND AppointmentDate < $tomorrowStart
                ),

                (
                    SELECT COUNT(*)
                    FROM Admissions
                    WHERE Status = '{AdmissionStatuses.Admitted}'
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
                )
            """;

        command.Parameters.AddWithValue(
            "$todayStart",
            DateHelper.ToTimestampString(now.Date)
        );

        command.Parameters.AddWithValue(
            "$tomorrowStart",
            DateHelper.ToTimestampString(now.Date.AddDays(1))
        );

        using (SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                data.TotalPatients = Convert.ToInt32(reader.GetValue(0));
                data.TotalDoctors = Convert.ToInt32(reader.GetValue(1));
                data.TotalDepartments = Convert.ToInt32(reader.GetValue(2));
                data.TodayAppointments = Convert.ToInt32(reader.GetValue(3));
                data.ActiveAdmissions = Convert.ToInt32(reader.GetValue(4));
                data.OutstandingBalance = Money.FromDatabase(reader.GetValue(5));
            }
        }

        data.UpcomingAppointments = await GetUpcomingAppointmentsAsync(connection, cancellationToken);

        return data;
    }

    private static async Task<List<Appointment>> GetUpcomingAppointmentsAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        List<Appointment> appointments = [];

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT
                a.AppointmentId,
                a.PatientId,
                a.DoctorId,
                a.AppointmentDate,
                a.Reason,
                a.Status,
                p.FullName AS PatientName,
                d.FullName AS DoctorName
            FROM Appointments a
            INNER JOIN Patients p
                ON a.PatientId = p.PatientId
            INNER JOIN Doctors d
                ON a.DoctorId = d.DoctorId
            WHERE a.Status = '{AppointmentStatuses.Scheduled}'
              AND a.AppointmentDate >= $now
            ORDER BY a.AppointmentDate ASC
            LIMIT 8
            """;

        command.Parameters.AddWithValue("$now", DateHelper.LocalNowString());

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            appointments.Add(new Appointment
            {
                AppointmentId = reader.GetInt32(0),
                PatientId = reader.GetInt32(1),
                DoctorId = reader.GetInt32(2),
                AppointmentDate = DateHelper.Parse(reader.GetString(3)),
                Reason = reader.GetString(4),
                Status = reader.GetString(5),
                PatientName = reader.GetString(6),
                DoctorName = reader.GetString(7)
            });
        }

        return appointments;
    }
}
