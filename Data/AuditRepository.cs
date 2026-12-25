using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

/// <summary>
/// Append-only audit trail for sensitive actions such as payments,
/// bill changes, voiding, refunds and prescription dispensing.
/// </summary>
public static class AuditRepository
{
    public static void Log(
        string action,
        string entityType,
        int? entityId,
        string details = "",
        AppUser? actingUser = null)
    {
        using SqliteConnection connection = Database.GetConnection();
        connection.Open();

        using SqliteTransaction transaction =
            connection.BeginTransaction();

        Log(
            connection,
            transaction,
            action,
            entityType,
            entityId,
            details,
            actingUser
        );

        transaction.Commit();
    }

    public static async Task LogAsync(
        string action,
        string entityType,
        int? entityId,
        string details = "",
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await LogAsync(
            connection,
            transaction,
            action,
            entityType,
            entityId,
            details,
            actingUser,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public static void Log(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string action,
        string entityType,
        int? entityId,
        string details = "",
        AppUser? actingUser = null)
    {
        using SqliteCommand command = BuildCommand(
            connection, transaction, action, entityType, entityId, details, actingUser
        );
        command.ExecuteNonQuery();
    }

    public static async Task LogAsync(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string action,
        string entityType,
        int? entityId,
        string details = "",
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        using SqliteCommand command = BuildCommand(
            connection, transaction, action, entityType, entityId, details, actingUser
        );
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static SqliteCommand BuildCommand(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string action,
        string entityType,
        int? entityId,
        string details,
        AppUser? actingUser)
    {
        AppUser? user = actingUser ?? AppSession.Current;

        SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = """
            INSERT INTO AuditLog
            (
                UserId,
                Username,
                Action,
                EntityType,
                EntityId,
                Details,
                CreatedAt
            )
            VALUES
            (
                $userId,
                $username,
                $action,
                $entityType,
                $entityId,
                $details,
                $createdAt
            )
            """;

        command.Parameters.AddWithValue(
            "$userId",
            user?.UserId ?? (object)DBNull.Value
        );

        command.Parameters.AddWithValue(
            "$username",
            user?.Username ?? string.Empty
        );

        command.Parameters.AddWithValue("$action", action);
        command.Parameters.AddWithValue("$entityType", entityType);

        command.Parameters.AddWithValue(
            "$entityId",
            entityId.HasValue ? entityId.Value : DBNull.Value
        );

        command.Parameters.AddWithValue(
            "$details",
            details.Length > 2000 ? details[..2000] : details
        );

        command.Parameters.AddWithValue(
            "$createdAt",
            DateHelper.UtcNowString()
        );

        return command;
    }
}
