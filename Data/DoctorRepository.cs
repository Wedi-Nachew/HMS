using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class DoctorRepository
{
    private const string SelectQuery = """
        SELECT
            d.DoctorId,
            d.FullName,
            d.Gender,
            d.Specialization,
            d.Phone,
            d.Email,
            d.DepartmentId,
            dep.Name as DepartmentName
        FROM Doctors d
        INNER JOIN Departments dep
            ON d.DepartmentId = dep.DepartmentId
        """;

    public List<Doctor> GetAll(AppUser? actingUser = null)
        => GetAllAsync(actingUser).GetAwaiter().GetResult();

    public Task<List<Doctor>> GetAllAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireClinicalAccess(actingUser);
        return ExecuteQueryAsync($"{SelectQuery} ORDER BY d.FullName;", null, null, cancellationToken);
    }

    public List<Doctor> Search(
        string keyword,
        int? departmentId = null,
        AppUser? actingUser = null)
        => SearchAsync(keyword, departmentId, actingUser).GetAwaiter().GetResult();

    public Task<List<Doctor>> SearchAsync(
        string keyword,
        int? departmentId = null,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireClinicalAccess(actingUser);

        if (string.IsNullOrWhiteSpace(keyword) && !departmentId.HasValue)
        {
            return GetAllAsync(actingUser, cancellationToken);
        }

        List<string> filters = [];
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            filters.Add("""
                (d.FullName LIKE @keyword COLLATE NOCASE
                 OR d.Gender LIKE @keyword COLLATE NOCASE
                 OR d.Specialization LIKE @keyword COLLATE NOCASE
                 OR d.Phone LIKE @keyword COLLATE NOCASE
                 OR COALESCE(d.Email, '') LIKE @keyword COLLATE NOCASE
                 OR dep.Name LIKE @keyword COLLATE NOCASE)
                """);
        }

        if (departmentId.HasValue)
        {
            filters.Add("d.DepartmentId = @departmentId");
        }

        string sql = SelectQuery + "\nWHERE " + string.Join(" AND ", filters) + "\nORDER BY d.FullName;";

        return ExecuteQueryAsync(
            sql,
            string.IsNullOrWhiteSpace(keyword) ? null : keyword,
            departmentId,
            cancellationToken
        );
    }

    private static async Task<List<Doctor>> ExecuteQueryAsync(
        string sql,
        string? keyword,
        int? departmentId,
        CancellationToken cancellationToken)
    {
        List<Doctor> doctors = [];

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        if (keyword is not null)
        {
            command.Parameters.AddWithValue("@keyword", $"%{keyword.Trim()}%");
        }

        if (departmentId.HasValue)
        {
            command.Parameters.AddWithValue("@departmentId", departmentId.Value);
        }

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            doctors.Add(new Doctor
            {
                DoctorId = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Gender = reader.GetString(2),
                Specialization = reader.GetString(3),
                Phone = reader.GetString(4),
                Email = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                DepartmentId = reader.GetInt32(6),
                DepartmentName = reader.GetString(7)
            });
        }

        return doctors;
    }

    public void Add(Doctor doctor, AppUser? actingUser = null)
        => AddAsync(doctor, actingUser).GetAwaiter().GetResult();

    public async Task AddAsync(
        Doctor doctor,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Doctors
                (FullName, Gender, Specialization, Phone, Email, DepartmentId)
            VALUES
                (@name, @gender, @specialization, @phone, @email, @departmentId)
            RETURNING DoctorId;
            """;

        AddParameters(command, doctor);
        doctor.DoctorId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "DoctorCreated",
            "Doctor",
            doctor.DoctorId,
            $"Added doctor '{doctor.FullName.Trim()}'.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Update(Doctor doctor, AppUser? actingUser = null)
        => UpdateAsync(doctor, actingUser).GetAwaiter().GetResult();

    public async Task UpdateAsync(
        Doctor doctor,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Doctors
            SET
                FullName = @name,
                Gender = @gender,
                Specialization = @specialization,
                Phone = @phone,
                Email = @email,
                DepartmentId = @departmentId
            WHERE DoctorId = @doctorId;
            """;

        AddParameters(command, doctor);
        command.Parameters.AddWithValue("@doctorId", doctor.DoctorId);

        int affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affectedRows == 0)
        {
            throw new InvalidOperationException("The selected doctor could not be found.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "DoctorUpdated",
            "Doctor",
            doctor.DoctorId,
            $"Updated doctor '{doctor.FullName.Trim()}'.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Delete(int doctorId, AppUser? actingUser = null)
        => DeleteAsync(doctorId, actingUser).GetAwaiter().GetResult();

    public async Task DeleteAsync(
        int doctorId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            DELETE FROM Doctors
            WHERE DoctorId = @doctorId;
            """;

        command.Parameters.AddWithValue("@doctorId", doctorId);

        int affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affectedRows == 0)
        {
            throw new InvalidOperationException(
                "The selected doctor could not be found."
            );
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "DoctorDeleted",
            "Doctor",
            doctorId,
            "Deleted doctor record.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    private static void AddParameters(SqliteCommand command, Doctor doctor)
    {
        command.Parameters.AddWithValue("@name", doctor.FullName.Trim());
        command.Parameters.AddWithValue("@gender", doctor.Gender);
        command.Parameters.AddWithValue("@specialization", doctor.Specialization.Trim());
        command.Parameters.AddWithValue("@phone", doctor.Phone.Trim());

        object emailValue = string.IsNullOrWhiteSpace(doctor.Email)
            ? DBNull.Value
            : doctor.Email.Trim();

        command.Parameters.AddWithValue("@email", emailValue);
        command.Parameters.AddWithValue("@departmentId", doctor.DepartmentId);
    }
}
