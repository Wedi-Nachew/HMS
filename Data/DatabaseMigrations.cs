using HMS.Services;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace HMS.Data;

/// <summary>
/// Ordered, versioned schema migrations. Each migration runs once and is
/// recorded in SchemaVersions, so startup never re-executes already-applied
/// migrations.
/// </summary>
public static class DatabaseMigrations
{
    private sealed record Migration(
        int Version,
        string Name,
        Action<SqliteConnection, SqliteTransaction> Apply,
        bool DisableForeignKeys = false
    );

    public static async Task ApplyAsync(CancellationToken cancellationToken = default)
    {
        await Task.Run(Apply, cancellationToken);
    }

    public static void Apply()
    {
        using SqliteConnection connection = Database.GetConnection();
        connection.Open();

        EnsureVersionTable(connection);

        List<Migration> migrations =
        [
            new(
                1,
                "Clinical, laboratory and role schema",
                ApplyCoreSchema
            ),
            new(
                2,
                "Force password change for the seeded administrator",
                ApplyPasswordChange
            ),
            new(
                3,
                "Payment audit trail and void support",
                ApplyPaymentAudit
            ),
            new(
                4,
                "Money precision normalisation",
                ApplyMoneyRounding
            ),
            new(
                5,
                "Medicine inventory and laboratory catalogue",
                ApplyCatalogue
            ),
            new(
                6,
                "Link laboratory orders to bills",
                ApplyLabBilling
            ),
            new(
                7,
                "Store money as integer minor units (cents)",
                ApplyMinorUnitMoney,
                DisableForeignKeys: true
            ),
            new(
                8,
                "Audit columns and soft-void/refund support",
                ApplyAuditColumnsAndSoftVoid,
                DisableForeignKeys: true
            ),
            new(
                9,
                "Normalize date formats and add range-query indexes",
                ApplyDateNormalizationAndIndexes
            )
        ];

        foreach (Migration migration in migrations)
        {
            if (IsApplied(connection, migration.Version))
            {
                continue;
            }

            if (migration.DisableForeignKeys)
            {
                ExecutePragma(connection, "PRAGMA foreign_keys = OFF;");
            }

            try
            {
                using SqliteTransaction transaction =
                    connection.BeginTransaction();

                migration.Apply(connection, transaction);

                RecordApplied(
                    connection,
                    transaction,
                    migration.Version,
                    migration.Name
                );

                transaction.Commit();

                if (migration.DisableForeignKeys)
                {
                    VerifyForeignKeys(connection);
                }
            }
            finally
            {
                if (migration.DisableForeignKeys)
                {
                    ExecutePragma(connection, "PRAGMA foreign_keys = ON;");
                }
            }
        }
    }

