using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class AdmissionRepository
{
    private const string SelectQuery = """
        SELECT
            a.AdmissionId,
            a.PatientId,
            a.AdmissionDate,
            a.DischargeDate,
            a.Ward,
            a.RoomNumber,
            a.Status,
            p.FullName AS PatientName,
            a.CreatedByUserId,
            a.CreatedAt,
            a.ModifiedByUserId,
            a.ModifiedAt
        FROM Admissions a
        INNER JOIN Patients p ON a.PatientId = p.PatientId
        """;

    public List<Admission> GetAll(AppUser? actingUser = null)
        => GetAllAsync(actingUser).GetAwaiter().GetResult();

    public async Task<List<Admission>> GetAllAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireClinicalAccess(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = SelectQuery + "\n" + $"""
            ORDER BY
                CASE WHEN a.Status = '{AdmissionStatuses.Admitted}' THEN 0 ELSE 1 END,
                a.AdmissionDate DESC
            """;

        return await ExecuteQueryAsync(command, cancellationToken);
    }

    public List<Admission> Search(
        string keyword,
        string? statusFilter = null,
        AppUser? actingUser = null)
        => SearchAsync(keyword, statusFilter, actingUser).GetAwaiter().GetResult();

    public async Task<List<Admission>> SearchAsync(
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
            return await GetAllAsync(actingUser, cancellationToken);
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();

        List<string> filters = [];
        if (hasKeyword)
        {
            filters.Add("""
                (p.FullName LIKE $keyword COLLATE NOCASE
                 OR a.Ward LIKE $keyword COLLATE NOCASE
                 OR a.RoomNumber LIKE $keyword COLLATE NOCASE
                 OR a.Status LIKE $keyword COLLATE NOCASE)
                """);
            command.Parameters.AddWithValue("$keyword", $"%{keyword.Trim()}%");
        }

        if (hasStatus)
        {
            filters.Add("a.Status = $statusFilter");
            command.Parameters.AddWithValue("$statusFilter", statusFilter);
        }

        command.CommandText = SelectQuery + "\nWHERE " + string.Join(" AND ", filters) + "\n" + $"""
            ORDER BY
                CASE WHEN a.Status = '{AdmissionStatuses.Admitted}' THEN 0 ELSE 1 END,
                a.AdmissionDate DESC
            """;

        return await ExecuteQueryAsync(command, cancellationToken);
    }

    private static async Task<List<Admission>> ExecuteQueryAsync(
        SqliteCommand command,
        CancellationToken cancellationToken)
    {
        List<Admission> admissions = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            DateTime? dischargeDate = reader.IsDBNull(3)
                ? null
                : DateHelper.ParseNullable(reader.GetString(3));

            admissions.Add(new Admission
            {
                AdmissionId = reader.GetInt32(0),
                PatientId = reader.GetInt32(1),
                AdmissionDate = DateHelper.Parse(reader.GetString(2)),
                DischargeDate = dischargeDate,
                Ward = reader.GetString(4),
                RoomNumber = reader.GetString(5),
                Status = reader.GetString(6),
                PatientName = reader.GetString(7),
                CreatedByUserId = reader.IsDBNull(8) ? null : reader.GetInt32(8),
                CreatedAt = reader.IsDBNull(9) ? null : DateHelper.ParseNullable(reader.GetString(9)),
                ModifiedByUserId = reader.IsDBNull(10) ? null : reader.GetInt32(10),
                ModifiedAt = reader.IsDBNull(11) ? null : DateHelper.ParseNullable(reader.GetString(11))
            });
        }

        return admissions;
    }

    public void Add(Admission admission, AppUser? actingUser = null)
        => AddAsync(admission, actingUser).GetAwaiter().GetResult();

    public async Task AddAsync(
        Admission admission,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(actingUser);

        ValidateAdmission(admission);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await EnsureNoConflictsAsync(connection, transaction, admission, null, cancellationToken);

        string now = DateHelper.UtcNowString();

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Admissions
            (
                PatientId,
                AdmissionDate,
                DischargeDate,
                Ward,
                RoomNumber,
                Status,
                CreatedByUserId,
                CreatedAt
            )
            VALUES
            (
                $patientId,
                $admissionDate,
                $dischargeDate,
                $ward,
                $roomNumber,
                $status,
                $createdByUserId,
                $createdAt
            )
            RETURNING AdmissionId
            """;

        AddParameters(command, admission);
        command.Parameters.AddWithValue("$createdByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("$createdAt", now);

        admission.AdmissionId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        admission.CreatedByUserId = actor.UserId > 0 ? actor.UserId : null;
        admission.CreatedAt = DateHelper.Parse(now);

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "AdmissionCreated",
            "Admission",
            admission.AdmissionId,
            $"Admitted patient #{admission.PatientId} to {admission.Ward.Trim()} / {admission.RoomNumber.Trim()}.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Update(Admission admission, AppUser? actingUser = null)
        => UpdateAsync(admission, actingUser).GetAwaiter().GetResult();

    public async Task UpdateAsync(
        Admission admission,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(actingUser);

        ValidateAdmission(admission);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await EnsureNoConflictsAsync(
            connection,
            transaction,
            admission,
            admission.AdmissionId,
            cancellationToken
        );

        string now = DateHelper.UtcNowString();

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Admissions
            SET
                PatientId = $patientId,
                AdmissionDate = $admissionDate,
                DischargeDate = $dischargeDate,
                Ward = $ward,
                RoomNumber = $roomNumber,
                Status = $status,
                ModifiedByUserId = $modifiedByUserId,
                ModifiedAt = $modifiedAt
            WHERE AdmissionId = $admissionId
            """;

        AddParameters(command, admission);
        command.Parameters.AddWithValue("$modifiedByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("$modifiedAt", now);
        command.Parameters.AddWithValue("$admissionId", admission.AdmissionId);

        int affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);

        if (affectedRows == 0)
        {
            throw new InvalidOperationException(
                "The admission record could not be found."
            );
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "AdmissionUpdated",
            "Admission",
            admission.AdmissionId,
            $"Updated admission #{admission.AdmissionId} ({admission.Status}).",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Delete(int admissionId, AppUser? actingUser = null)
        => DeleteAsync(admissionId, actingUser).GetAwaiter().GetResult();

    public async Task DeleteAsync(
        int admissionId,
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
            DELETE FROM Admissions
            WHERE AdmissionId = $admissionId
            """;

        command.Parameters.AddWithValue("$admissionId", admissionId);

        int affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);

        if (affectedRows == 0)
        {
            throw new InvalidOperationException(
                "The admission record could not be found."
            );
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "AdmissionDeleted",
            "Admission",
            admissionId,
            "Deleted admission record.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    private static void AddParameters(
        SqliteCommand command,
        Admission admission)
    {
        command.Parameters.AddWithValue("$patientId", admission.PatientId);
        command.Parameters.AddWithValue(
            "$admissionDate",
            DateHelper.ToTimestampString(admission.AdmissionDate)
        );
        command.Parameters.AddWithValue(
            "$dischargeDate",
            admission.DischargeDate.HasValue
                ? DateHelper.ToTimestampString(admission.DischargeDate.Value)
                : DBNull.Value
        );
        command.Parameters.AddWithValue("$ward", admission.Ward.Trim());
        command.Parameters.AddWithValue("$roomNumber", admission.RoomNumber.Trim());
        command.Parameters.AddWithValue("$status", admission.Status);
    }

    private static void ValidateAdmission(Admission admission)
    {
        if (admission.PatientId <= 0)
        {
            throw new InvalidOperationException("Please select a valid patient.");
        }

        if (string.IsNullOrWhiteSpace(admission.Ward))
        {
            throw new InvalidOperationException("Ward is required.");
        }

        if (string.IsNullOrWhiteSpace(admission.RoomNumber))
        {
            throw new InvalidOperationException("Room number is required.");
        }

        if (!AdmissionStatuses.IsValid(admission.Status))
        {
            throw new InvalidOperationException("Please select a valid admission status.");
        }

        if (admission.Status == AdmissionStatuses.Admitted &&
            admission.DischargeDate.HasValue)
        {
            throw new InvalidOperationException(
                "An active admission cannot have a discharge date."
            );
        }

        if (admission.Status == AdmissionStatuses.Discharged &&
            !admission.DischargeDate.HasValue)
        {
            throw new InvalidOperationException(
                "A discharge date is required for discharged patients."
            );
        }

        if (admission.DischargeDate.HasValue &&
            admission.DischargeDate.Value.Date < admission.AdmissionDate.Date)
        {
            throw new InvalidOperationException(
                "The discharge date cannot be earlier than the admission date."
            );
        }
    }

    private static async Task EnsureNoConflictsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Admission admission,
        int? excludeAdmissionId,
        CancellationToken cancellationToken)
    {
        if (admission.Status != AdmissionStatuses.Admitted)
        {
            return;
        }

        using SqliteCommand patientCommand = connection.CreateCommand();
        patientCommand.Transaction = transaction;
        patientCommand.CommandText = $"""
            SELECT COUNT(*)
            FROM Admissions
            WHERE PatientId = $patientId
              AND Status = '{AdmissionStatuses.Admitted}'
            """;

        patientCommand.Parameters.AddWithValue("$patientId", admission.PatientId);

        if (excludeAdmissionId.HasValue)
        {
            patientCommand.CommandText += " AND AdmissionId <> $excludeId";
            patientCommand.Parameters.AddWithValue("$excludeId", excludeAdmissionId.Value);
        }

        long activeAdmissions = Convert.ToInt64(await patientCommand.ExecuteScalarAsync(cancellationToken));

        if (activeAdmissions > 0)
        {
            throw new InvalidOperationException(
                "This patient already has an active admission. " +
                "Discharge the existing admission before creating another one."
            );
        }

        using SqliteCommand roomCommand = connection.CreateCommand();
        roomCommand.Transaction = transaction;
        roomCommand.CommandText = $"""
            SELECT COUNT(*)
            FROM Admissions
            WHERE Ward = $ward COLLATE NOCASE
              AND RoomNumber = $roomNumber COLLATE NOCASE
              AND Status = '{AdmissionStatuses.Admitted}'
            """;

        roomCommand.Parameters.AddWithValue("$ward", admission.Ward.Trim());
        roomCommand.Parameters.AddWithValue("$roomNumber", admission.RoomNumber.Trim());

        if (excludeAdmissionId.HasValue)
        {
            roomCommand.CommandText += " AND AdmissionId <> $excludeId";
            roomCommand.Parameters.AddWithValue("$excludeId", excludeAdmissionId.Value);
        }

        long occupiedRooms = Convert.ToInt64(await roomCommand.ExecuteScalarAsync(cancellationToken));

        if (occupiedRooms > 0)
        {
            throw new InvalidOperationException(
                "This room is currently occupied by another admitted patient."
            );
        }
    }
}
