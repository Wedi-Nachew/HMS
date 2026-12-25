using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class DoctorPrescriptionRepository
{
    public List<Prescription> GetByDoctor(int doctorId, AppUser? actingUser = null)
        => GetByDoctorAsync(doctorId, actingUser).GetAwaiter().GetResult();

    public async Task<List<Prescription>> GetByDoctorAsync(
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
                pr.PrescriptionId,
                pr.PatientId,
                pr.DoctorId,
                pr.AppointmentId,
                pr.PrescriptionDate,
                pr.Notes,
                pr.Status,
                pr.BillId,
                p.FullName AS PatientName
            FROM Prescriptions pr
            INNER JOIN Patients p
                ON pr.PatientId = p.PatientId
            WHERE pr.DoctorId = $doctorId
            ORDER BY pr.PrescriptionDate DESC
            """;

        command.Parameters.AddWithValue("$doctorId", doctorId);

        List<Prescription> prescriptions = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            prescriptions.Add(new Prescription
            {
                PrescriptionId = reader.GetInt32(0),
                PatientId = reader.GetInt32(1),
                DoctorId = reader.GetInt32(2),
                AppointmentId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                PrescriptionDate = DateHelper.Parse(reader.GetString(4)),
                Notes = reader.GetString(5),
                Status = reader.GetString(6),
                BillId = reader.IsDBNull(7) ? null : reader.GetInt32(7),
                PatientName = reader.GetString(8)
            });
        }

        return prescriptions;
    }

    public List<PrescriptionItem> GetItems(int prescriptionId, AppUser? actingUser = null)
        => GetItemsAsync(prescriptionId, actingUser).GetAwaiter().GetResult();

    public async Task<List<PrescriptionItem>> GetItemsAsync(
        int prescriptionId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Doctor,
            UserRoles.Pharmacist
        );

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        if (actor.Role == UserRoles.Doctor)
        {
            using SqliteCommand ownerCmd = connection.CreateCommand();
            ownerCmd.CommandText = "SELECT DoctorId FROM Prescriptions WHERE PrescriptionId = $id";
            ownerCmd.Parameters.AddWithValue("$id", prescriptionId);
            object? docIdObj = await ownerCmd.ExecuteScalarAsync(cancellationToken);
            if (docIdObj == null || Convert.ToInt32(docIdObj) != actor.DoctorId)
            {
                throw new UnauthorizedAccessException("You can only view your own prescriptions.");
            }
        }

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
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
                UnitPrice
            FROM PrescriptionItems
            WHERE PrescriptionId = $prescriptionId
            ORDER BY PrescriptionItemId
            """;

        command.Parameters.AddWithValue("$prescriptionId", prescriptionId);

        List<PrescriptionItem> items = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new PrescriptionItem
            {
                PrescriptionItemId = reader.GetInt32(0),
                PrescriptionId = reader.GetInt32(1),
                MedicationName = reader.GetString(2),
                Dosage = reader.GetString(3),
                Frequency = reader.GetString(4),
                Duration = reader.GetString(5),
                Quantity = reader.GetInt32(6),
                Instructions = reader.GetString(7),
                DispensedQuantity = reader.GetInt32(8),
                UnitPrice = reader.IsDBNull(9) ? null : Money.FromDatabase(reader.GetValue(9))
            });
        }

        return items;
    }

    public void CreatePrescription(
        int doctorId,
        int appointmentId,
        string notes,
        List<PrescriptionItem> items,
        AppUser? actingUser = null)
        => CreatePrescriptionAsync(doctorId, appointmentId, notes, items, actingUser).GetAwaiter().GetResult();

    public async Task CreatePrescriptionAsync(
        int doctorId,
        int appointmentId,
        string notes,
        List<PrescriptionItem> items,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireDoctor(actingUser, doctorId);

        if (items.Count == 0)
        {
            throw new InvalidOperationException("A prescription must contain at least one medication.");
        }

        if (notes.Trim().Length > 2000)
        {
            throw new InvalidOperationException("Prescription notes cannot exceed 2,000 characters.");
        }

        foreach (PrescriptionItem item in items)
        {
            if (string.IsNullOrWhiteSpace(item.MedicationName) ||
                string.IsNullOrWhiteSpace(item.Dosage) ||
                string.IsNullOrWhiteSpace(item.Frequency) ||
                string.IsNullOrWhiteSpace(item.Duration) ||
                item.Quantity <= 0)
            {
                throw new InvalidOperationException(
                    "Every medication requires a name, dosage, frequency, duration, and valid quantity."
                );
            }

            if (item.MedicationName.Length > 150 ||
                item.Dosage.Length > 100 ||
                item.Frequency.Length > 100 ||
                item.Duration.Length > 100 ||
                item.Instructions.Length > 1000)
            {
                throw new InvalidOperationException(
                    "One or more medication fields exceed their allowed length."
                );
            }
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand checkCommand = connection.CreateCommand();
        checkCommand.Transaction = transaction;
        checkCommand.CommandText = """
            SELECT PatientId, Status
            FROM Appointments
            WHERE AppointmentId = $appointmentId
              AND DoctorId = $doctorId
            """;
        checkCommand.Parameters.AddWithValue("$appointmentId", appointmentId);
        checkCommand.Parameters.AddWithValue("$doctorId", doctorId);

        int patientId;
        string appointmentStatus;
        using (SqliteDataReader reader = await checkCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException("This appointment does not belong to your account.");
            }

            patientId = reader.GetInt32(0);
            appointmentStatus = reader.GetString(1);
        }

        if (appointmentStatus == AppointmentStatuses.Cancelled)
        {
            throw new InvalidOperationException(
                "You cannot prescribe medication for a cancelled appointment."
            );
        }

        using SqliteCommand insertPrescription = connection.CreateCommand();
        insertPrescription.Transaction = transaction;
        insertPrescription.CommandText = $"""
            INSERT INTO Prescriptions
            (
                PatientId,
                DoctorId,
                AppointmentId,
                PrescriptionDate,
                Notes,
                Status
            )
            VALUES
            (
                $patientId,
                $doctorId,
                $appointmentId,
                $prescriptionDate,
                $notes,
                '{PrescriptionStatuses.Pending}'
            )
            RETURNING PrescriptionId;
            """;

        insertPrescription.Parameters.AddWithValue("$patientId", patientId);
        insertPrescription.Parameters.AddWithValue("$doctorId", doctorId);
        insertPrescription.Parameters.AddWithValue("$appointmentId", appointmentId);
        insertPrescription.Parameters.AddWithValue("$prescriptionDate", DateHelper.LocalNowString());
        insertPrescription.Parameters.AddWithValue("$notes", notes.Trim());

        int prescriptionId = Convert.ToInt32(await insertPrescription.ExecuteScalarAsync(cancellationToken));

        foreach (PrescriptionItem item in items)
        {
            using SqliteCommand insertItem = connection.CreateCommand();
            insertItem.Transaction = transaction;
            insertItem.CommandText = """
                INSERT INTO PrescriptionItems
                (
                    PrescriptionId,
                    MedicationName,
                    Dosage,
                    Frequency,
                    Duration,
                    Quantity,
                    Instructions
                )
                VALUES
                (
                    $prescriptionId,
                    $medicationName,
                    $dosage,
                    $frequency,
                    $duration,
                    $quantity,
                    $instructions
                )
                """;

            insertItem.Parameters.AddWithValue("$prescriptionId", prescriptionId);
            insertItem.Parameters.AddWithValue("$medicationName", item.MedicationName.Trim());
            insertItem.Parameters.AddWithValue("$dosage", item.Dosage.Trim());
            insertItem.Parameters.AddWithValue("$frequency", item.Frequency.Trim());
            insertItem.Parameters.AddWithValue("$duration", item.Duration.Trim());
            insertItem.Parameters.AddWithValue("$quantity", item.Quantity);
            insertItem.Parameters.AddWithValue("$instructions", item.Instructions.Trim());

            await insertItem.ExecuteNonQueryAsync(cancellationToken);
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "PrescriptionCreated",
            "Prescription",
            prescriptionId,
            $"Issued prescription #{prescriptionId} with {items.Count} item(s).",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }
}