    private static void ApplyCoreSchema(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        EnsureDoctorIdColumn(connection, transaction);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = """
            CREATE UNIQUE INDEX IF NOT EXISTS
                UX_Users_DoctorId
            ON Users(DoctorId)
            WHERE DoctorId IS NOT NULL;

            UPDATE Users
            SET Role = 'Administrator'
            WHERE LOWER(Role) IN ('admin', 'administrator');

            UPDATE Users
            SET Role = 'Laboratory Technician'
            WHERE LOWER(Role) IN
                ('lab technician', 'laboratory technician');

            CREATE TABLE IF NOT EXISTS ClinicalNotes
            (
                NoteId INTEGER PRIMARY KEY AUTOINCREMENT,
                PatientId INTEGER NOT NULL,
                DoctorId INTEGER NOT NULL,
                AppointmentId INTEGER,
                Notes TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,

                FOREIGN KEY (PatientId)
                    REFERENCES Patients(PatientId)
                    ON DELETE RESTRICT,

                FOREIGN KEY (DoctorId)
                    REFERENCES Doctors(DoctorId)
                    ON DELETE RESTRICT,

                FOREIGN KEY (AppointmentId)
                    REFERENCES Appointments(AppointmentId)
                    ON DELETE SET NULL
            );

            CREATE TABLE IF NOT EXISTS LabOrders
            (
                LabOrderId INTEGER PRIMARY KEY AUTOINCREMENT,
                PatientId INTEGER NOT NULL,
                DoctorId INTEGER NOT NULL,
                AppointmentId INTEGER,
                TestName TEXT NOT NULL,
                Instructions TEXT NOT NULL DEFAULT '',
                OrderedAt TEXT NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Pending'
                    CHECK (
                        Status IN (
                            'Pending',
                            'In Progress',
                            'Completed'
                        )
                    ),

                FOREIGN KEY (PatientId)
                    REFERENCES Patients(PatientId)
                    ON DELETE RESTRICT,

                FOREIGN KEY (DoctorId)
                    REFERENCES Doctors(DoctorId)
                    ON DELETE RESTRICT,

                FOREIGN KEY (AppointmentId)
                    REFERENCES Appointments(AppointmentId)
                    ON DELETE SET NULL
            );

            CREATE TABLE IF NOT EXISTS LabResults
            (
                LabResultId INTEGER PRIMARY KEY AUTOINCREMENT,
                LabOrderId INTEGER NOT NULL UNIQUE,
                ResultText TEXT NOT NULL,
                EnteredByUserId INTEGER NOT NULL,
                ResultDate TEXT NOT NULL,

                FOREIGN KEY (LabOrderId)
                    REFERENCES LabOrders(LabOrderId)
                    ON DELETE RESTRICT,

                FOREIGN KEY (EnteredByUserId)
                    REFERENCES Users(UserId)
                    ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS Prescriptions
            (
                PrescriptionId INTEGER PRIMARY KEY AUTOINCREMENT,
                PatientId INTEGER NOT NULL,
                DoctorId INTEGER NOT NULL,
                AppointmentId INTEGER,
                PrescriptionDate TEXT NOT NULL,
                Notes TEXT NOT NULL DEFAULT '',
                Status TEXT NOT NULL DEFAULT 'Pending'
                    CHECK (
                        Status IN ('Pending', 'Dispensed', 'Cancelled')
                    ),
                BillId INTEGER UNIQUE,
                DispensedByUserId INTEGER,
                DispensedAt TEXT,

                FOREIGN KEY (PatientId)
                    REFERENCES Patients(PatientId)
                    ON DELETE RESTRICT,

                FOREIGN KEY (DoctorId)
                    REFERENCES Doctors(DoctorId)
                    ON DELETE RESTRICT,

                FOREIGN KEY (AppointmentId)
                    REFERENCES Appointments(AppointmentId)
                    ON DELETE SET NULL,

                FOREIGN KEY (BillId)
                    REFERENCES Bills(BillId)
                    ON DELETE RESTRICT,

                FOREIGN KEY (DispensedByUserId)
                    REFERENCES Users(UserId)
                    ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS PrescriptionItems
            (
                PrescriptionItemId INTEGER PRIMARY KEY AUTOINCREMENT,
                PrescriptionId INTEGER NOT NULL,
                MedicationName TEXT NOT NULL,
                Dosage TEXT NOT NULL,
                Frequency TEXT NOT NULL,
                Duration TEXT NOT NULL,
                Quantity INTEGER NOT NULL CHECK (Quantity > 0),
                Instructions TEXT NOT NULL DEFAULT '',
                DispensedQuantity INTEGER NOT NULL DEFAULT 0
                    CHECK (DispensedQuantity >= 0),
                UnitPrice INTEGER,

                FOREIGN KEY (PrescriptionId)
                    REFERENCES Prescriptions(PrescriptionId)
                    ON DELETE RESTRICT
            );

            CREATE INDEX IF NOT EXISTS
                IX_Prescriptions_DoctorStatus
            ON Prescriptions(DoctorId, Status);

            CREATE INDEX IF NOT EXISTS
                IX_Prescriptions_Patient
            ON Prescriptions(PatientId);

            CREATE INDEX IF NOT EXISTS
                IX_PrescriptionItems_Prescription
            ON PrescriptionItems(PrescriptionId);

            CREATE INDEX IF NOT EXISTS
                IX_LabResults_EnteredByUser
            ON LabResults(EnteredByUserId);

            CREATE INDEX IF NOT EXISTS
                IX_ClinicalNotes_DoctorPatient
            ON ClinicalNotes(DoctorId, PatientId);

            CREATE INDEX IF NOT EXISTS
                IX_LabOrders_DoctorStatus
            ON LabOrders(DoctorId, Status);

            CREATE INDEX IF NOT EXISTS
                IX_LabOrders_LabStatus
            ON LabOrders(Status, OrderedAt);
            """;

        command.ExecuteNonQuery();
    }

