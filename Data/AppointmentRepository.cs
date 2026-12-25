using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class AppointmentRepository
{
    private const string SelectQuery = """
        SELECT
            a.AppointmentId,
            a.PatientId,
            a.DoctorId,
            a.AppointmentDate,
            a.Reason,
            a.Status,
            p.FullName AS PatientName,
            d.FullName AS DoctorName,
            a.CreatedByUserId,
            a.CreatedAt,
            a.ModifiedByUserId,
            a.ModifiedAt
        FROM Appointments a
        INNER JOIN Patients p
            ON a.PatientId = p.PatientId
        INNER JOIN Doctors d
            ON a.DoctorId = d.DoctorId
        """;

    public List<Appointment> GetAll(AppUser? actingUser = null)
        => GetAllAsync(actingUser).GetAwaiter().GetResult();

    public Task<List<Appointment>> GetAllAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireClinicalAccess(actingUser);
        return ExecuteQueryAsync(SelectQuery + " ORDER BY a.AppointmentDate DESC;", null, null, cancellationToken);
    }

    public List<Appointment> Search(
        string keyword,
        string? statusFilter = null,
        AppUser? actingUser = null)
        => SearchAsync(keyword, statusFilter, actingUser).GetAwaiter().GetResult();

    public Task<List<Appointment>> SearchAsync(
        string keyword,
        string? statusFilter = null,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireClinicalAccess(actingUser);

        bool hasKeyword = !string.IsNullOrWhiteSpace(keyword);
        bool hasStatus = !string.IsNullOrWhiteSpace(statusFilter) &&
                         !string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase);

        if (!hasKeyword && !hasStatus)
        {
            return GetAllAsync(actingUser, cancellationToken);
        }

        List<string> filters = [];
        if (hasKeyword)
        {
            filters.Add("""
                (p.FullName LIKE $keyword COLLATE NOCASE
                 OR d.FullName LIKE $keyword COLLATE NOCASE
                 OR a.Reason LIKE $keyword COLLATE NOCASE
                 OR a.Status LIKE $keyword COLLATE NOCASE)
                """);
        }

        if (hasStatus)
        {
            filters.Add("a.Status = $statusFilter");
        }

        string sql = SelectQuery + "\nWHERE " + string.Join(" AND ", filters) + "\nORDER BY a.AppointmentDate DESC;";

        return ExecuteQueryAsync(
            sql,
            hasKeyword ? keyword : null,
            hasStatus ? statusFilter : null,
            cancellationToken
        );
    }

    private static async Task<List<Appointment>> ExecuteQueryAsync(
        string sql,
        string? keyword,
        string? statusFilter,
        CancellationToken cancellationToken)
    {
        List<Appointment> appointments = [];

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        if (keyword is not null)
        {
            command.Parameters.AddWithValue("$keyword", $"%{keyword.Trim()}%");
        }

        if (statusFilter is not null)
        {
            command.Parameters.AddWithValue("$statusFilter", statusFilter);
        }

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
                DoctorName = reader.GetString(7),
                CreatedByUserId = reader.IsDBNull(8) ? null : reader.GetInt32(8),
                CreatedAt = reader.IsDBNull(9) ? null : DateHelper.ParseNullable(reader.GetString(9)),
                ModifiedByUserId = reader.IsDBNull(10) ? null : reader.GetInt32(10),
                ModifiedAt = reader.IsDBNull(11) ? null : DateHelper.ParseNullable(reader.GetString(11))
            });
        }

        return appointments;
    }

    public void Add(Appointment appointment, AppUser? actingUser = null)
        => AddAsync(appointment, actingUser).GetAwaiter().GetResult();

    public async Task AddAsync(
        Appointment appointment,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(actingUser);

        if (!AppointmentStatuses.IsValid(appointment.Status))
        {
            throw new InvalidOperationException("Please select a valid appointment status.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        string now = DateHelper.UtcNowString();

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Appointments
                (PatientId, DoctorId, AppointmentDate, Reason, Status, CreatedByUserId, CreatedAt)
            VALUES
                ($patientId, $doctorId, $appointmentDate, $reason, $status, $createdByUserId, $createdAt)
            RETURNING AppointmentId;
            """;

        AddParameters(command, appointment);
        command.Parameters.AddWithValue("$createdByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("$createdAt", now);

        appointment.AppointmentId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        appointment.CreatedByUserId = actor.UserId > 0 ? actor.UserId : null;
        appointment.CreatedAt = DateHelper.Parse(now);

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "AppointmentCreated",
            "Appointment",
            appointment.AppointmentId,
            $"Scheduled appointment for patient #{appointment.PatientId} with doctor #{appointment.DoctorId}.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Update(Appointment appointment, AppUser? actingUser = null)
        => UpdateAsync(appointment, actingUser).GetAwaiter().GetResult();

    public async Task UpdateAsync(
        Appointment appointment,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(actingUser);

        if (!AppointmentStatuses.IsValid(appointment.Status))
        {
            throw new InvalidOperationException("Please select a valid appointment status.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        string now = DateHelper.UtcNowString();

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Appointments
            SET
                PatientId = $patientId,
                DoctorId = $doctorId,
                AppointmentDate = $appointmentDate,
                Reason = $reason,
                Status = $status,
                ModifiedByUserId = $modifiedByUserId,
                ModifiedAt = $modifiedAt
            WHERE AppointmentId = $appointmentId;
            """;

        AddParameters(command, appointment);
        command.Parameters.AddWithValue("$modifiedByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("$modifiedAt", now);
        command.Parameters.AddWithValue("$appointmentId", appointment.AppointmentId);

        int affected = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affected == 0)
        {
            throw new InvalidOperationException("The selected appointment could not be found.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "AppointmentUpdated",
            "Appointment",
            appointment.AppointmentId,
            $"Updated appointment #{appointment.AppointmentId} ({appointment.Status}).",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Delete(int appointmentId, AppUser? actingUser = null)
        => DeleteAsync(appointmentId, actingUser).GetAwaiter().GetResult();

    public async Task DeleteAsync(
        int appointmentId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            DELETE FROM Appointments
            WHERE AppointmentId = $appointmentId;
            """;

        command.Parameters.AddWithValue("$appointmentId", appointmentId);

        int affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);

        if (affectedRows == 0)
        {
            throw new InvalidOperationException(
                "The selected appointment could not be found."
            );
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "AppointmentDeleted",
            "Appointment",
            appointmentId,
            "Deleted appointment record.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    private static void AddParameters(
        SqliteCommand command,
        Appointment appointment)
    {
        command.Parameters.AddWithValue("$patientId", appointment.PatientId);
        command.Parameters.AddWithValue("$doctorId", appointment.DoctorId);
        command.Parameters.AddWithValue(
            "$appointmentDate",
            DateHelper.ToTimestampString(appointment.AppointmentDate)
        );
        command.Parameters.AddWithValue("$reason", appointment.Reason.Trim());
        command.Parameters.AddWithValue("$status", appointment.Status);
    }
}
