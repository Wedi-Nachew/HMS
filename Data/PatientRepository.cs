using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class PatientRepository
{
    private const string SelectQuery = """
        SELECT
            PatientId,
            FullName,
            Gender,
            DateOfBirth,
            Phone,
            Address,
            BloodGroup,
            CreatedByUserId,
            CreatedAt,
            ModifiedByUserId,
            ModifiedAt
        FROM Patients
        """;

    public List<Patient> GetAll(AppUser? actingUser = null)
        => GetAllAsync(actingUser).GetAwaiter().GetResult();

    public Task<List<Patient>> GetAllAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireClinicalAccess(actingUser);
        return ExecuteQueryAsync(
            $"{SelectQuery} ORDER BY FullName;",
            keyword: null,
            cancellationToken
        );
    }

    public List<Patient> Search(string keyword, AppUser? actingUser = null)
        => SearchAsync(keyword, actingUser).GetAwaiter().GetResult();

    public Task<List<Patient>> SearchAsync(
        string keyword,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireClinicalAccess(actingUser);

        if (string.IsNullOrWhiteSpace(keyword))
        {
            return GetAllAsync(actingUser, cancellationToken);
        }

        string sql = SelectQuery + "\n" + """
            WHERE FullName LIKE @keyword COLLATE NOCASE
               OR Phone LIKE @keyword COLLATE NOCASE
               OR Address LIKE @keyword COLLATE NOCASE
               OR BloodGroup LIKE @keyword COLLATE NOCASE
               OR Gender LIKE @keyword COLLATE NOCASE
            ORDER BY FullName;
            """;

        return ExecuteQueryAsync(sql, keyword, cancellationToken);
    }

    private static async Task<List<Patient>> ExecuteQueryAsync(
        string sql,
        string? keyword,
        CancellationToken cancellationToken)
    {
        List<Patient> patients = [];

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        if (keyword is not null)
        {
            command.Parameters.AddWithValue("@keyword", $"%{keyword.Trim()}%");
        }

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            patients.Add(new Patient
            {
                PatientId = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Gender = reader.GetString(2),
                DateOfBirth = DateHelper.Parse(reader.GetString(3)),
                Phone = reader.GetString(4),
                Address = reader.GetString(5),
                BloodGroup = reader.IsDBNull(6) ? "Unknown" : reader.GetString(6),
                CreatedByUserId = reader.IsDBNull(7) ? null : reader.GetInt32(7),
                CreatedAt = reader.IsDBNull(8) ? null : DateHelper.ParseNullable(reader.GetString(8)),
                ModifiedByUserId = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                ModifiedAt = reader.IsDBNull(10) ? null : DateHelper.ParseNullable(reader.GetString(10))
            });
        }

        return patients;
    }

    public void Add(Patient patient, AppUser? actingUser = null)
        => AddAsync(patient, actingUser).GetAwaiter().GetResult();

    public async Task AddAsync(
        Patient patient,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        string now = DateHelper.UtcNowString();

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Patients
                (FullName, Gender, DateOfBirth, Phone, Address, BloodGroup, CreatedByUserId, CreatedAt)
            VALUES
                (@name, @gender, @dob, @phone, @address, @bloodGroup, @createdByUserId, @createdAt)
            RETURNING PatientId;
            """;

        AddParameters(command, patient);
        command.Parameters.AddWithValue("@createdByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("@createdAt", now);

        patient.PatientId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        patient.CreatedByUserId = actor.UserId > 0 ? actor.UserId : null;
        patient.CreatedAt = DateHelper.Parse(now);

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "PatientCreated",
            "Patient",
            patient.PatientId,
            $"Registered patient '{patient.FullName.Trim()}'.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Update(Patient patient, AppUser? actingUser = null)
        => UpdateAsync(patient, actingUser).GetAwaiter().GetResult();

    public async Task UpdateAsync(
        Patient patient,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        string now = DateHelper.UtcNowString();

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Patients
            SET
                FullName = @name,
                Gender = @gender,
                DateOfBirth = @dob,
                Phone = @phone,
                Address = @address,
                BloodGroup = @bloodGroup,
                ModifiedByUserId = @modifiedByUserId,
                ModifiedAt = @modifiedAt
            WHERE PatientId = @patientId;
            """;

        AddParameters(command, patient);
        command.Parameters.AddWithValue("@modifiedByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("@modifiedAt", now);
        command.Parameters.AddWithValue("@patientId", patient.PatientId);

        int affected = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affected == 0)
        {
            throw new InvalidOperationException("The selected patient could not be found.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "PatientUpdated",
            "Patient",
            patient.PatientId,
            $"Updated patient '{patient.FullName.Trim()}'.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Delete(int patientId, AppUser? actingUser = null)
        => DeleteAsync(patientId, actingUser).GetAwaiter().GetResult();

    public async Task DeleteAsync(
        int patientId,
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
            DELETE FROM Patients
            WHERE PatientId = @patientId;
            """;

        command.Parameters.AddWithValue("@patientId", patientId);

        int affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);

        if (affectedRows == 0)
        {
            throw new InvalidOperationException(
                "The selected patient could not be found."
            );
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "PatientDeleted",
            "Patient",
            patientId,
            "Deleted patient record.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    private static void AddParameters(
        SqliteCommand command,
        Patient patient)
    {
        command.Parameters.AddWithValue("@name", patient.FullName.Trim());
        command.Parameters.AddWithValue("@gender", patient.Gender);
        command.Parameters.AddWithValue("@dob", DateHelper.ToDateOnlyString(patient.DateOfBirth));
        command.Parameters.AddWithValue("@phone", patient.Phone.Trim());
        command.Parameters.AddWithValue("@address", patient.Address.Trim());
        command.Parameters.AddWithValue("@bloodGroup", patient.BloodGroup);
    }
}