    private static void ApplyPasswordChange(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        AddColumnIfMissing(
            connection,
            transaction,
            "Users",
            "MustChangePassword",
            "INTEGER NOT NULL DEFAULT 0"
        );

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = """
            UPDATE Users
            SET MustChangePassword = 1
            WHERE Username = 'admin'
            """;

        command.ExecuteNonQuery();
    }

    private static void ApplyPaymentAudit(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        AddColumnIfMissing(
            connection,
            transaction,
            "Payments",
            "IsVoided",
            "INTEGER NOT NULL DEFAULT 0"
        );

        AddColumnIfMissing(
            connection,
            transaction,
            "Payments",
            "VoidedAt",
            "TEXT"
        );

        AddColumnIfMissing(
            connection,
            transaction,
            "Payments",
            "VoidedByUserId",
            "INTEGER"
        );

        AddColumnIfMissing(
            connection,
            transaction,
            "Payments",
            "VoidReason",
            "TEXT NOT NULL DEFAULT ''"
        );

        AddColumnIfMissing(
            connection,
            transaction,
            "Payments",
            "CreatedByUserId",
            "INTEGER"
        );

        AddColumnIfMissing(
            connection,
            transaction,
            "Payments",
            "CreatedAt",
            "TEXT"
        );

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = """
            CREATE TABLE IF NOT EXISTS AuditLog
            (
                AuditId INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId INTEGER,
                Username TEXT NOT NULL DEFAULT '',
                Action TEXT NOT NULL,
                EntityType TEXT NOT NULL,
                EntityId INTEGER,
                Details TEXT NOT NULL DEFAULT '',
                CreatedAt TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS
                IX_AuditLog_Entity
            ON AuditLog(EntityType, EntityId);

            CREATE INDEX IF NOT EXISTS
                IX_AuditLog_CreatedAt
            ON AuditLog(CreatedAt);

            UPDATE Payments
            SET CreatedAt = PaymentDate
            WHERE CreatedAt IS NULL;
            """;

        command.ExecuteNonQuery();
    }

