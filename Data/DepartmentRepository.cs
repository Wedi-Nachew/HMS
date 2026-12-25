using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class DepartmentRepository
{
    public List<Department> GetAll(AppUser? actingUser = null)
        => GetAllAsync(actingUser).GetAwaiter().GetResult();

    public async Task<List<Department>> GetAllAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireAuthenticated(actingUser);

        List<Department> departments = [];

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT DepartmentId, Name, Description
            FROM Departments
            ORDER BY Name;
            """;

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            departments.Add(new Department
            {
                DepartmentId = reader.GetInt32(0),
                Name = reader.GetString(1),
                Description = reader.IsDBNull(2) ? string.Empty : reader.GetString(2)
            });
        }

        return departments;
    }

    public List<Department> Search(string keyword, AppUser? actingUser = null)
        => SearchAsync(keyword, actingUser).GetAwaiter().GetResult();

    public async Task<List<Department>> SearchAsync(
        string keyword,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireAuthenticated(actingUser);

        if (string.IsNullOrWhiteSpace(keyword))
        {
            return await GetAllAsync(actingUser, cancellationToken);
        }

        List<Department> departments = [];

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT DepartmentId, Name, Description
            FROM Departments
            WHERE Name LIKE @keyword COLLATE NOCASE
               OR COALESCE(Description, '') LIKE @keyword COLLATE NOCASE
            ORDER BY Name;
            """;
        command.Parameters.AddWithValue("@keyword", $"%{keyword.Trim()}%");

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            departments.Add(new Department
            {
                DepartmentId = reader.GetInt32(0),
                Name = reader.GetString(1),
                Description = reader.IsDBNull(2) ? string.Empty : reader.GetString(2)
            });
        }

        return departments;
    }

    public void Add(Department department, AppUser? actingUser = null)
        => AddAsync(department, actingUser).GetAwaiter().GetResult();

    public async Task AddAsync(
        Department department,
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
            INSERT INTO Departments (Name, Description)
            VALUES (@name, @description)
            RETURNING DepartmentId;
            """;

        command.Parameters.AddWithValue("@name", department.Name.Trim());
        command.Parameters.AddWithValue(
            "@description",
            string.IsNullOrWhiteSpace(department.Description)
                ? DBNull.Value
                : department.Description.Trim()
        );

        department.DepartmentId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "DepartmentCreated",
            "Department",
            department.DepartmentId,
            $"Created department '{department.Name.Trim()}'.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Update(Department department, AppUser? actingUser = null)
        => UpdateAsync(department, actingUser).GetAwaiter().GetResult();

    public async Task UpdateAsync(
        Department department,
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
            UPDATE Departments
            SET Name = @name,
                Description = @description
            WHERE DepartmentId = @id;
            """;

        command.Parameters.AddWithValue("@name", department.Name.Trim());
        command.Parameters.AddWithValue(
            "@description",
            string.IsNullOrWhiteSpace(department.Description)
                ? DBNull.Value
                : department.Description.Trim()
        );
        command.Parameters.AddWithValue("@id", department.DepartmentId);

        int affected = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affected == 0)
        {
            throw new InvalidOperationException("The department no longer exists.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "DepartmentUpdated",
            "Department",
            department.DepartmentId,
            $"Updated department '{department.Name.Trim()}'.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Delete(int departmentId, AppUser? actingUser = null)
        => DeleteAsync(departmentId, actingUser).GetAwaiter().GetResult();

    public async Task DeleteAsync(
        int departmentId,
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
            DELETE FROM Departments
            WHERE DepartmentId = @id;
            """;

        command.Parameters.AddWithValue("@id", departmentId);

        int affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);

        if (affectedRows == 0)
        {
            throw new InvalidOperationException(
                "The department no longer exists."
            );
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "DepartmentDeleted",
            "Department",
            departmentId,
            "Deleted department.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }
}
