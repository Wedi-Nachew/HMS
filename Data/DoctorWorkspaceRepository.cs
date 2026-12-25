using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class DoctorWorkspaceRepository
{
    public List<Appointment> GetAppointments(int doctorId, AppUser? actingUser = null)
        => GetAppointmentsAsync(doctorId, actingUser).GetAwaiter().GetResult();

    public async Task<List<Appointment>> GetAppointmentsAsync(
        int doctorId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireDoctor(actingUser, doctorId);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT
                a.AppointmentId,
                a.PatientId,
                a.DoctorId,
                a.AppointmentDate,
                a.Reason,
                a.Status,
                p.FullName,
                d.FullName
            FROM Appointments a
            INNER JOIN Patients p
                ON a.PatientId = p.PatientId
            INNER JOIN Doctors d
                ON a.DoctorId = d.DoctorId
            WHERE a.DoctorId = $doctorId
            ORDER BY
                CASE
                    WHEN a.Status = '{AppointmentStatuses.Scheduled}' THEN 0
                    ELSE 1
                END,
                a.AppointmentDate DESC
            """;

        command.Parameters.AddWithValue("$doctorId", doctorId);

        List<Appointment> appointments = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            appointments.Add(new Appointment
            {
                AppointmentId = reader.GetInt32(0),
                PatientId = reader.GetInt32(1),
                DoctorId = reader.GetInt32(2),
                AppointmentDate = DateHelper.Parse(reader.GetString(3)),
                Reason = reader.GetString(4),
                Status = reader.GetString(5),
                PatientName = reader.GetString(6),
                DoctorName = reader.GetString(7)
            });
        }

        return appointments;
    }

    public List<LabOrder> GetLabOrders(int doctorId, AppUser? actingUser = null)
        => GetLabOrdersAsync(doctorId, actingUser).GetAwaiter().GetResult();

    public async Task<List<LabOrder>> GetLabOrdersAsync(
        int doctorId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireDoctor(actingUser, doctorId);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                l.LabOrderId,
                l.PatientId,
                l.DoctorId,
                l.AppointmentId,
                l.TestName,
                l.Instructions,
                l.OrderedAt,
                l.Status,
                p.FullName
            FROM LabOrders l
            INNER JOIN Patients p
                ON l.PatientId = p.PatientId
            WHERE l.DoctorId = $doctorId
            ORDER BY l.OrderedAt DESC
            """;

        command.Parameters.AddWithValue("$doctorId", doctorId);

        List<LabOrder> orders = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            orders.Add(new LabOrder
            {
                LabOrderId = reader.GetInt32(0),
                PatientId = reader.GetInt32(1),
                DoctorId = reader.GetInt32(2),
                AppointmentId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                TestName = reader.GetString(4),
                Instructions = reader.GetString(5),
                OrderedAt = DateHelper.Parse(reader.GetString(6)),
                Status = reader.GetString(7),
                PatientName = reader.GetString(8)
            });
        }

        return orders;
    }

    public List<ClinicalNote> GetClinicalNotes(
        int doctorId,
        int patientId,
        AppUser? actingUser = null)
        => GetClinicalNotesAsync(doctorId, patientId, actingUser).GetAwaiter().GetResult();

    public async Task<List<ClinicalNote>> GetClinicalNotesAsync(
        int doctorId,
        int patientId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireDoctor(actingUser, doctorId);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                NoteId,
                PatientId,
                DoctorId,
                AppointmentId,
                Notes,
                CreatedAt,
                CreatedByUserId,
                ModifiedByUserId,
                ModifiedAt
            FROM ClinicalNotes
            WHERE DoctorId = $doctorId
              AND PatientId = $patientId
            ORDER BY CreatedAt DESC
            """;

        command.Parameters.AddWithValue("$doctorId", doctorId);
        command.Parameters.AddWithValue("$patientId", patientId);

        List<ClinicalNote> notes = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            notes.Add(new ClinicalNote
            {
                NoteId = reader.GetInt32(0),
                PatientId = reader.GetInt32(1),
                DoctorId = reader.GetInt32(2),
                AppointmentId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                Notes = reader.GetString(4),
                CreatedAt = DateHelper.Parse(reader.GetString(5)),
                CreatedByUserId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                ModifiedByUserId = reader.IsDBNull(7) ? null : reader.GetInt32(7),
                ModifiedAt = reader.IsDBNull(8) ? null : DateHelper.ParseNullable(reader.GetString(8))
            });
        }

        return notes;
    }

    public void AddClinicalNote(
        int doctorId,
        int appointmentId,
        string notes,
        AppUser? actingUser = null)
        => AddClinicalNoteAsync(doctorId, appointmentId, notes, actingUser).GetAwaiter().GetResult();

    public async Task AddClinicalNoteAsync(
        int doctorId,
        int appointmentId,
        string notes,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireDoctor(actingUser, doctorId);

        if (string.IsNullOrWhiteSpace(notes))
        {
            throw new InvalidOperationException("Consultation notes cannot be empty.");
        }

        if (notes.Trim().Length > 10000)
        {
            throw new InvalidOperationException("Consultation notes cannot exceed 10,000 characters.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        int patientId = await GetAppointmentPatientAsync(
            connection,
            transaction,
            doctorId,
            appointmentId,
            cancellationToken
        );

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO ClinicalNotes
            (
                PatientId,
                DoctorId,
                AppointmentId,
                Notes,
                CreatedAt,
                CreatedByUserId
            )
            VALUES
            (
                $patientId,
                $doctorId,
                $appointmentId,
                $notes,
                $createdAt,
                $createdByUserId
            )
            RETURNING NoteId
            """;

        command.Parameters.AddWithValue("$patientId", patientId);
        command.Parameters.AddWithValue("$doctorId", doctorId);
        command.Parameters.AddWithValue("$appointmentId", appointmentId);
        command.Parameters.AddWithValue("$notes", notes.Trim());
        command.Parameters.AddWithValue("$createdAt", DateHelper.LocalNowString());
        command.Parameters.AddWithValue("$createdByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);

        int noteId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "ClinicalNoteCreated",
            "ClinicalNote",
            noteId,
            $"Added consultation note for patient #{patientId}.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void AddLabOrder(
        int doctorId,
        int appointmentId,
        string testName,
        string instructions,
        AppUser? actingUser = null)
        => AddLabOrderAsync(doctorId, appointmentId, testName, instructions, actingUser).GetAwaiter().GetResult();

    public async Task AddLabOrderAsync(
        int doctorId,
        int appointmentId,
        string testName,
        string instructions,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireDoctor(actingUser, doctorId);

        if (string.IsNullOrWhiteSpace(testName))
        {
            throw new InvalidOperationException("Please enter the laboratory test name.");
        }

        if (testName.Trim().Length > 150)
        {
            throw new InvalidOperationException("The test name cannot exceed 150 characters.");
        }

        if (instructions.Trim().Length > 2000)
        {
            throw new InvalidOperationException("Instructions cannot exceed 2,000 characters.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        int patientId = await GetAppointmentPatientAsync(
            connection,
            transaction,
            doctorId,
            appointmentId,
            cancellationToken
        );

        decimal testPrice = await GetLabTestPriceAsync(
            connection,
            transaction,
            testName,
            cancellationToken
        );

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            INSERT INTO LabOrders
            (
                PatientId,
                DoctorId,
                AppointmentId,
                TestName,
                Instructions,
                OrderedAt,
                Status
            )
            VALUES
            (
                $patientId,
                $doctorId,
                $appointmentId,
                $testName,
                $instructions,
                $orderedAt,
                '{LabOrderStatuses.Pending}'
            )
            RETURNING LabOrderId
            """;

        command.Parameters.AddWithValue("$patientId", patientId);
        command.Parameters.AddWithValue("$doctorId", doctorId);
        command.Parameters.AddWithValue("$appointmentId", appointmentId);
        command.Parameters.AddWithValue("$testName", testName.Trim());
        command.Parameters.AddWithValue("$instructions", instructions.Trim());
        command.Parameters.AddWithValue("$orderedAt", DateHelper.LocalNowString());

        int labOrderId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));

        if (testPrice > 0)
        {
            int billId = await CreateLabBillAsync(
                connection,
                transaction,
                patientId,
                labOrderId,
                testName.Trim(),
                testPrice,
                actor,
                cancellationToken
            );

            using SqliteCommand linkCommand = connection.CreateCommand();
            linkCommand.Transaction = transaction;
            linkCommand.CommandText = """
                UPDATE LabOrders
                SET BillId = $billId
                WHERE LabOrderId = $labOrderId
                """;
            linkCommand.Parameters.AddWithValue("$billId", billId);
            linkCommand.Parameters.AddWithValue("$labOrderId", labOrderId);
            await linkCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "LabOrderCreated",
            "LabOrder",
            labOrderId,
            $"Ordered {testName.Trim()}; " +
            (testPrice > 0 ? $"billed {testPrice:N2}." : "no catalogue price."),
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<decimal> GetLabTestPriceAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string testName,
        CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT Price
            FROM LabTests
            WHERE Name = $name COLLATE NOCASE
              AND IsActive = 1
            """;
        command.Parameters.AddWithValue("$name", testName.Trim());

        object? result = await command.ExecuteScalarAsync(cancellationToken);
        return result == null ? 0m : Money.FromDatabase(result);
    }

    private static async Task<int> CreateLabBillAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int patientId,
        int labOrderId,
        string testName,
        decimal price,
        AppUser actor,
        CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            INSERT INTO Bills
            (
                PatientId,
                Description,
                TotalAmount,
                BillDate,
                Status,
                IsVoided,
                CreatedByUserId,
                CreatedAt
            )
            VALUES
            (
                $patientId,
                $description,
                $totalAmount,
                $billDate,
                '{BillStatuses.Unpaid}',
                0,
                $createdByUserId,
                $createdAt
            )
            RETURNING BillId
            """;

        command.Parameters.AddWithValue("$patientId", patientId);
        command.Parameters.AddWithValue("$description", $"Laboratory test #{labOrderId}: {testName}");
        command.Parameters.AddWithValue("$totalAmount", Money.ToDatabase(price));
        command.Parameters.AddWithValue("$billDate", DateHelper.LocalNowString());
        command.Parameters.AddWithValue("$createdByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("$createdAt", DateHelper.UtcNowString());

        int billId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "BillCreated",
            "Bill",
            billId,
            $"Laboratory test bill for {price:N2}: {testName}",
            actor,
            cancellationToken
        );

        return billId;
    }

    public void MarkAppointmentCompleted(
        int doctorId,
        int appointmentId,
        AppUser? actingUser = null)
        => MarkAppointmentCompletedAsync(doctorId, appointmentId, actingUser).GetAwaiter().GetResult();

    public async Task MarkAppointmentCompletedAsync(
        int doctorId,
        int appointmentId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireDoctor(actingUser, doctorId);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            UPDATE Appointments
            SET
                Status = '{AppointmentStatuses.Completed}',
                ModifiedByUserId = $modifiedByUserId,
                ModifiedAt = $modifiedAt
            WHERE AppointmentId = $appointmentId
              AND DoctorId = $doctorId
              AND Status = '{AppointmentStatuses.Scheduled}'
            """;

        command.Parameters.AddWithValue("$modifiedByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("$modifiedAt", DateHelper.UtcNowString());
        command.Parameters.AddWithValue("$appointmentId", appointmentId);
        command.Parameters.AddWithValue("$doctorId", doctorId);

        int affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);

        if (affectedRows == 0)
        {
            throw new InvalidOperationException(
                "The appointment could not be completed. " +
                "It may no longer be scheduled or may not belong to your account."
            );
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "AppointmentCompleted",
            "Appointment",
            appointmentId,
            $"Doctor #{doctorId} marked appointment #{appointmentId} completed.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<int> GetAppointmentPatientAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int doctorId,
        int appointmentId,
        CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT PatientId, Status
            FROM Appointments
            WHERE AppointmentId = $appointmentId
              AND DoctorId = $doctorId
            """;

        command.Parameters.AddWithValue("$appointmentId", appointmentId);
        command.Parameters.AddWithValue("$doctorId", doctorId);

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("This appointment does not belong to your account.");
        }

        if (reader.GetString(1) == AppointmentStatuses.Cancelled)
        {
            throw new InvalidOperationException(
                "You cannot add notes or order tests for a cancelled appointment."
            );
        }

        return reader.GetInt32(0);
    }

    public LabResult? GetLabResult(
        int doctorId,
        int labOrderId,
        AppUser? actingUser = null)
        => GetLabResultAsync(doctorId, labOrderId, actingUser).GetAwaiter().GetResult();

    public async Task<LabResult?> GetLabResultAsync(
        int doctorId,
        int labOrderId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireDoctor(actingUser, doctorId);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                r.LabResultId,
                r.LabOrderId,
                r.ResultText,
                r.EnteredByUserId,
                r.ResultDate,
                p.FullName,
                d.FullName,
                l.TestName,
                u.FullName
            FROM LabResults r
            INNER JOIN LabOrders l
                ON r.LabOrderId = l.LabOrderId
            INNER JOIN Patients p
                ON l.PatientId = p.PatientId
            INNER JOIN Doctors d
                ON l.DoctorId = d.DoctorId
            INNER JOIN Users u
                ON r.EnteredByUserId = u.UserId
            WHERE r.LabOrderId = $labOrderId
              AND l.DoctorId = $doctorId
            """;

        command.Parameters.AddWithValue("$labOrderId", labOrderId);
        command.Parameters.AddWithValue("$doctorId", doctorId);

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new LabResult
        {
            LabResultId = reader.GetInt32(0),
            LabOrderId = reader.GetInt32(1),
            ResultText = reader.GetString(2),
            EnteredByUserId = reader.GetInt32(3),
            ResultDate = DateHelper.Parse(reader.GetString(4)),
            PatientName = reader.GetString(5),
            DoctorName = reader.GetString(6),
            TestName = reader.GetString(7),
            TechnicianName = reader.GetString(8)
        };
    }
}