    private static void ApplyMoneyRounding(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        if (!string.Equals(
            GetColumnType(connection, transaction, "Bills", "TotalAmount"),
            "REAL",
            StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = """
            UPDATE Bills
            SET TotalAmount = ROUND(TotalAmount, 2)
            WHERE TotalAmount <> ROUND(TotalAmount, 2);

            UPDATE Payments
            SET Amount = ROUND(Amount, 2)
            WHERE Amount <> ROUND(Amount, 2);

            UPDATE PrescriptionItems
            SET UnitPrice = ROUND(UnitPrice, 2)
            WHERE UnitPrice IS NOT NULL
              AND UnitPrice <> ROUND(UnitPrice, 2);

            UPDATE Bills
            SET Status = CASE
                WHEN COALESCE((
                    SELECT SUM(p.Amount)
                    FROM Payments p
                    WHERE p.BillId = Bills.BillId
                      AND p.IsVoided = 0
                ), 0) <= 0 THEN 'Unpaid'
                WHEN COALESCE((
                    SELECT SUM(p.Amount)
                    FROM Payments p
                    WHERE p.BillId = Bills.BillId
                      AND p.IsVoided = 0
                ), 0) >= TotalAmount THEN 'Paid'
                ELSE 'Partially Paid'
            END;
            """;

        command.ExecuteNonQuery();
    }

    private static void ApplyCatalogue(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Medications
            (
                MedicationId INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL UNIQUE COLLATE NOCASE,
                Category TEXT NOT NULL DEFAULT '',
                Unit TEXT NOT NULL DEFAULT 'Unit',
                StockQuantity INTEGER NOT NULL DEFAULT 0
                    CHECK (StockQuantity >= 0),
                ReorderLevel INTEGER NOT NULL DEFAULT 10
                    CHECK (ReorderLevel >= 0),
                UnitPrice INTEGER NOT NULL DEFAULT 0
                    CHECK (UnitPrice >= 0),
                IsActive INTEGER NOT NULL DEFAULT 1,
                CreatedAt TEXT NOT NULL DEFAULT (strftime('%Y-%m-%d %H:%M:%S', 'now'))
            );

            CREATE TABLE IF NOT EXISTS LabTests
            (
                LabTestId INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL UNIQUE COLLATE NOCASE,
                Category TEXT NOT NULL DEFAULT '',
                Price INTEGER NOT NULL DEFAULT 0
                    CHECK (Price >= 0),
                IsActive INTEGER NOT NULL DEFAULT 1,
                CreatedAt TEXT NOT NULL DEFAULT (strftime('%Y-%m-%d %H:%M:%S', 'now'))
            );

            CREATE INDEX IF NOT EXISTS
                IX_Medications_Name
            ON Medications(Name);

            CREATE INDEX IF NOT EXISTS
                IX_LabTests_Name
            ON LabTests(Name);
            """;

        command.ExecuteNonQuery();

        string[] tests =
        [
            "Complete Blood Count",
            "Urinalysis",
            "Blood Glucose",
            "Liver Function Test",
            "Renal Function Test",
            "Lipid Profile",
            "Malaria Test",
            "Blood Culture",
            "Thyroid Function Test",
            "Pregnancy Test"
        ];

        foreach (string test in tests)
        {
            using SqliteCommand seed = connection.CreateCommand();
            seed.Transaction = transaction;

            seed.CommandText = """
                INSERT OR IGNORE INTO LabTests (Name, Category)
                VALUES ($name, 'General')
                """;

            seed.Parameters.AddWithValue("$name", test);
            seed.ExecuteNonQuery();
        }
    }

    private static void ApplyLabBilling(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        AddColumnIfMissing(
            connection,
            transaction,
            "LabOrders",
            "BillId",
            "INTEGER REFERENCES Bills(BillId) ON DELETE RESTRICT"
        );
    }

    private static void ApplyMinorUnitMoney(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        if (string.Equals(
            GetColumnType(connection, transaction, "Bills", "TotalAmount"),
            "REAL",
            StringComparison.OrdinalIgnoreCase))
        {
            using SqliteCommand billsRebuild = connection.CreateCommand();
            billsRebuild.Transaction = transaction;
            billsRebuild.CommandText = """
                CREATE TABLE Bills_New (
                    BillId INTEGER PRIMARY KEY AUTOINCREMENT,
                    PatientId INTEGER NOT NULL,
                    Description TEXT NOT NULL,
                    TotalAmount INTEGER NOT NULL CHECK (TotalAmount >= 0),
                    BillDate TEXT NOT NULL,
                    Status TEXT NOT NULL DEFAULT 'Unpaid'
                        CHECK (Status IN ('Unpaid', 'Partially Paid', 'Paid', 'Voided')),
                    FOREIGN KEY (PatientId)
                        REFERENCES Patients(PatientId)
                        ON DELETE RESTRICT
                );

                INSERT INTO Bills_New (BillId, PatientId, Description, TotalAmount, BillDate, Status)
                SELECT
                    BillId,
                    PatientId,
                    Description,
                    CAST(ROUND(TotalAmount * 100.0) AS INTEGER),
                    BillDate,
                    Status
                FROM Bills;

                DROP TABLE Bills;
                ALTER TABLE Bills_New RENAME TO Bills;
                """;
            billsRebuild.ExecuteNonQuery();
        }

        if (string.Equals(
            GetColumnType(connection, transaction, "Payments", "Amount"),
            "REAL",
            StringComparison.OrdinalIgnoreCase))
        {
            using SqliteCommand paymentsRebuild = connection.CreateCommand();
            paymentsRebuild.Transaction = transaction;
            paymentsRebuild.CommandText = """
                CREATE TABLE Payments_New (
                    PaymentId INTEGER PRIMARY KEY AUTOINCREMENT,
                    BillId INTEGER NOT NULL,
                    Amount INTEGER NOT NULL CHECK (Amount > 0),
                    PaymentDate TEXT NOT NULL,
                    PaymentMethod TEXT NOT NULL,
                    IsVoided INTEGER NOT NULL DEFAULT 0,
                    VoidedAt TEXT,
                    VoidedByUserId INTEGER,
                    VoidReason TEXT NOT NULL DEFAULT '',
                    CreatedByUserId INTEGER,
                    CreatedAt TEXT,
                    FOREIGN KEY (BillId)
                        REFERENCES Bills(BillId)
                        ON DELETE RESTRICT
                );

                INSERT INTO Payments_New
                (
                    PaymentId, BillId, Amount, PaymentDate, PaymentMethod,
                    IsVoided, VoidedAt, VoidedByUserId, VoidReason,
                    CreatedByUserId, CreatedAt
                )
                SELECT
                    PaymentId,
                    BillId,
                    CAST(ROUND(Amount * 100.0) AS INTEGER),
                    PaymentDate,
                    PaymentMethod,
                    IsVoided,
                    VoidedAt,
                    VoidedByUserId,
                    VoidReason,
                    CreatedByUserId,
                    CreatedAt
                FROM Payments;

                DROP TABLE Payments;
                ALTER TABLE Payments_New RENAME TO Payments;

                CREATE INDEX IF NOT EXISTS idx_payment_bill
                    ON Payments(BillId);
                """;
            paymentsRebuild.ExecuteNonQuery();
        }

        if (string.Equals(
            GetColumnType(connection, transaction, "PrescriptionItems", "UnitPrice"),
            "REAL",
            StringComparison.OrdinalIgnoreCase))
        {
            using SqliteCommand itemsRebuild = connection.CreateCommand();
            itemsRebuild.Transaction = transaction;
            itemsRebuild.CommandText = """
                CREATE TABLE PrescriptionItems_New
                (
                    PrescriptionItemId INTEGER PRIMARY KEY AUTOINCREMENT,
                    PrescriptionId INTEGER NOT NULL,
                    MedicationName TEXT NOT NULL,
                    Dosage TEXT NOT NULL,
                    Frequency TEXT NOT NULL,
                    Duration TEXT NOT NULL,
                    Quantity INTEGER NOT NULL CHECK (Quantity > 0),
                    Instructions TEXT NOT NULL DEFAULT '',
                    DispensedQuantity INTEGER NOT NULL DEFAULT 0
                        CHECK (DispensedQuantity >= 0),
                    UnitPrice INTEGER,
                    FOREIGN KEY (PrescriptionId)
                        REFERENCES Prescriptions(PrescriptionId)
                        ON DELETE RESTRICT
                );

                INSERT INTO PrescriptionItems_New
                (
                    PrescriptionItemId, PrescriptionId, MedicationName, Dosage,
                    Frequency, Duration, Quantity, Instructions, DispensedQuantity, UnitPrice
                )
                SELECT
                    PrescriptionItemId,
                    PrescriptionId,
                    MedicationName,
                    Dosage,
                    Frequency,
                    Duration,
                    Quantity,
                    Instructions,
                    DispensedQuantity,
                    CASE WHEN UnitPrice IS NULL THEN NULL ELSE CAST(ROUND(UnitPrice * 100.0) AS INTEGER) END
                FROM PrescriptionItems;

                DROP TABLE PrescriptionItems;
                ALTER TABLE PrescriptionItems_New RENAME TO PrescriptionItems;

                CREATE INDEX IF NOT EXISTS IX_PrescriptionItems_Prescription
                    ON PrescriptionItems(PrescriptionId);
                """;
            itemsRebuild.ExecuteNonQuery();
        }

        if (string.Equals(
            GetColumnType(connection, transaction, "Medications", "UnitPrice"),
            "REAL",
            StringComparison.OrdinalIgnoreCase))
        {
            using SqliteCommand medsRebuild = connection.CreateCommand();
            medsRebuild.Transaction = transaction;
            medsRebuild.CommandText = """
                CREATE TABLE Medications_New
                (
                    MedicationId INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL UNIQUE COLLATE NOCASE,
                    Category TEXT NOT NULL DEFAULT '',
                    Unit TEXT NOT NULL DEFAULT 'Unit',
                    StockQuantity INTEGER NOT NULL DEFAULT 0 CHECK (StockQuantity >= 0),
                    ReorderLevel INTEGER NOT NULL DEFAULT 10 CHECK (ReorderLevel >= 0),
                    UnitPrice INTEGER NOT NULL DEFAULT 0 CHECK (UnitPrice >= 0),
                    IsActive INTEGER NOT NULL DEFAULT 1,
                    CreatedAt TEXT NOT NULL DEFAULT (strftime('%Y-%m-%d %H:%M:%S', 'now'))
                );

                INSERT INTO Medications_New
                (
                    MedicationId, Name, Category, Unit, StockQuantity,
                    ReorderLevel, UnitPrice, IsActive, CreatedAt
                )
                SELECT
                    MedicationId, Name, Category, Unit, StockQuantity,
                    ReorderLevel, CAST(ROUND(UnitPrice * 100.0) AS INTEGER), IsActive, CreatedAt
                FROM Medications;

                DROP TABLE Medications;
                ALTER TABLE Medications_New RENAME TO Medications;

                CREATE INDEX IF NOT EXISTS IX_Medications_Name
                    ON Medications(Name);
                """;
            medsRebuild.ExecuteNonQuery();
        }

        if (string.Equals(
            GetColumnType(connection, transaction, "LabTests", "Price"),
            "REAL",
            StringComparison.OrdinalIgnoreCase))
        {
            using SqliteCommand testsRebuild = connection.CreateCommand();
            testsRebuild.Transaction = transaction;
            testsRebuild.CommandText = """
                CREATE TABLE LabTests_New
                (
                    LabTestId INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL UNIQUE COLLATE NOCASE,
                    Category TEXT NOT NULL DEFAULT '',
                    Price INTEGER NOT NULL DEFAULT 0 CHECK (Price >= 0),
                    IsActive INTEGER NOT NULL DEFAULT 1,
                    CreatedAt TEXT NOT NULL DEFAULT (strftime('%Y-%m-%d %H:%M:%S', 'now'))
                );

                INSERT INTO LabTests_New (LabTestId, Name, Category, Price, IsActive, CreatedAt)
                SELECT
                    LabTestId, Name, Category, CAST(ROUND(Price * 100.0) AS INTEGER), IsActive, CreatedAt
                FROM LabTests;

                DROP TABLE LabTests;
                ALTER TABLE LabTests_New RENAME TO LabTests;

                CREATE INDEX IF NOT EXISTS IX_LabTests_Name
                    ON LabTests(Name);
                """;
            testsRebuild.ExecuteNonQuery();
        }
    }

    private static void ApplyAuditColumnsAndSoftVoid(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        EnsureBillsSupportsVoidedStatus(connection, transaction);

        AddColumnIfMissing(connection, transaction, "Bills", "IsVoided", "INTEGER NOT NULL DEFAULT 0");
        AddColumnIfMissing(connection, transaction, "Bills", "VoidedAt", "TEXT");
        AddColumnIfMissing(connection, transaction, "Bills", "VoidedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "Bills", "VoidReason", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, transaction, "Bills", "CreatedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "Bills", "CreatedAt", "TEXT");
        AddColumnIfMissing(connection, transaction, "Bills", "ModifiedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "Bills", "ModifiedAt", "TEXT");

        AddColumnIfMissing(connection, transaction, "Payments", "EntryType", "TEXT NOT NULL DEFAULT 'Payment'");
        AddColumnIfMissing(connection, transaction, "Payments", "RefundOfPaymentId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "Payments", "ModifiedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "Payments", "ModifiedAt", "TEXT");

        AddColumnIfMissing(connection, transaction, "Admissions", "CreatedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "Admissions", "CreatedAt", "TEXT");
        AddColumnIfMissing(connection, transaction, "Admissions", "ModifiedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "Admissions", "ModifiedAt", "TEXT");

        AddColumnIfMissing(connection, transaction, "ClinicalNotes", "CreatedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "ClinicalNotes", "ModifiedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "ClinicalNotes", "ModifiedAt", "TEXT");

        AddColumnIfMissing(connection, transaction, "Patients", "CreatedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "Patients", "ModifiedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "Patients", "ModifiedAt", "TEXT");

        AddColumnIfMissing(connection, transaction, "Appointments", "CreatedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "Appointments", "CreatedAt", "TEXT");
        AddColumnIfMissing(connection, transaction, "Appointments", "ModifiedByUserId", "INTEGER");
        AddColumnIfMissing(connection, transaction, "Appointments", "ModifiedAt", "TEXT");

        using SqliteCommand backfill = connection.CreateCommand();
        backfill.Transaction = transaction;
        backfill.CommandText = """
            UPDATE Bills SET CreatedAt = BillDate WHERE CreatedAt IS NULL;
            UPDATE Admissions SET CreatedAt = AdmissionDate WHERE CreatedAt IS NULL;
            UPDATE Appointments SET CreatedAt = AppointmentDate WHERE CreatedAt IS NULL;
            """;
        backfill.ExecuteNonQuery();
    }

    private static void EnsureBillsSupportsVoidedStatus(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using SqliteCommand sqlCmd = connection.CreateCommand();
        sqlCmd.Transaction = transaction;
        sqlCmd.CommandText = "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'Bills'";
        string? tableSql = Convert.ToString(sqlCmd.ExecuteScalar());

        if (tableSql == null || tableSql.Contains("'Voided'", StringComparison.Ordinal))
        {
            return;
        }

        using SqliteCommand rebuild = connection.CreateCommand();
        rebuild.Transaction = transaction;
        rebuild.CommandText = """
            CREATE TABLE Bills_New (
                BillId INTEGER PRIMARY KEY AUTOINCREMENT,
                PatientId INTEGER NOT NULL,
                Description TEXT NOT NULL,
                TotalAmount INTEGER NOT NULL CHECK (TotalAmount >= 0),
                BillDate TEXT NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Unpaid'
                    CHECK (Status IN ('Unpaid', 'Partially Paid', 'Paid', 'Voided')),
                FOREIGN KEY (PatientId)
                    REFERENCES Patients(PatientId)
                    ON DELETE RESTRICT
            );

            INSERT INTO Bills_New (BillId, PatientId, Description, TotalAmount, BillDate, Status)
            SELECT BillId, PatientId, Description, TotalAmount, BillDate, Status FROM Bills;

            DROP TABLE Bills;
            ALTER TABLE Bills_New RENAME TO Bills;
            """;
        rebuild.ExecuteNonQuery();
    }

    private static void ApplyDateNormalizationAndIndexes(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        NormalizeDateColumn(connection, transaction, "Patients", "PatientId", "DateOfBirth", dateOnly: true);
        NormalizeDateColumn(connection, transaction, "Patients", "PatientId", "CreatedAt", dateOnly: false);
        NormalizeDateColumn(connection, transaction, "Appointments", "AppointmentId", "AppointmentDate", dateOnly: false);
        NormalizeDateColumn(connection, transaction, "Admissions", "AdmissionId", "AdmissionDate", dateOnly: false);
        NormalizeDateColumn(connection, transaction, "Admissions", "AdmissionId", "DischargeDate", dateOnly: false);
        NormalizeDateColumn(connection, transaction, "Bills", "BillId", "BillDate", dateOnly: false);
        NormalizeDateColumn(connection, transaction, "Payments", "PaymentId", "PaymentDate", dateOnly: false);
        NormalizeDateColumn(connection, transaction, "ClinicalNotes", "NoteId", "CreatedAt", dateOnly: false);
        NormalizeDateColumn(connection, transaction, "LabOrders", "LabOrderId", "OrderedAt", dateOnly: false);
        NormalizeDateColumn(connection, transaction, "LabResults", "LabResultId", "ResultDate", dateOnly: false);
        NormalizeDateColumn(connection, transaction, "Prescriptions", "PrescriptionId", "PrescriptionDate", dateOnly: false);
        NormalizeDateColumn(connection, transaction, "Prescriptions", "PrescriptionId", "DispensedAt", dateOnly: false);

        using SqliteCommand indexCmd = connection.CreateCommand();
        indexCmd.Transaction = transaction;
        indexCmd.CommandText = """
            CREATE INDEX IF NOT EXISTS IX_Bills_BillDate ON Bills(BillDate);
            CREATE INDEX IF NOT EXISTS IX_Payments_PaymentDate ON Payments(PaymentDate);
            CREATE INDEX IF NOT EXISTS IX_Admissions_AdmissionDate ON Admissions(AdmissionDate);
            CREATE INDEX IF NOT EXISTS IX_Patients_CreatedAt ON Patients(CreatedAt);
            CREATE INDEX IF NOT EXISTS IX_LabResults_ResultDate ON LabResults(ResultDate);
            """;
        indexCmd.ExecuteNonQuery();
    }

    private static void NormalizeDateColumn(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table,
        string idColumn,
        string dateColumn,
        bool dateOnly)
    {
        List<(long Id, string Raw)> rows = [];

        using (SqliteCommand select = connection.CreateCommand())
        {
            select.Transaction = transaction;
            select.CommandText = $"SELECT {idColumn}, {dateColumn} FROM {table} WHERE {dateColumn} IS NOT NULL AND TRIM({dateColumn}) <> ''";

            using SqliteDataReader reader = select.ExecuteReader();
            while (reader.Read())
            {
                rows.Add((reader.GetInt64(0), reader.GetString(1)));
            }
        }

        foreach ((long id, string raw) in rows)
        {
            DateTime parsed = DateHelper.Parse(raw);
            string normalized = dateOnly
                ? DateHelper.ToDateOnlyString(parsed)
                : DateHelper.ToTimestampString(parsed);

            if (string.Equals(raw, normalized, StringComparison.Ordinal))
            {
                continue;
            }

            using SqliteCommand update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = $"UPDATE {table} SET {dateColumn} = $val WHERE {idColumn} = $id";
            update.Parameters.AddWithValue("$val", normalized);
            update.Parameters.AddWithValue("$id", id);
            update.ExecuteNonQuery();
        }
    }

    private static void EnsureVersionTable(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = """
            CREATE TABLE IF NOT EXISTS SchemaVersions
            (
                Version INTEGER PRIMARY KEY,
                Name TEXT NOT NULL,
                AppliedAt TEXT NOT NULL
            );
            """;

        command.ExecuteNonQuery();
    }

    private static bool IsApplied(
        SqliteConnection connection,
        int version)
    {
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = """
            SELECT 1
            FROM SchemaVersions
            WHERE Version = $version
            """;

        command.Parameters.AddWithValue("$version", version);

        return command.ExecuteScalar() != null;
    }

    private static void RecordApplied(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int version,
        string name)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = """
            INSERT INTO SchemaVersions (Version, Name, AppliedAt)
            VALUES ($version, $name, $appliedAt)
            """;

        command.Parameters.AddWithValue("$version", version);
        command.Parameters.AddWithValue("$name", name);

        command.Parameters.AddWithValue(
            "$appliedAt",
            DateTime.UtcNow.ToString(
                "yyyy-MM-dd HH:mm:ss",
                CultureInfo.InvariantCulture
            )
        );

        command.ExecuteNonQuery();
    }

    private static void EnsureDoctorIdColumn(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        if (ColumnExists(
            connection,
            transaction,
            "Users",
            "DoctorId"))
        {
            return;
        }

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = """
            ALTER TABLE Users
            ADD COLUMN DoctorId INTEGER
            REFERENCES Doctors(DoctorId)
            ON DELETE RESTRICT
            """;

        command.ExecuteNonQuery();
    }

    private static void AddColumnIfMissing(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table,
        string column,
        string definition)
    {
        if (ColumnExists(connection, transaction, table, column))
        {
            return;
        }

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText =
            $"ALTER TABLE {table} ADD COLUMN {column} {definition}";

        command.ExecuteNonQuery();
    }

    private static bool ColumnExists(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table,
        string column)
    {
        return GetColumnType(connection, transaction, table, column) != null;
    }

    private static string? GetColumnType(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table,
        string column)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"PRAGMA table_info({table})";

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            if (reader.GetString(1).Equals(
                column,
                StringComparison.OrdinalIgnoreCase))
            {
                return reader.GetString(2);
            }
        }

        return null;
    }

    private static void ExecutePragma(SqliteConnection connection, string pragmaSql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = pragmaSql;
        command.ExecuteNonQuery();
    }

    private static void VerifyForeignKeys(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_key_check";
        using SqliteDataReader reader = command.ExecuteReader();
        if (reader.Read())
        {
            throw new InvalidOperationException(
                "Database migration failed foreign key integrity verification."
            );
        }
    }
}
