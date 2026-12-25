using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

/// <summary>
/// Medicine catalogue used by the pharmacy. Stock is reduced when a
/// prescription is dispensed, and low-stock items are highlighted in the
/// inventory screen.
/// </summary>
public class MedicationRepository
{
    private const string SelectQuery = """
        SELECT
            MedicationId,
            Name,
            Category,
            Unit,
            StockQuantity,
            ReorderLevel,
            UnitPrice,
            IsActive
        FROM Medications
        """;

    public List<Medication> GetAll(AppUser? actingUser = null)
        => GetAllAsync(actingUser).GetAwaiter().GetResult();

    public Task<List<Medication>> GetAllAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Pharmacist
        );

        return ExecuteQueryAsync($"{SelectQuery} ORDER BY Name", cancellationToken);
    }

    public List<Medication> GetActive(AppUser? actingUser = null)
        => GetActiveAsync(actingUser).GetAwaiter().GetResult();

    public Task<List<Medication>> GetActiveAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Pharmacist
        );

        return ExecuteQueryAsync($"{SelectQuery} WHERE IsActive = 1 ORDER BY Name", cancellationToken);
    }

    public Medication? GetByName(string name, AppUser? actingUser = null)
        => GetByNameAsync(name, actingUser).GetAwaiter().GetResult();

    public async Task<Medication?> GetByNameAsync(
        string name,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Pharmacist
        );

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"{SelectQuery} WHERE Name = $name COLLATE NOCASE";
        command.Parameters.AddWithValue("$name", name.Trim());

        List<Medication> results = await ReadMedicationsAsync(command, cancellationToken);
        return results.FirstOrDefault();
    }

    private static async Task<List<Medication>> ExecuteQueryAsync(
        string sql,
        CancellationToken cancellationToken)
    {
        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        return await ReadMedicationsAsync(command, cancellationToken);
    }

    private static async Task<List<Medication>> ReadMedicationsAsync(
        SqliteCommand command,
        CancellationToken cancellationToken)
    {
        List<Medication> medications = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            medications.Add(new Medication
            {
                MedicationId = reader.GetInt32(0),
                Name = reader.GetString(1),
                Category = reader.GetString(2),
                Unit = reader.GetString(3),
                StockQuantity = reader.GetInt32(4),
                ReorderLevel = reader.GetInt32(5),
                UnitPrice = Money.FromDatabase(reader.GetValue(6)),
                IsActive = reader.GetInt64(7) != 0
            });
        }

        return medications;
    }

    public void Add(Medication medication, AppUser? actingUser = null)
        => AddAsync(medication, actingUser).GetAwaiter().GetResult();

    public async Task AddAsync(
        Medication medication,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Pharmacist
        );

        Validate(medication);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Medications
            (
                Name,
                Category,
                Unit,
                StockQuantity,
                ReorderLevel,
                UnitPrice,
                IsActive
            )
            VALUES
            (
                $name,
                $category,
                $unit,
                $stockQuantity,
                $reorderLevel,
                $unitPrice,
                $isActive
            )
            RETURNING MedicationId
            """;

        AddParameters(command, medication);

        medication.MedicationId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "MedicationCreated",
            "Medication",
            medication.MedicationId,
            $"Added {medication.Name} to inventory.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Update(Medication medication, AppUser? actingUser = null)
        => UpdateAsync(medication, actingUser).GetAwaiter().GetResult();

    public async Task UpdateAsync(
        Medication medication,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Pharmacist
        );

        if (medication.MedicationId <= 0)
        {
            throw new InvalidOperationException("Please select a medication to update.");
        }

        Validate(medication);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Medications
            SET
                Name = $name,
                Category = $category,
                Unit = $unit,
                StockQuantity = $stockQuantity,
                ReorderLevel = $reorderLevel,
                UnitPrice = $unitPrice,
                IsActive = $isActive
            WHERE MedicationId = $medicationId
            """;

        AddParameters(command, medication);
        command.Parameters.AddWithValue("$medicationId", medication.MedicationId);

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException("The medication could not be found.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "MedicationUpdated",
            "Medication",
            medication.MedicationId,
            $"Updated {medication.Name} (stock {medication.StockQuantity}, price {medication.UnitPrice:N2}).",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void AdjustStock(int medicationId, int quantityChange, AppUser? actingUser = null)
        => AdjustStockAsync(medicationId, quantityChange, actingUser).GetAwaiter().GetResult();

    public async Task AdjustStockAsync(
        int medicationId,
        int quantityChange,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Pharmacist
        );

        if (quantityChange == 0)
        {
            throw new InvalidOperationException("Enter a positive or negative stock adjustment.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Medications
            SET StockQuantity = StockQuantity + $quantityChange
            WHERE MedicationId = $medicationId
              AND StockQuantity + $quantityChange >= 0
            """;

        command.Parameters.AddWithValue("$quantityChange", quantityChange);
        command.Parameters.AddWithValue("$medicationId", medicationId);

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException(
                "The stock adjustment would make the quantity negative, " +
                "or the medication could not be found."
            );
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "MedicationStockAdjusted",
            "Medication",
            medicationId,
            $"Stock adjusted by {quantityChange:+#;-#;0}.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void SetActive(int medicationId, bool isActive, AppUser? actingUser = null)
        => SetActiveAsync(medicationId, isActive, actingUser).GetAwaiter().GetResult();

    public async Task SetActiveAsync(
        int medicationId,
        bool isActive,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Pharmacist
        );

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Medications
            SET IsActive = $isActive
            WHERE MedicationId = $medicationId
            """;

        command.Parameters.AddWithValue("$isActive", isActive ? 1 : 0);
        command.Parameters.AddWithValue("$medicationId", medicationId);

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException("The medication could not be found.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            isActive ? "MedicationActivated" : "MedicationDeactivated",
            "Medication",
            medicationId,
            isActive
                ? "Medication returned to active inventory."
                : "Medication removed from active inventory.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    private static void Validate(Medication medication)
    {
        if (string.IsNullOrWhiteSpace(medication.Name))
        {
            throw new InvalidOperationException("The medication name is required.");
        }

        if (medication.Name.Trim().Length > 150)
        {
            throw new InvalidOperationException("The medication name cannot exceed 150 characters.");
        }

        if (string.IsNullOrWhiteSpace(medication.Unit))
        {
            throw new InvalidOperationException("The dispensing unit is required.");
        }

        if (medication.StockQuantity < 0)
        {
            throw new InvalidOperationException("Stock quantity cannot be negative.");
        }

        if (medication.ReorderLevel < 0)
        {
            throw new InvalidOperationException("The reorder level cannot be negative.");
        }

        if (medication.UnitPrice < 0)
        {
            throw new InvalidOperationException("The unit price cannot be negative.");
        }

        medication.UnitPrice = Money.Round(medication.UnitPrice);
    }

    private static void AddParameters(
        SqliteCommand command,
        Medication medication)
    {
        command.Parameters.AddWithValue("$name", medication.Name.Trim());
        command.Parameters.AddWithValue("$category", medication.Category.Trim());
        command.Parameters.AddWithValue("$unit", medication.Unit.Trim());
        command.Parameters.AddWithValue("$stockQuantity", medication.StockQuantity);
        command.Parameters.AddWithValue("$reorderLevel", medication.ReorderLevel);
        command.Parameters.AddWithValue("$unitPrice", Money.ToDatabase(medication.UnitPrice));
        command.Parameters.AddWithValue("$isActive", medication.IsActive ? 1 : 0);
    }
}
