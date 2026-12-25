using HMS.Data;
using HMS.Models;
using Microsoft.Data.Sqlite;

namespace HMS.Services;

public class AuthService
{
    public bool Login(string username, string password)
        => Authenticate(username, password) != null;

    public AppUser? Authenticate(string username, string password)
        => AuthenticateAsync(username, password).GetAwaiter().GetResult();

    public async Task<AppUser?> AuthenticateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrEmpty(password))
        {
            return null;
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                UserId,
                Username,
                PasswordHash,
                PasswordSalt,
                FullName,
                Role,
                DoctorId,
                MustChangePassword
            FROM Users
            WHERE Username = $username COLLATE NOCASE
            """;

        command.Parameters.AddWithValue("$username", username.Trim());

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        string storedHash = reader.GetString(2);
        string storedSalt = reader.GetString(3);

        if (!PasswordHasher.Verify(password, storedHash, storedSalt))
        {
            AppLogger.Warning("Auth", $"Failed login attempt for '{username.Trim()}'.");
            return null;
        }

        string role = UserRoles.Normalize(reader.GetString(5));

        AppUser user = new()
        {
            UserId = reader.GetInt32(0),
            Username = reader.GetString(1),
            FullName = reader.GetString(4),
            Role = role,
            DoctorId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
            MustChangePassword = !reader.IsDBNull(7) && reader.GetInt64(7) != 0
        };

        AppLogger.Info("Auth", $"User '{user.Username}' signed in with role '{user.Role}'.");
        return user;
    }

    public void ChangePassword(int userId, string newPassword)
        => ChangePasswordAsync(userId, newPassword).GetAwaiter().GetResult();

    public async Task ChangePasswordAsync(
        int userId,
        string newPassword,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAuthenticated(actingUser);
        if (actor.UserId != userId && actor.Role != UserRoles.Administrator)
        {
            throw new UnauthorizedAccessException("You can only change your own password.");
        }

        PasswordPolicy.EnsureValid(newPassword);

        var credentials = PasswordHasher.CreateHash(newPassword);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Users
            SET
                PasswordHash = $passwordHash,
                PasswordSalt = $passwordSalt,
                MustChangePassword = 0
            WHERE UserId = $userId
            """;

        command.Parameters.AddWithValue("$passwordHash", credentials.Hash);
        command.Parameters.AddWithValue("$passwordSalt", credentials.Salt);
        command.Parameters.AddWithValue("$userId", userId);

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException("The user account could not be found.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "PasswordChanged",
            "User",
            userId,
            "The user changed their own password.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public string? GetUserFullName(string username)
    {
        using SqliteConnection connection = Database.GetConnection();
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT FullName
            FROM Users
            WHERE Username = @username COLLATE NOCASE;
            """;

        command.Parameters.AddWithValue("@username", username.Trim());

        return command.ExecuteScalar()?.ToString() ?? username;
    }
}
