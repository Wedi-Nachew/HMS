using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class UserRepository
{
    public List<AppUser> GetAll(AppUser? actingUser = null)
        => GetAllAsync(actingUser).GetAwaiter().GetResult();

    public async Task<List<AppUser>> GetAllAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireAdministrator(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                u.UserId,
                u.Username,
                u.FullName,
                u.Role,
                u.DoctorId,
                COALESCE(d.FullName, '') AS DoctorName
            FROM Users u
            LEFT JOIN Doctors d ON u.DoctorId = d.DoctorId
            ORDER BY u.FullName
            """;

        List<AppUser> users = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            users.Add(new AppUser
            {
                UserId = reader.GetInt32(0),
                Username = reader.GetString(1),
                FullName = reader.GetString(2),
                Role = UserRoles.Normalize(reader.GetString(3)),
                DoctorId = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                DoctorName = reader.GetString(5)
            });
        }

        return users;
    }

    public List<Doctor> GetAvailableDoctors(
        int? excludeUserId = null,
        AppUser? actingUser = null)
        => GetAvailableDoctorsAsync(excludeUserId, actingUser).GetAwaiter().GetResult();

    public async Task<List<Doctor>> GetAvailableDoctorsAsync(
        int? excludeUserId = null,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireAdministrator(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT d.DoctorId, d.FullName
            FROM Doctors d
            WHERE NOT EXISTS
            (
                SELECT 1
                FROM Users u
                WHERE u.DoctorId = d.DoctorId
                  AND
                  (
                      $excludeUserId IS NULL
                      OR u.UserId <> $excludeUserId
                  )
            )
            ORDER BY d.FullName
            """;

        command.Parameters.AddWithValue(
            "$excludeUserId",
            excludeUserId.HasValue ? excludeUserId.Value : DBNull.Value
        );

        List<Doctor> doctors = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            doctors.Add(new Doctor
            {
                DoctorId = reader.GetInt32(0),
                FullName = reader.GetString(1)
            });
        }

        return doctors;
    }

    public void Add(AppUser user, string password, AppUser? actingUser = null)
        => AddAsync(user, password, actingUser).GetAwaiter().GetResult();

    public async Task AddAsync(
        AppUser user,
        string password,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(actingUser);

        ValidateUser(user);
        PasswordPolicy.EnsureValid(password);

        string role = UserRoles.Normalize(user.Role);
        int? doctorId = GetDoctorAssignment(role, user.DoctorId);

        var credentials = PasswordHasher.CreateHash(password);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Users
            (
                Username,
                PasswordHash,
                PasswordSalt,
                FullName,
                Role,
                CreatedAt,
                DoctorId,
                MustChangePassword
            )
            VALUES
            (
                $username,
                $passwordHash,
                $passwordSalt,
                $fullName,
                $role,
                $createdAt,
                $doctorId,
                $mustChangePassword
            )
            RETURNING UserId
            """;

        command.Parameters.AddWithValue("$username", user.Username.Trim());
        command.Parameters.AddWithValue("$passwordHash", credentials.Hash);
        command.Parameters.AddWithValue("$passwordSalt", credentials.Salt);
        command.Parameters.AddWithValue("$fullName", user.FullName.Trim());
        command.Parameters.AddWithValue("$role", role);
        command.Parameters.AddWithValue("$createdAt", DateHelper.UtcNowString());
        command.Parameters.AddWithValue("$doctorId", doctorId.HasValue ? doctorId.Value : DBNull.Value);
        command.Parameters.AddWithValue("$mustChangePassword", user.MustChangePassword ? 1 : 0);

        user.UserId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "UserCreated",
            "User",
            user.UserId,
            $"Created account '{user.Username}' with role '{role}'.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Update(
        AppUser user,
        string? newPassword,
        int currentUserId,
        AppUser? actingUser = null)
        => UpdateAsync(user, newPassword, currentUserId, actingUser).GetAwaiter().GetResult();

    public async Task UpdateAsync(
        AppUser user,
        string? newPassword,
        int currentUserId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(actingUser);

        ValidateUser(user);

        string role = UserRoles.Normalize(user.Role);
        int? doctorId = GetDoctorAssignment(role, user.DoctorId);

        if (user.UserId == currentUserId &&
            role != UserRoles.Administrator)
        {
            throw new InvalidOperationException("You cannot change your own administrator role.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await EnsureNotLastAdministratorAsync(
            connection,
            transaction,
            user.UserId,
            role,
            cancellationToken
        );

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        if (!string.IsNullOrWhiteSpace(newPassword))
        {
            PasswordPolicy.EnsureValid(newPassword);
            var credentials = PasswordHasher.CreateHash(newPassword);

            command.CommandText = """
                UPDATE Users
                SET
                    Username = $username,
                    FullName = $fullName,
                    Role = $role,
                    DoctorId = $doctorId,
                    MustChangePassword = $mustChangePassword,
                    PasswordHash = $passwordHash,
                    PasswordSalt = $passwordSalt
                WHERE UserId = $userId
                """;

            command.Parameters.AddWithValue("$passwordHash", credentials.Hash);
            command.Parameters.AddWithValue("$passwordSalt", credentials.Salt);
        }
        else
        {
            command.CommandText = """
                UPDATE Users
                SET
                    Username = $username,
                    FullName = $fullName,
                    Role = $role,
                    DoctorId = $doctorId,
                    MustChangePassword = $mustChangePassword
                WHERE UserId = $userId
                """;
        }

        command.Parameters.AddWithValue("$username", user.Username.Trim());
        command.Parameters.AddWithValue("$fullName", user.FullName.Trim());
        command.Parameters.AddWithValue("$role", role);
        command.Parameters.AddWithValue("$doctorId", doctorId.HasValue ? doctorId.Value : DBNull.Value);
        command.Parameters.AddWithValue("$mustChangePassword", user.MustChangePassword ? 1 : 0);
        command.Parameters.AddWithValue("$userId", user.UserId);

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException("The user account could not be found.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "UserUpdated",
            "User",
            user.UserId,
            $"Updated account '{user.Username}' (role '{role}').",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void Delete(int userId, int currentUserId, AppUser? actingUser = null)
        => DeleteAsync(userId, currentUserId, actingUser).GetAwaiter().GetResult();

    public async Task DeleteAsync(
        int userId,
        int currentUserId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(actingUser);

        if (userId == currentUserId)
        {
            throw new InvalidOperationException("You cannot delete your own account.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand checkCommand = connection.CreateCommand();
        checkCommand.Transaction = transaction;
        checkCommand.CommandText = "SELECT Role FROM Users WHERE UserId = $userId";
        checkCommand.Parameters.AddWithValue("$userId", userId);

        object? result = await checkCommand.ExecuteScalarAsync(cancellationToken);

        if (result == null)
        {
            throw new InvalidOperationException("The selected account could not be found.");
        }

        string role = UserRoles.Normalize(Convert.ToString(result)!);

        if (role == UserRoles.Administrator)
        {
            checkCommand.CommandText = """
                SELECT COUNT(*)
                FROM Users
                WHERE LOWER(Role) IN ('administrator', 'admin')
                """;

            long adminCount = Convert.ToInt64(await checkCommand.ExecuteScalarAsync(cancellationToken));

            if (adminCount <= 1)
            {
                throw new InvalidOperationException(
                    "The last administrator account cannot be deleted."
                );
            }
        }

        using SqliteCommand deleteCommand = connection.CreateCommand();
        deleteCommand.Transaction = transaction;
        deleteCommand.CommandText = "DELETE FROM Users WHERE UserId = $userId";
        deleteCommand.Parameters.AddWithValue("$userId", userId);
        await deleteCommand.ExecuteNonQueryAsync(cancellationToken);

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "UserDeleted",
            "User",
            userId,
            "Deleted a user account.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    private static int? GetDoctorAssignment(string role, int? doctorId)
    {
        if (role == UserRoles.Doctor)
        {
            if (!doctorId.HasValue || doctorId.Value <= 0)
            {
                throw new InvalidOperationException(
                    "A doctor account must be linked to a doctor record."
                );
            }

            return doctorId.Value;
        }

        return null;
    }

    private static void ValidateUser(AppUser user)
    {
        if (string.IsNullOrWhiteSpace(user.FullName))
        {
            throw new InvalidOperationException("Full name is required.");
        }

        if (string.IsNullOrWhiteSpace(user.Username) ||
            user.Username.Trim().Length < 3)
        {
            throw new InvalidOperationException("Username must contain at least 3 characters.");
        }

        user.Role = UserRoles.Normalize(user.Role);
    }

    private static async Task EnsureNotLastAdministratorAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int userId,
        string newRole,
        CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT Role FROM Users WHERE UserId = $userId";
        command.Parameters.AddWithValue("$userId", userId);

        object? result = await command.ExecuteScalarAsync(cancellationToken);

        if (result == null)
        {
            throw new InvalidOperationException("The account could not be found.");
        }

        string oldRole = UserRoles.Normalize(Convert.ToString(result)!);

        if (oldRole != UserRoles.Administrator ||
            newRole == UserRoles.Administrator)
        {
            return;
        }

        command.Parameters.Clear();
        command.CommandText = """
            SELECT COUNT(*)
            FROM Users
            WHERE LOWER(Role) IN ('administrator', 'admin')
            """;

        long adminCount = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));

        if (adminCount <= 1)
        {
            throw new InvalidOperationException(
                "The last administrator account cannot be demoted."
            );
        }
    }
}
