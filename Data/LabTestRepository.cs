using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

/// <summary>
/// Catalogue of laboratory tests. Doctors pick from this list when
/// ordering tests, and the catalogue price is billed automatically.
/// </summary>
public class LabTestRepository
{
    private const string SelectQuery = """
        SELECT
            LabTestId,
            Name,
            Category,
            Price,
            IsActive
        FROM LabTests
        """;

    public List<LabTest> GetAll(AppUser? actingUser = null)
        => GetAllAsync(actingUser).GetAwaiter().GetResult();

    public Task<List<LabTest>> GetAllAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Doctor,
            UserRoles.LaboratoryTechnician
        );

        return ExecuteQueryAsync($"{SelectQuery} ORDER BY Name", cancellationToken);
    }

    public List<LabTest> GetActive(AppUser? actingUser = null)
        => GetActiveAsync(actingUser).GetAwaiter().GetResult();

    public Task<List<LabTest>> GetActiveAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Doctor,
            UserRoles.LaboratoryTechnician
        );

        return ExecuteQueryAsync($"{SelectQuery} WHERE IsActive = 1 ORDER BY Name", cancellationToken);
    }

    public LabTest? GetByName(string name, AppUser? actingUser = null)
        => GetByNameAsync(name, actingUser).GetAwaiter().GetResult();

    public async Task<LabTest?> GetByNameAsync(
        string name,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireAuthenticated(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"{SelectQuery} WHERE Name = $name COLLATE NOCASE";
        command.Parameters.AddWithValue("$name", name.Trim());

        List<LabTest> results = await ReadLabTestsAsync(command, cancellationToken);
        return results.FirstOrDefault();
    }

    private static async Task<List<LabTest>> ExecuteQueryAsync(
        string sql,
        CancellationToken cancellationToken)
    {
        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        return await ReadLabTestsAsync(command, cancellationToken);
    }

    private static async Task<List<LabTest>> ReadLabTestsAsync(
        SqliteCommand command,
        CancellationToken cancellationToken)
    {
        List<LabTest> tests = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            tests.Add(new LabTest
            {
                LabTestId = reader.GetInt32(0),
                Name = reader.GetString(1),
                Category = reader.GetString(2),
                Price = Money.FromDatabase(reader.GetValue(3)),
                IsActive = reader.GetInt64(4) != 0
            });
        }

        return tests;
    }

    public void Add(LabTest test, AppUser? actingUser = null)
        => AddAsync(test, actingUser).GetAwaiter().GetResult();

    public async Task AddAsync(
        LabTest test,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(actingUser);
        Validate(test);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO LabTests
            (
                Name,
                Category,
                Price,
                IsActive
            )
            VALUES
            (
                $name,
                $category,
                $price,
                $isActive
            )
            RETURNING LabTestId
            """;

        AddParameters(command, test);

        test.LabTestId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "LabTestCreated",
            "LabTest",
            test.LabTestId,
            $"Added laboratory test '{test.Name}' at {test.Price:N2}.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Update(LabTest test, AppUser? actingUser = null)
        => UpdateAsync(test, actingUser).GetAwaiter().GetResult();

    public async Task UpdateAsync(
        LabTest test,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(actingUser);

        if (test.LabTestId <= 0)
        {
            throw new InvalidOperationException("Please select a laboratory test to update.");
        }

        Validate(test);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE LabTests
            SET
                Name = $name,
                Category = $category,
                Price = $price,
                IsActive = $isActive
            WHERE LabTestId = $labTestId
            """;

        AddParameters(command, test);
        command.Parameters.AddWithValue("$labTestId", test.LabTestId);

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException("The laboratory test could not be found.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "LabTestUpdated",
            "LabTest",
            test.LabTestId,
            $"Updated laboratory test '{test.Name}' to {test.Price:N2}.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void SetActive(int labTestId, bool isActive, AppUser? actingUser = null)
        => SetActiveAsync(labTestId, isActive, actingUser).GetAwaiter().GetResult();

    public async Task SetActiveAsync(
        int labTestId,
        bool isActive,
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
            UPDATE LabTests
            SET IsActive = $isActive
            WHERE LabTestId = $labTestId
            """;

        command.Parameters.AddWithValue("$isActive", isActive ? 1 : 0);
        command.Parameters.AddWithValue("$labTestId", labTestId);

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException("The laboratory test could not be found.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            isActive ? "LabTestActivated" : "LabTestDeactivated",
            "LabTest",
            labTestId,
            isActive
                ? "Laboratory test returned to the catalogue."
                : "Laboratory test removed from the catalogue.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    private static void Validate(LabTest test)
    {
        if (string.IsNullOrWhiteSpace(test.Name))
        {
            throw new InvalidOperationException("The laboratory test name is required.");
        }

        if (test.Name.Trim().Length > 150)
        {
            throw new InvalidOperationException("The laboratory test name cannot exceed 150 characters.");
        }

        if (test.Price < 0)
        {
            throw new InvalidOperationException("The test price cannot be negative.");
        }

        test.Price = Money.Round(test.Price);
    }

    private static void AddParameters(
        SqliteCommand command,
        LabTest test)
    {
        command.Parameters.AddWithValue("$name", test.Name.Trim());
        command.Parameters.AddWithValue("$category", test.Category.Trim());
        command.Parameters.AddWithValue("$price", Money.ToDatabase(test.Price));
        command.Parameters.AddWithValue("$isActive", test.IsActive ? 1 : 0);
    }
}
