using HMS.Data;
using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;
using System.Data;
using System.IO.Compression;
using System.Text;

namespace HMS.Tests;

/// <summary>
/// Self-contained integration and unit test runner. Creates throwaway
/// databases, exercises migrations, security, money minor units, billing,
/// dispensing transactions, date helpers, reports and exports, then cleans up.
/// Run with:
///     dotnet run --project Tests/HMS.Tests.csproj
/// </summary>
internal static class Program
{
    private const string InitialAdminPassword = "Admin@123";
    private const string NewAdminPassword = "Admin@2026!";

    private static int failures;
    private static int patientId;
    private static int doctorId;
    private static int billId;
    private static int firstPaymentId;
    private static string testFolder = string.Empty;
    private static string mainDbPath = string.Empty;

    private static async Task<int> Main()
    {
        testFolder = Path.Combine(
            Path.GetTempPath(),
            "hms-tests",
            Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(testFolder);
        mainDbPath = Path.Combine(testFolder, "hms.db");

        try
        {
            Run("database migrations", () => TestMigrations(mainDbPath));
            Run("no hardcoded production default password", TestNoHardcodedDefaultAdmin);
            Run("default administrator", TestDefaultAdministrator);
            Run("password policy", TestPasswordPolicy);
            Run("date parsing and formatting", TestDateHelper);
            Run("money minor units and billing rules", TestMoneyAndBillingRules);
            Run("authorization (service and repository)", TestAuthorization);
            await RunAsync("billing flow, void and refund", TestBillingFlowAndVoidRefundAsync);
            await RunAsync("prescription dispensing transaction", TestPrescriptionDispensingAsync);
            Run("audit trail and user tracking", TestAuditTrail);
            Run("migration idempotence", TestMigrationIdempotence);
            Run("legacy REAL money and date migration", TestLegacyMigration);
            await RunAsync("reports and PDF/Excel/CSV export", TestReportsAndExportsAsync);
            Run("configuration loading", TestConfigurationLoading);
        }
        catch (Exception ex)
        {
            failures++;
            Console.WriteLine($"FATAL: {ex}");
        }
        finally
        {
            AppSession.End();
            Database.ResetDatabaseLocation();

            try
            {
                Directory.Delete(testFolder, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        Console.WriteLine();
        Console.WriteLine(
            failures == 0
                ? "All tests passed."
                : $"{failures} test(s) failed."
        );

        return failures == 0 ? 0 : 1;
    }

    private static void TestMigrations(string databasePath)
    {
        Database.Initialize(databasePath, InitialAdminPassword);
        DatabaseMigrations.Apply();

        Assert(File.Exists(databasePath), "database file was created");
        AssertEqual(9L, Count("SchemaVersions"), "migration count");

        DatabaseMigrations.Apply();

        AssertEqual(
            9L,
            Count("SchemaVersions"),
            "rerunning migrations does not duplicate versions"
        );
    }

    private static void TestNoHardcodedDefaultAdmin()
    {
        string isolatedDb = Path.Combine(testFolder, "no-default-admin.db");
        string? prevEnv = Environment.GetEnvironmentVariable("HMS_INITIAL_ADMIN_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("HMS_INITIAL_ADMIN_PASSWORD", null);
            AppConfig.Reload();

            Database.Initialize(isolatedDb, initialAdminPassword: null);
            DatabaseMigrations.Apply();

            Assert(!Database.HasAnyAdministrator(), "no admin is seeded without explicit configuration");
            Assert(new AuthService().Authenticate("admin", "Admin@123") == null, "hardcoded Admin@123 does not exist");
        }
        finally
        {
            Environment.SetEnvironmentVariable("HMS_INITIAL_ADMIN_PASSWORD", prevEnv);
            AppConfig.Reload();
            Database.UseDatabase(mainDbPath);
        }
    }

    private static void TestDefaultAdministrator()
    {
        AuthService auth = new();

        AppUser? admin = auth.Authenticate("admin", InitialAdminPassword);

        Assert(admin != null, "seeded administrator can sign in");
        Assert(admin!.MustChangePassword, "seeded administrator must change the default password");

        AppSession.Start(admin);
        auth.ChangePassword(admin.UserId, NewAdminPassword);
        AppSession.End();

        Assert(auth.Authenticate("admin", InitialAdminPassword) == null, "the old default password stops working");

        AppUser? updated = auth.Authenticate("admin", NewAdminPassword);

        Assert(updated != null, "the new password works");
        Assert(!updated!.MustChangePassword, "the password change flag is cleared");
    }

    private static void TestPasswordPolicy()
    {
        Assert(!PasswordPolicy.IsValid("short"), "short passwords fail");
        Assert(!PasswordPolicy.IsValid("alllowercase1!"), "passwords without uppercase letters fail");
        Assert(!PasswordPolicy.IsValid("ALLUPPERCASE1!"), "passwords without lowercase letters fail");
        Assert(!PasswordPolicy.IsValid("NoNumberHere!"), "passwords without numbers fail");
        Assert(!PasswordPolicy.IsValid("NoSymbol123"), "passwords without symbols fail");
        Assert(!PasswordPolicy.IsValid(" Strong@123 "), "passwords with leading/trailing spaces fail");
        Assert(PasswordPolicy.IsValid("Strong@123"), "a compliant password passes");
    }

    private static void TestDateHelper()
    {
        DateTime dt = new(2026, 3, 15, 14, 30, 5);
        AssertEqual("2026-03-15 14:30:05", DateHelper.ToTimestampString(dt), "canonical timestamp format");
        AssertEqual("2026-03-15", DateHelper.ToDateOnlyString(dt), "canonical date-only format");
        AssertEqual(dt, DateHelper.Parse("2026-03-15 14:30:05"), "parse canonical timestamp");
        AssertEqual(new DateTime(2026, 3, 15), DateHelper.Parse("2026-03-15"), "parse date-only string");
        AssertEqual(new DateTime(2026, 3, 15), DateHelper.Parse("15/03/2026"), "parse dd/MM/yyyy");
        Assert(DateHelper.ParseNullable(null) == null, "nullable date returns null for null");
        Expect<FormatException>(() => DateHelper.Parse("not-a-date"), "invalid date throws FormatException");
    }

    private static void TestMoneyAndBillingRules()
    {
        AssertEqual(10001L, Money.ToCents(100.005m), "rounds half away from zero to minor units");
        AssertEqual(100.01m, Money.FromCents(10001L), "converts minor units back to decimal");
        AssertEqual(0m, Money.FromDatabase(DBNull.Value), "DBNull maps to zero");
        AssertEqual(40.00m, Money.FromDatabase(4000L), "long cents maps to decimal");
        AssertEqual(4000L, Money.ToDatabase(40.004m), "decimal rounds to long cents");

        AssertEqual(BillStatuses.Unpaid, BillingRules.CalculateStatus(100m, 0m), "0 paid is Unpaid");
        AssertEqual(BillStatuses.PartiallyPaid, BillingRules.CalculateStatus(100m, 40m), "partial paid is Partially Paid");
        AssertEqual(BillStatuses.Paid, BillingRules.CalculateStatus(100m, 100m), "full paid is Paid");
        AssertEqual(60m, BillingRules.Balance(100m, 40m), "balance calculation");
        AssertEqual(0m, BillingRules.Balance(100m, 120m), "balance clamps at zero");
    }

    private static void TestAuthorization()
    {
        AppSession.End();

        Expect<UnauthorizedAccessException>(
            () => new BillingRepository().GetAllBills(),
            "billing repository rejects anonymous callers"
        );

        Expect<UnauthorizedAccessException>(
            () => new PatientService(null).GetAllAsync().GetAwaiter().GetResult(),
            "patient service rejects anonymous callers"
        );

        AppUser pharmacist = new()
        {
            UserId = 999,
            Username = "pharmacist",
            FullName = "Test Pharmacist",
            Role = UserRoles.Pharmacist
        };

        Expect<UnauthorizedAccessException>(
            () => new BillingService(pharmacist).GetAllBillsAsync().GetAwaiter().GetResult(),
            "billing service rejects pharmacist role via scoped user"
        );

        Expect<UnauthorizedAccessException>(
            () => new UserService(pharmacist).GetAllAsync().GetAwaiter().GetResult(),
            "user service rejects non-administrators"
        );

        Expect<UnauthorizedAccessException>(
            () => new ReportsService(pharmacist).GetSummaryAsync(DateTime.Today, DateTime.Today).GetAwaiter().GetResult(),
            "reports service rejects non-administrators"
        );

        AppUser doctorUser = new()
        {
            UserId = 998,
            Username = "drtest",
            FullName = "Dr. Test",
            Role = UserRoles.Doctor,
            DoctorId = 50
        };

        Expect<UnauthorizedAccessException>(
            () => new DoctorWorkspaceRepository().GetAppointments(99, doctorUser),
            "doctor workspace enforces ownership on doctorId"
        );

        AppSession.End();
    }

    private static async Task TestBillingFlowAndVoidRefundAsync()
    {
        AppUser admin = LoginAdministrator();
        AppSession.Start(admin);

        patientId = InsertPatient("Test Patient");
        BillingService billingService = new(admin);

        Bill bill = new()
        {
            PatientId = patientId,
            Description = "Consultation",
            TotalAmount = 100.005m,
            BillDate = DateTime.Today
        };

        await billingService.AddBillAsync(bill);
        billId = bill.BillId;

        Assert(billId > 0, "bill was created");

        // Verify raw SQLite storage is integer minor units (cents = 10001).
        long rawCents = ScalarLong($"SELECT TotalAmount FROM Bills WHERE BillId = {billId}");
        AssertEqual(10001L, rawCents, "bill total is stored in integer cents");

        Bill? loaded = await billingService.GetBillAsync(billId);
        Assert(loaded != null, "bill can be read back");
        AssertEqual(100.01m, loaded!.TotalAmount, "bill amount is rounded");
        AssertEqual(BillStatuses.Unpaid, loaded.Status, "new bill is unpaid");
        AssertEqual(admin.UserId, loaded.CreatedByUserId, "bill tracks CreatedByUserId");

        Payment firstPayment = new()
        {
            BillId = billId,
            Amount = 40.004m,
            PaymentDate = DateTime.Today,
            PaymentMethod = "Cash"
        };

        await billingService.AddPaymentAsync(firstPayment);
        firstPaymentId = firstPayment.PaymentId;

        loaded = await billingService.GetBillAsync(billId);
        AssertEqual(40.00m, loaded!.TotalPaid, "partial payment is rounded");
        AssertEqual(BillStatuses.PartiallyPaid, loaded.Status, "partial payment updates status");

        Payment finalPayment = new()
        {
            BillId = billId,
            Amount = 60.01m,
            PaymentDate = DateTime.Today,
            PaymentMethod = "Card"
        };

        await billingService.AddPaymentAsync(finalPayment);
        loaded = await billingService.GetBillAsync(billId);
        AssertEqual(100.01m, loaded!.TotalPaid, "full amount is paid");
        AssertEqual(BillStatuses.Paid, loaded.Status, "full payment marks bill paid");

        await ExpectAsync<InvalidOperationException>(
            () => billingService.AddPaymentAsync(new Payment
            {
                BillId = billId,
                Amount = 1m,
                PaymentDate = DateTime.Today,
                PaymentMethod = "Cash"
            }),
            "overpaying a settled bill is rejected"
        );

        // Void first payment
        await billingService.VoidPaymentAsync(firstPaymentId, "Recorded against wrong bill");
        loaded = await billingService.GetBillAsync(billId);
        AssertEqual(60.01m, loaded!.TotalPaid, "voided payments are excluded from paid totals");
        AssertEqual(BillStatuses.PartiallyPaid, loaded.Status, "voiding recalculates status");

        List<Payment> payments = await billingService.GetPaymentsAsync(billId);
        AssertEqual(2, payments.Count, "voided payments stay in history");
        Payment voided = payments.Single(p => p.PaymentId == firstPaymentId);
        Assert(voided.IsVoided, "payment is marked voided");
        Assert(voided.VoidReason.Contains("wrong bill"), "void reason is stored");

        await ExpectAsync<InvalidOperationException>(
            () => billingService.UpdatePaymentAsync(voided),
            "voided payments cannot be edited"
        );

        await ExpectAsync<InvalidOperationException>(
            () => billingService.DeleteBillAsync(billId),
            "bills with payment history cannot be deleted"
        );

        // Issue partial refund on remaining 60.01 paid
        await billingService.RecordRefundAsync(billId, 10.01m, "Cash", "Overcharge adjustment", finalPayment.PaymentId);
        loaded = await billingService.GetBillAsync(billId);
        AssertEqual(50.00m, loaded!.TotalPaid, "refund reduces net paid");
        AssertEqual(BillStatuses.PartiallyPaid, loaded.Status, "refund updates bill status");

        await ExpectAsync<InvalidOperationException>(
            () => billingService.RecordRefundAsync(billId, 60.00m, "Cash", "Too much"),
            "refund exceeding net paid is rejected"
        );

        // Soft-void unpaid bill
        Bill voidableBill = new()
        {
            PatientId = patientId,
            Description = "Duplicate charge",
            TotalAmount = 25.00m,
            BillDate = DateTime.Today
        };
        await billingService.AddBillAsync(voidableBill);
        await billingService.VoidBillAsync(voidableBill.BillId, "Entered twice");
        Bill? voidedBill = await billingService.GetBillAsync(voidableBill.BillId);
        Assert(voidedBill != null && voidedBill.IsVoided, "bill is soft-voided rather than hard deleted");
        AssertEqual(BillStatuses.Voided, voidedBill!.Status, "voided bill status");
    }

    private static async Task TestPrescriptionDispensingAsync()
    {
        AppUser admin = LoginAdministrator();
        int deptId = InsertDepartment("CardiologyTest");
        doctorId = InsertDoctor("Dr. Heart", deptId);
        int appointmentId = InsertAppointment(patientId, doctorId, DateTime.Today.AddHours(10));

        // Create doctor user and pharmacist user
        UserService userService = new(admin);
        AppUser doctorAccount = new()
        {
            Username = "drheart",
            FullName = "Dr. Heart",
            Role = UserRoles.Doctor,
            DoctorId = doctorId
        };
        await userService.AddAsync(doctorAccount, "Doctor@123!");

        AppUser pharmaAccount = new()
        {
            Username = "pharma1",
            FullName = "Test Pharmacist",
            Role = UserRoles.Pharmacist
        };
        await userService.AddAsync(pharmaAccount, "Pharma@123!");

        // Add medication stock = 5
        Medication med = new()
        {
            Name = "Amoxicillin 500mg",
            Category = "Antibiotic",
            Unit = "Capsule",
            StockQuantity = 5,
            ReorderLevel = 2,
            UnitPrice = 2.50m,
            IsActive = true
        };
        await new MedicationRepository().AddAsync(med, pharmaAccount);

        // Doctor creates prescription for qty 3
        DoctorWorkspaceService docService = new(doctorAccount);
        await docService.CreatePrescriptionAsync(
            appointmentId,
            "Take after meals",
            [
                new PrescriptionItem
                {
                    MedicationName = "Amoxicillin 500mg",
                    Dosage = "500mg",
                    Frequency = "TID",
                    Duration = "1 day",
                    Quantity = 3,
                    Instructions = "With food"
                }
            ]
        );

        PharmacyService pharmacyService = new(pharmaAccount);
        List<Prescription> queue = await pharmacyService.GetAllPrescriptionsAsync();
        Prescription rx = queue.First(p => p.Status == PrescriptionStatuses.Pending);
        List<PrescriptionItem> items = await pharmacyService.GetPrescriptionItemsAsync(rx.PrescriptionId);

        int rxBillId = await pharmacyService.DispensePrescriptionAsync(
            rx.PrescriptionId,
            new Dictionary<int, decimal> { [items[0].PrescriptionItemId] = 2.50m }
        );

        Assert(rxBillId > 0, "dispensing created a bill");
        Medication? updatedMed = await pharmacyService.GetMedicationByNameAsync("Amoxicillin 500mg");
        AssertEqual(2, updatedMed!.StockQuantity, "stock was atomically deducted from 5 to 2");

        long rxBillCents = ScalarLong($"SELECT TotalAmount FROM Bills WHERE BillId = {rxBillId}");
        AssertEqual(750L, rxBillCents, "prescription bill stored as 750 cents (7.50)");

        // Create second prescription for qty 10 (> remaining stock 2) -> must roll back
        await docService.CreatePrescriptionAsync(
            appointmentId,
            "Second rx",
            [
                new PrescriptionItem
                {
                    MedicationName = "Amoxicillin 500mg",
                    Dosage = "500mg",
                    Frequency = "TID",
                    Duration = "3 days",
                    Quantity = 10,
                    Instructions = ""
                }
            ]
        );

        queue = await pharmacyService.GetAllPrescriptionsAsync();
        Prescription rx2 = queue.First(p => p.Status == PrescriptionStatuses.Pending && p.PrescriptionId != rx.PrescriptionId);
        List<PrescriptionItem> items2 = await pharmacyService.GetPrescriptionItemsAsync(rx2.PrescriptionId);

        long billCountBefore = Count("Bills");
        await ExpectAsync<InvalidOperationException>(
            () => pharmacyService.DispensePrescriptionAsync(
                rx2.PrescriptionId,
                new Dictionary<int, decimal> { [items2[0].PrescriptionItemId] = 2.50m }
            ),
            "dispensing exceeding stock fails and rolls back"
        );

        AssertEqual(billCountBefore, Count("Bills"), "no bill was created on rolled-back dispensing");
        AssertEqual(2, (await pharmacyService.GetMedicationByNameAsync("Amoxicillin 500mg"))!.StockQuantity, "stock remained untouched");
    }

    private static void TestAuditTrail()
    {
        Assert(Count("AuditLog") >= 6, "sensitive actions were written to the audit log");
        Assert(CountWhere("AuditLog", "Action = 'PaymentVoided'") == 1, "payment void was audited");
        Assert(CountWhere("AuditLog", "Action = 'PaymentRefunded'") == 1, "payment refund was audited");
        Assert(CountWhere("AuditLog", "Action = 'PaymentRecorded'") == 2, "payments were audited");
        Assert(CountWhere("AuditLog", "Action = 'BillVoided'") == 1, "bill void was audited");
        Assert(CountWhere("AuditLog", "Action = 'PrescriptionDispensed'") == 1, "prescription dispensing was audited");
        Assert(CountWhere("AuditLog", "Action = 'PasswordChanged'") == 1, "password change was audited");
    }

    private static void TestMigrationIdempotence()
    {
        DatabaseMigrations.Apply();
        AssertEqual(9L, Count("SchemaVersions"), "migrations remain idempotent");
        AssertEqual(1L, CountWhere("Users", "Username = 'admin'"), "the administrator is not duplicated");
    }

    private static void TestLegacyMigration()
    {
        string legacyDb = Path.Combine(testFolder, "legacy.db");
        Database.UseDatabase(legacyDb);

        using (SqliteConnection conn = Database.GetConnection())
        {
            conn.Open();
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE Users (
                    UserId INTEGER PRIMARY KEY AUTOINCREMENT,
                    Username TEXT NOT NULL UNIQUE,
                    PasswordHash TEXT NOT NULL,
                    PasswordSalt TEXT NOT NULL,
                    FullName TEXT NOT NULL,
                    Role TEXT NOT NULL DEFAULT 'Admin',
                    CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
                );
                CREATE TABLE Departments (DepartmentId INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE, Description TEXT);
                CREATE TABLE Doctors (DoctorId INTEGER PRIMARY KEY AUTOINCREMENT, FullName TEXT NOT NULL, Gender TEXT NOT NULL, Specialization TEXT NOT NULL, Phone TEXT NOT NULL, Email TEXT, DepartmentId INTEGER NOT NULL);
                CREATE TABLE Patients (PatientId INTEGER PRIMARY KEY AUTOINCREMENT, FullName TEXT NOT NULL, Gender TEXT NOT NULL, DateOfBirth TEXT NOT NULL, Phone TEXT NOT NULL, Address TEXT NOT NULL, BloodGroup TEXT, CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
                CREATE TABLE Appointments (AppointmentId INTEGER PRIMARY KEY AUTOINCREMENT, PatientId INTEGER NOT NULL, DoctorId INTEGER NOT NULL, AppointmentDate TEXT NOT NULL, Reason TEXT NOT NULL, Status TEXT NOT NULL DEFAULT 'Scheduled');
                CREATE TABLE Admissions (AdmissionId INTEGER PRIMARY KEY AUTOINCREMENT, PatientId INTEGER NOT NULL, AdmissionDate TEXT NOT NULL, DischargeDate TEXT, Ward TEXT NOT NULL, RoomNumber TEXT NOT NULL, Status TEXT NOT NULL DEFAULT 'Admitted');
                CREATE TABLE Bills (BillId INTEGER PRIMARY KEY AUTOINCREMENT, PatientId INTEGER NOT NULL, Description TEXT NOT NULL, TotalAmount REAL NOT NULL, BillDate TEXT NOT NULL, Status TEXT NOT NULL DEFAULT 'Unpaid');
                CREATE TABLE Payments (PaymentId INTEGER PRIMARY KEY AUTOINCREMENT, BillId INTEGER NOT NULL, Amount REAL NOT NULL, PaymentDate TEXT NOT NULL, PaymentMethod TEXT NOT NULL);

                INSERT INTO Patients (FullName, Gender, DateOfBirth, Phone, Address) VALUES ('Legacy Patient', 'Female', '1985-05-20', '111', 'Addr');
                INSERT INTO Bills (PatientId, Description, TotalAmount, BillDate, Status) VALUES (1, 'Legacy Bill', 123.45, '2026-01-15', 'Partially Paid');
                INSERT INTO Payments (BillId, Amount, PaymentDate, PaymentMethod) VALUES (1, 23.45, '2026-01-16', 'Cash');
                """;
            cmd.ExecuteNonQuery();
        }

        DatabaseMigrations.Apply();

        long migratedBillCents = ScalarLong("SELECT TotalAmount FROM Bills WHERE BillId = 1");
        long migratedPayCents = ScalarLong("SELECT Amount FROM Payments WHERE PaymentId = 1");
        AssertEqual(12345L, migratedBillCents, "legacy REAL bill migrated to integer cents");
        AssertEqual(2345L, migratedPayCents, "legacy REAL payment migrated to integer cents");

        string normalizedDate = ScalarString("SELECT BillDate FROM Bills WHERE BillId = 1");
        AssertEqual("2026-01-15 00:00:00", normalizedDate, "legacy date-only BillDate normalized to canonical timestamp");

        Database.UseDatabase(mainDbPath);
    }

    private static async Task TestReportsAndExportsAsync()
    {
        AppUser admin = LoginAdministrator();
        AppSession.Start(admin);

        // Create a lab order and complete it so Lab Turnaround Time & Revenue reports have data.
        int appointmentId = InsertAppointment(patientId, doctorId, DateTime.Today.AddHours(9));
        int labOrderId = InsertCompletedLabOrder(patientId, doctorId, appointmentId, admin.UserId);
        Assert(labOrderId > 0, "lab order created for report verification");

        ReportsService reportsService = new(admin);
        DateTime start = DateTime.Today.AddDays(-7);
        DateTime end = DateTime.Today;

        ReportSummary summary = await reportsService.GetSummaryAsync(start, end);
        Assert(summary.TotalPatients >= 1, "summary counts patients");
        Assert(summary.BilledInPeriod > 0m, "summary totals billed in period");
        Assert(summary.CollectedInPeriod > 0m, "summary totals net collected in period");
        Assert(summary.AverageLabTurnaroundHours.HasValue, "summary computes average lab turnaround");

        foreach (string reportType in ReportTypes.All)
        {
            DataTable table = await reportsService.GetReportDataAsync(reportType, start, end);
            Assert(table.Columns.Count > 0, $"report '{reportType}' returned columns");

            if (reportType is ReportTypes.AgingReceivables or
                ReportTypes.RevenueByDepartment or
                ReportTypes.RevenueByDoctor or
                ReportTypes.DailyCashReconciliation or
                ReportTypes.LabTurnaroundTime)
            {
                Assert(table.Rows.Count > 0, $"new report '{reportType}' returned rows");
            }
        }

        DataTable agingTable = await reportsService.GetReportDataAsync(ReportTypes.AgingReceivables, start, end);

        string csvPath = Path.Combine(testFolder, "aging.csv");
        ReportExporter.ExportToCsv(agingTable, csvPath);
        Assert(File.Exists(csvPath) && File.ReadAllText(csvPath).Contains("Aging Bucket"), "CSV export contains headers");

        string xlsxPath = Path.Combine(testFolder, "aging.xlsx");
        ReportExporter.ExportToExcel(agingTable, ReportTypes.AgingReceivables, start, end, xlsxPath);
        Assert(File.Exists(xlsxPath), "Excel file created");
        using (ZipArchive zip = ZipFile.OpenRead(xlsxPath))
        {
            Assert(zip.GetEntry("xl/workbook.xml") != null, "XLSX contains xl/workbook.xml");
            Assert(zip.GetEntry("xl/worksheets/sheet1.xml") != null, "XLSX contains xl/worksheets/sheet1.xml");
        }

        string pdfPath = Path.Combine(testFolder, "aging.pdf");
        ReportExporter.ExportToPdf(agingTable, ReportTypes.AgingReceivables, start, end, pdfPath);
        byte[] pdfBytes = File.ReadAllBytes(pdfPath);
        string pdfText = Encoding.ASCII.GetString(pdfBytes);
        Assert(pdfText.StartsWith("%PDF-1.4"), "PDF starts with %PDF-1.4");
        Assert(pdfText.TrimEnd().EndsWith("%%EOF"), "PDF ends with %%EOF");
        Assert(pdfText.Contains("MEDCARE HMS"), "PDF contains report header text");
    }

    private static void TestConfigurationLoading()
    {
        string cfgPath = Path.Combine(testFolder, "appsettings.json");
        string customDb = Path.Combine(testFolder, "configured.db");
        File.WriteAllText(cfgPath, $$"""
            {
              "Database": { "Path": "{{customDb.Replace("\\", "\\\\")}}" },
              "Logging": { "Directory": "{{testFolder.Replace("\\", "\\\\")}}" }
            }
            """);

        AppConfig cfg = AppConfig.Load(cfgPath);
        AssertEqual(Path.GetFullPath(customDb), cfg.DatabasePath, "AppConfig reads Database.Path");
        AssertEqual(Path.GetFullPath(testFolder), cfg.LogDirectory, "AppConfig reads Logging.Directory");
    }

    private static AppUser LoginAdministrator()
    {
        AppUser? admin = new AuthService().Authenticate("admin", NewAdminPassword);
        return admin ?? throw new InvalidOperationException("Test administrator could not sign in.");
    }

    private static int InsertPatient(string name)
    {
        using SqliteConnection connection = Database.GetConnection();
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Patients
                (FullName, Gender, DateOfBirth, Phone, Address, BloodGroup)
            VALUES
                ($name, 'Other', '1990-01-01', '000', 'Test', 'Unknown')
            RETURNING PatientId
            """;
        command.Parameters.AddWithValue("$name", name);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static int InsertDepartment(string name)
    {
        using SqliteConnection connection = Database.GetConnection();
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Departments (Name) VALUES ($name) RETURNING DepartmentId";
        command.Parameters.AddWithValue("$name", name);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static int InsertDoctor(string name, int deptId)
    {
        using SqliteConnection connection = Database.GetConnection();
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Doctors (FullName, Gender, Specialization, Phone, Email, DepartmentId)
            VALUES ($name, 'Male', 'Cardiology', '555', 'doc@test.local', $deptId)
            RETURNING DoctorId
            """;
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$deptId", deptId);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static int InsertAppointment(int patId, int docId, DateTime when)
    {
        using SqliteConnection connection = Database.GetConnection();
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Appointments (PatientId, DoctorId, AppointmentDate, Reason, Status)
            VALUES ($patId, $docId, $when, 'Checkup', 'Scheduled')
            RETURNING AppointmentId
            """;
        command.Parameters.AddWithValue("$patId", patId);
        command.Parameters.AddWithValue("$docId", docId);
        command.Parameters.AddWithValue("$when", DateHelper.ToTimestampString(when));
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static int InsertCompletedLabOrder(int patId, int docId, int apptId, int techUserId)
    {
        using SqliteConnection connection = Database.GetConnection();
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        string ordered = DateHelper.ToTimestampString(DateTime.Now.AddHours(-3));
        string resultDate = DateHelper.ToTimestampString(DateTime.Now.AddHours(-1));
        command.CommandText = """
            INSERT INTO LabOrders (PatientId, DoctorId, AppointmentId, TestName, Instructions, OrderedAt, Status)
            VALUES ($patId, $docId, $apptId, 'Complete Blood Count', 'Fasting', $ordered, 'Completed')
            RETURNING LabOrderId
            """;
        command.Parameters.AddWithValue("$patId", patId);
        command.Parameters.AddWithValue("$docId", docId);
        command.Parameters.AddWithValue("$apptId", apptId);
        command.Parameters.AddWithValue("$ordered", ordered);
        int orderId = Convert.ToInt32(command.ExecuteScalar());

        using SqliteCommand res = connection.CreateCommand();
        res.CommandText = """
            INSERT INTO LabResults (LabOrderId, ResultText, EnteredByUserId, ResultDate)
            VALUES ($orderId, 'Normal', $userId, $resDate)
            """;
        res.Parameters.AddWithValue("$orderId", orderId);
        res.Parameters.AddWithValue("$userId", techUserId);
        res.Parameters.AddWithValue("$resDate", resultDate);
        res.ExecuteNonQuery();

        return orderId;
    }

    private static long ScalarLong(string sql)
    {
        using SqliteConnection connection = Database.GetConnection();
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private static string ScalarString(string sql)
    {
        using SqliteConnection connection = Database.GetConnection();
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(command.ExecuteScalar()) ?? string.Empty;
    }

    private static long Count(string table) => CountWhere(table, "");

    private static long CountWhere(string table, string predicate)
    {
        using SqliteConnection connection = Database.GetConnection();
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {table}";

        if (!string.IsNullOrWhiteSpace(predicate))
        {
            command.CommandText += $" WHERE {predicate}";
        }

        return Convert.ToInt64(command.ExecuteScalar());
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            Console.WriteLine($"PASS  {name}");
        }
        catch (Exception ex)
        {
            failures++;
            Console.WriteLine($"FAIL  {name}: {ex.Message}");
        }
    }

    private static async Task RunAsync(string name, Func<Task> test)
    {
        try
        {
            await test();
            Console.WriteLine($"PASS  {name}");
        }
        catch (Exception ex)
        {
            failures++;
            Console.WriteLine($"FAIL  {name}: {ex.Message}");
        }
    }

    private static void Expect<TException>(Action action, string description)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"{description}: expected {typeof(TException).Name} but got {ex.GetType().Name}.",
                ex
            );
        }

        throw new InvalidOperationException(
            $"{description}: expected {typeof(TException).Name}, but no exception was thrown."
        );
    }

    private static async Task ExpectAsync<TException>(Func<Task> action, string description)
        where TException : Exception
    {
        try
        {
            await action();
        }
        catch (TException)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"{description}: expected {typeof(TException).Name} but got {ex.GetType().Name}.",
                ex
            );
        }

        throw new InvalidOperationException(
            $"{description}: expected {typeof(TException).Name}, but no exception was thrown."
        );
    }

    private static void Assert(bool condition, string description)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Assertion failed: {description}.");
        }
    }

    private static void AssertEqual<T>(T expected, T actual, string description)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException(
                $"Assertion failed: {description}. Expected '{expected}', got '{actual}'."
            );
        }
    }
}
