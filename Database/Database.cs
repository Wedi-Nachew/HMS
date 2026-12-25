using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public static class Database
{
    private static string? customDatabasePath;

    public static string DatabasePath =>
        customDatabasePath ?? AppConfig.Current.DatabasePath;

    private static string AppFolder =>
        Path.GetDirectoryName(DatabasePath) ?? AppConfig.DefaultAppFolder;

    private static string ConnectionString =>
        BuildConnectionString(DatabasePath);

    /// <summary>
    /// Points the application at another database file. Used by tests and
    /// runtime configuration overrides so they never touch a real database.
    /// </summary>
    public static void UseDatabase(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException(
                "A database path is required.",
                nameof(path)
            );
        }

        customDatabasePath = Path.GetFullPath(path);
    }

    public static void ResetDatabaseLocation()
    {
        customDatabasePath = null;
    }

    private static string BuildConnectionString(string path)
    {
        return new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true
        }.ToString();
    }

    public static SqliteConnection GetConnection()
    {
        return new SqliteConnection(ConnectionString);
    }

    public static void Initialize(
        string? databasePathOverride = null,
        string? initialAdminPassword = null)
    {
        if (!string.IsNullOrWhiteSpace(databasePathOverride))
        {
            UseDatabase(databasePathOverride);
        }

        Directory.CreateDirectory(AppFolder);

        using SqliteConnection connection = GetConnection();
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Users (
                UserId INTEGER PRIMARY KEY AUTOINCREMENT,
                Username TEXT NOT NULL UNIQUE,
                PasswordHash TEXT NOT NULL,
                PasswordSalt TEXT NOT NULL,
                FullName TEXT NOT NULL,
                Role TEXT NOT NULL DEFAULT 'Administrator',
                CreatedAt TEXT NOT NULL DEFAULT (strftime('%Y-%m-%d %H:%M:%S', 'now')),
                MustChangePassword INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS Departments (
                DepartmentId INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL UNIQUE,
                Description TEXT
            );

            CREATE TABLE IF NOT EXISTS Doctors (
                DoctorId INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName TEXT NOT NULL,
                Gender TEXT NOT NULL,
                Specialization TEXT NOT NULL,
                Phone TEXT NOT NULL,
                Email TEXT,
                DepartmentId INTEGER NOT NULL,
                FOREIGN KEY (DepartmentId)
                    REFERENCES Departments(DepartmentId)
                    ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS Patients (
                PatientId INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName TEXT NOT NULL,
                Gender TEXT NOT NULL,
                DateOfBirth TEXT NOT NULL,
                Phone TEXT NOT NULL,
                Address TEXT NOT NULL,
                BloodGroup TEXT,
                CreatedByUserId INTEGER,
                CreatedAt TEXT NOT NULL DEFAULT (strftime('%Y-%m-%d %H:%M:%S', 'now')),
                ModifiedByUserId INTEGER,
                ModifiedAt TEXT
            );

            CREATE TABLE IF NOT EXISTS Appointments (
                AppointmentId INTEGER PRIMARY KEY AUTOINCREMENT,
                PatientId INTEGER NOT NULL,
                DoctorId INTEGER NOT NULL,
                AppointmentDate TEXT NOT NULL,
                Reason TEXT NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Scheduled'
                    CHECK (Status IN (
                        'Scheduled',
                        'Completed',
                        'Cancelled'
                    )),
                CreatedByUserId INTEGER,
                CreatedAt TEXT,
                ModifiedByUserId INTEGER,
                ModifiedAt TEXT,
                FOREIGN KEY (PatientId)
                    REFERENCES Patients(PatientId)
                    ON DELETE RESTRICT,
                FOREIGN KEY (DoctorId)
                    REFERENCES Doctors(DoctorId)
                    ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS Admissions (
                AdmissionId INTEGER PRIMARY KEY AUTOINCREMENT,
                PatientId INTEGER NOT NULL,
                AdmissionDate TEXT NOT NULL,
                DischargeDate TEXT,
                Ward TEXT NOT NULL,
                RoomNumber TEXT NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Admitted'
                    CHECK (Status IN ('Admitted', 'Discharged')),
                CreatedByUserId INTEGER,
                CreatedAt TEXT,
                ModifiedByUserId INTEGER,
                ModifiedAt TEXT,
                FOREIGN KEY (PatientId)
                    REFERENCES Patients(PatientId)
                    ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS Bills (
                BillId INTEGER PRIMARY KEY AUTOINCREMENT,
                PatientId INTEGER NOT NULL,
                Description TEXT NOT NULL,
                TotalAmount INTEGER NOT NULL CHECK (TotalAmount >= 0),
                BillDate TEXT NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Unpaid'
                    CHECK (Status IN (
                        'Unpaid',
                        'Partially Paid',
                        'Paid',
                        'Voided'
                    )),
                IsVoided INTEGER NOT NULL DEFAULT 0,
                VoidedAt TEXT,
                VoidedByUserId INTEGER,
                VoidReason TEXT NOT NULL DEFAULT '',
                CreatedByUserId INTEGER,
                CreatedAt TEXT,
                ModifiedByUserId INTEGER,
                ModifiedAt TEXT,
                FOREIGN KEY (PatientId)
                    REFERENCES Patients(PatientId)
                    ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS Payments (
                PaymentId INTEGER PRIMARY KEY AUTOINCREMENT,
                BillId INTEGER NOT NULL,
                Amount INTEGER NOT NULL CHECK (Amount > 0),
                PaymentDate TEXT NOT NULL,
                PaymentMethod TEXT NOT NULL,
                EntryType TEXT NOT NULL DEFAULT 'Payment'
                    CHECK (EntryType IN ('Payment', 'Refund')),
                RefundOfPaymentId INTEGER,
                IsVoided INTEGER NOT NULL DEFAULT 0,
                VoidedAt TEXT,
                VoidedByUserId INTEGER,
                VoidReason TEXT NOT NULL DEFAULT '',
                CreatedByUserId INTEGER,
                CreatedAt TEXT,
                ModifiedByUserId INTEGER,
                ModifiedAt TEXT,
                FOREIGN KEY (BillId)
                    REFERENCES Bills(BillId)
                    ON DELETE RESTRICT
            );

            CREATE INDEX IF NOT EXISTS idx_patient_name
                ON Patients(FullName);

            CREATE INDEX IF NOT EXISTS idx_doctor_name
                ON Doctors(FullName);

            CREATE INDEX IF NOT EXISTS idx_appointment_date
                ON Appointments(AppointmentDate);

            CREATE INDEX IF NOT EXISTS idx_payment_bill
                ON Payments(BillId);
            """;

        command.ExecuteNonQuery();

        SeedAdmin(connection, initialAdminPassword);
        SeedDepartment(connection);
    }

    public static async Task InitializeAsync(
        string? databasePathOverride = null,
        string? initialAdminPassword = null,
        CancellationToken cancellationToken = default)
    {
        await Task.Run(
            () => Initialize(databasePathOverride, initialAdminPassword),
            cancellationToken
        );
    }

    /// <summary>
    /// Seeds an initial administrator only when a password is supplied via
    /// configuration/environment/tests. No hardcoded default password is ever
    /// shipped for production launches.
    /// </summary>
    public static void SeedAdmin(
        SqliteConnection connection,
        string? initialPassword = null)
    {
        string? password = string.IsNullOrWhiteSpace(initialPassword)
            ? AppConfig.Current.InitialAdminPassword
            : initialPassword;

        if (string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        PasswordPolicy.EnsureValid(password);

        using SqliteCommand checkCommand = connection.CreateCommand();
        checkCommand.CommandText =
            "SELECT COUNT(*) FROM Users WHERE LOWER(Role) IN ('admin', 'administrator')";
        long count = (long)checkCommand.ExecuteScalar()!;

        if (count > 0)
        {
            return;
        }

        var credentials = PasswordHasher.CreateHash(password);

        using SqliteCommand insertCommand = connection.CreateCommand();
        insertCommand.CommandText = """
            INSERT INTO Users
                (
                    Username,
                    PasswordHash,
                    PasswordSalt,
                    FullName,
                    Role,
                    CreatedAt,
                    MustChangePassword
                )
            VALUES
                (
                    @username,
                    @hash,
                    @salt,
                    @name,
                    @role,
                    @createdAt,
                    1
                );
            """;

        insertCommand.Parameters.AddWithValue("@username", "admin");
        insertCommand.Parameters.AddWithValue("@hash", credentials.Hash);
        insertCommand.Parameters.AddWithValue("@salt", credentials.Salt);
        insertCommand.Parameters.AddWithValue("@name", "System Admin");
        insertCommand.Parameters.AddWithValue("@role", UserRoles.Administrator);
        insertCommand.Parameters.AddWithValue("@createdAt", DateHelper.UtcNowString());

        insertCommand.ExecuteNonQuery();
    }

    public static bool HasAnyAdministrator()
    {
        using SqliteConnection connection = GetConnection();
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "SELECT COUNT(*) FROM Users WHERE LOWER(Role) IN ('admin', 'administrator')";

        return Convert.ToInt64(command.ExecuteScalar()) > 0;
    }

    public static void CreateInitialAdministrator(
        string fullName,
        string username,
        string password)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new InvalidOperationException("Full name is required.");
        }

        if (string.IsNullOrWhiteSpace(username) || username.Trim().Length < 3)
        {
            throw new InvalidOperationException("Username must contain at least 3 characters.");
        }

        PasswordPolicy.EnsureValid(password);

        using SqliteConnection connection = GetConnection();
        connection.Open();

        using SqliteTransaction transaction = connection.BeginTransaction();

        using SqliteCommand checkCommand = connection.CreateCommand();
        checkCommand.Transaction = transaction;
        checkCommand.CommandText =
            "SELECT COUNT(*) FROM Users WHERE LOWER(Role) IN ('admin', 'administrator')";

        if (Convert.ToInt64(checkCommand.ExecuteScalar()) > 0)
        {
            throw new InvalidOperationException("An administrator account already exists.");
        }

        var credentials = PasswordHasher.CreateHash(password);

        using SqliteCommand insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;
        insertCommand.CommandText = """
            INSERT INTO Users
            (
                Username,
                PasswordHash,
                PasswordSalt,
                FullName,
                Role,
                CreatedAt,
                MustChangePassword
            )
            VALUES
            (
                $username,
                $hash,
                $salt,
                $fullName,
                $role,
                $createdAt,
                0
            )
            """;

        insertCommand.Parameters.AddWithValue("$username", username.Trim());
        insertCommand.Parameters.AddWithValue("$hash", credentials.Hash);
        insertCommand.Parameters.AddWithValue("$salt", credentials.Salt);
        insertCommand.Parameters.AddWithValue("$fullName", fullName.Trim());
        insertCommand.Parameters.AddWithValue("$role", UserRoles.Administrator);
        insertCommand.Parameters.AddWithValue("$createdAt", DateHelper.UtcNowString());

        insertCommand.ExecuteNonQuery();
        transaction.Commit();
    }

    public static void SeedDepartment(SqliteConnection connection)
    {
        string[] departments =
        [
            "General Medicine",
            "Pediatrics",
            "Surgery",
            "Laboratory",
            "Cardiology",
            "Emergency",
            "Radiology"
        ];

        foreach (string department in departments)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                INSERT OR IGNORE INTO Departments (Name)
                VALUES (@name);
                """;

            command.Parameters.AddWithValue("@name", department);
            command.ExecuteNonQuery();
        }
    }
}
