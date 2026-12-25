using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class PharmacyRepository
{
    public List<Prescription> GetAllPrescriptions(AppUser? actingUser = null)
        => GetAllPrescriptionsAsync(actingUser).GetAwaiter().GetResult();

    public async Task<List<Prescription>> GetAllPrescriptionsAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequirePharmacist(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT
                pr.PrescriptionId,
                pr.PatientId,
                pr.DoctorId,
                pr.AppointmentId,
                pr.PrescriptionDate,
                pr.Notes,
                pr.Status,
                pr.BillId,
                p.FullName,
                d.FullName
            FROM Prescriptions pr
            INNER JOIN Patients p
                ON pr.PatientId = p.PatientId
            INNER JOIN Doctors d
                ON pr.DoctorId = d.DoctorId
            ORDER BY
                CASE pr.Status
                    WHEN '{PrescriptionStatuses.Pending}' THEN 0
                    WHEN '{PrescriptionStatuses.Dispensed}' THEN 1
                    ELSE 2
                END,
                pr.PrescriptionDate ASC
            """;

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
                PatientName = reader.GetString(8),
                DoctorName = reader.GetString(9)
            });
        }

        return prescriptions;
    }

    public List<PrescriptionItem> GetPrescriptionItems(
        int prescriptionId,
        AppUser? actingUser = null)
        => GetPrescriptionItemsAsync(prescriptionId, actingUser).GetAwaiter().GetResult();

    public async Task<List<PrescriptionItem>> GetPrescriptionItemsAsync(
        int prescriptionId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequirePharmacist(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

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

    public int DispensePrescription(
        int prescriptionId,
        int pharmacistUserId,
        Dictionary<int, decimal> unitPrices,
        AppUser? actingUser = null)
        => DispensePrescriptionAsync(prescriptionId, pharmacistUserId, unitPrices, actingUser).GetAwaiter().GetResult();

    public async Task<int> DispensePrescriptionAsync(
        int prescriptionId,
        int pharmacistUserId,
        Dictionary<int, decimal> unitPrices,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser pharmacist = AppSession.RequirePharmacist(actingUser);

        if (pharmacist.UserId != pharmacistUserId ||
            pharmacist.Role != UserRoles.Pharmacist)
        {
            throw new UnauthorizedAccessException(
                "Only the signed-in pharmacist can dispense prescriptions."
            );
        }

        if (unitPrices.Count == 0)
        {
            throw new InvalidOperationException("No medication prices were provided.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand userCommand = connection.CreateCommand();
        userCommand.Transaction = transaction;
        userCommand.CommandText = "SELECT Role FROM Users WHERE UserId = $userId";
        userCommand.Parameters.AddWithValue("$userId", pharmacistUserId);

        object? roleResult = await userCommand.ExecuteScalarAsync(cancellationToken);

        if (roleResult == null ||
            !string.Equals(
                Convert.ToString(roleResult),
                UserRoles.Pharmacist,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Only a pharmacist can dispense prescriptions.");
        }

        using SqliteCommand prescriptionCommand = connection.CreateCommand();
        prescriptionCommand.Transaction = transaction;
        prescriptionCommand.CommandText = """
            SELECT PatientId, Status
            FROM Prescriptions
            WHERE PrescriptionId = $prescriptionId
            """;
        prescriptionCommand.Parameters.AddWithValue("$prescriptionId", prescriptionId);

        int patientId;
        string status;
        using (SqliteDataReader prescriptionReader = await prescriptionCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (!await prescriptionReader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException("The prescription could not be found.");
            }

            patientId = prescriptionReader.GetInt32(0);
            status = prescriptionReader.GetString(1);
        }

        if (status != PrescriptionStatuses.Pending)
        {
            throw new InvalidOperationException("Only pending prescriptions can be dispensed.");
        }

        List<PrescriptionItem> items = [];

        using SqliteCommand itemsCommand = connection.CreateCommand();
        itemsCommand.Transaction = transaction;
        itemsCommand.CommandText = """
            SELECT
                PrescriptionItemId,
                MedicationName,
                Quantity,
                DispensedQuantity
            FROM PrescriptionItems
            WHERE PrescriptionId = $prescriptionId
            ORDER BY PrescriptionItemId
            """;
        itemsCommand.Parameters.AddWithValue("$prescriptionId", prescriptionId);

        using (SqliteDataReader reader = await itemsCommand.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(new PrescriptionItem
                {
                    PrescriptionItemId = reader.GetInt32(0),
                    MedicationName = reader.GetString(1),
                    Quantity = reader.GetInt32(2),
                    DispensedQuantity = reader.GetInt32(3)
                });
            }
        }

        if (items.Count == 0)
        {
            throw new InvalidOperationException("This prescription contains no medication items.");
        }

        if (items.Count != unitPrices.Count)
        {
            throw new InvalidOperationException(
                "A unit price must be provided for every prescribed medication."
            );
        }

        decimal totalAmount = 0;

        foreach (PrescriptionItem item in items)
        {
            if (!unitPrices.TryGetValue(item.PrescriptionItemId, out decimal rawPrice))
            {
                throw new InvalidOperationException($"Missing price for {item.MedicationName}.");
            }

            decimal unitPrice = Money.Round(rawPrice);
            if (unitPrice <= 0)
            {
                throw new InvalidOperationException(
                    $"The unit price for {item.MedicationName} must be greater than zero."
                );
            }

            if (item.DispensedQuantity != 0)
            {
                throw new InvalidOperationException(
                    "This prescription item has already been dispensed."
                );
            }

            await DeductStockAsync(connection, transaction, item.MedicationName, item.Quantity, cancellationToken);

            totalAmount += item.Quantity * unitPrice;
        }

        totalAmount = Money.Round(totalAmount);

        if (totalAmount <= 0)
        {
            throw new InvalidOperationException(
                "The calculated medication cost must be greater than zero."
            );
        }

        string description =
            $"Pharmacy prescription #{prescriptionId}: " +
            string.Join(", ", items.Select(item => $"{item.MedicationName} (Qty: {item.Quantity})"));

        string billDate = DateHelper.LocalNowString();
        string createdUtc = DateHelper.UtcNowString();

        using SqliteCommand billCommand = connection.CreateCommand();
        billCommand.Transaction = transaction;
        billCommand.CommandText = $"""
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
            RETURNING BillId;
            """;

        billCommand.Parameters.AddWithValue("$patientId", patientId);
        billCommand.Parameters.AddWithValue("$description", description);
        billCommand.Parameters.AddWithValue("$totalAmount", Money.ToDatabase(totalAmount));
        billCommand.Parameters.AddWithValue("$billDate", billDate);
        billCommand.Parameters.AddWithValue("$createdByUserId", pharmacistUserId);
        billCommand.Parameters.AddWithValue("$createdAt", createdUtc);

        int billId = Convert.ToInt32(await billCommand.ExecuteScalarAsync(cancellationToken));

        foreach (PrescriptionItem item in items)
        {
            using SqliteCommand updateItem = connection.CreateCommand();
            updateItem.Transaction = transaction;
            updateItem.CommandText = """
                UPDATE PrescriptionItems
                SET
                    UnitPrice = $unitPrice,
                    DispensedQuantity = Quantity
                WHERE PrescriptionItemId = $itemId
                  AND PrescriptionId = $prescriptionId
                  AND DispensedQuantity = 0
                """;

            updateItem.Parameters.AddWithValue(
                "$unitPrice",
                Money.ToDatabase(unitPrices[item.PrescriptionItemId])
            );
            updateItem.Parameters.AddWithValue("$itemId", item.PrescriptionItemId);
            updateItem.Parameters.AddWithValue("$prescriptionId", prescriptionId);

            if (await updateItem.ExecuteNonQueryAsync(cancellationToken) != 1)
            {
                throw new InvalidOperationException(
                    $"Could not update the dispensing record for {item.MedicationName}."
                );
            }
        }

        using SqliteCommand updatePrescription = connection.CreateCommand();
        updatePrescription.Transaction = transaction;
        updatePrescription.CommandText = $"""
            UPDATE Prescriptions
            SET
                Status = '{PrescriptionStatuses.Dispensed}',
                BillId = $billId,
                DispensedByUserId = $pharmacistUserId,
                DispensedAt = $dispensedAt
            WHERE PrescriptionId = $prescriptionId
              AND Status = '{PrescriptionStatuses.Pending}'
            """;

        updatePrescription.Parameters.AddWithValue("$billId", billId);
        updatePrescription.Parameters.AddWithValue("$pharmacistUserId", pharmacistUserId);
        updatePrescription.Parameters.AddWithValue("$dispensedAt", DateHelper.LocalNowString());
        updatePrescription.Parameters.AddWithValue("$prescriptionId", prescriptionId);

        if (await updatePrescription.ExecuteNonQueryAsync(cancellationToken) != 1)
        {
            throw new InvalidOperationException("The prescription status could not be updated.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "PrescriptionDispensed",
            "Prescription",
            prescriptionId,
            $"Dispensed {items.Count} item(s) for {totalAmount:N2}; bill #{billId}.",
            pharmacist,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);

        return billId;
    }

    private static async Task DeductStockAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string medicationName,
        int quantity,
        CancellationToken cancellationToken)
    {
        using SqliteCommand lookup = connection.CreateCommand();
        lookup.Transaction = transaction;
        lookup.CommandText = """
            SELECT MedicationId, StockQuantity, IsActive
            FROM Medications
            WHERE Name = $name COLLATE NOCASE
            """;
        lookup.Parameters.AddWithValue("$name", medicationName.Trim());

        int medicationId;
        int stockQuantity;
        bool isActive;

        using (SqliteDataReader reader = await lookup.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                return;
            }

            medicationId = reader.GetInt32(0);
            stockQuantity = reader.GetInt32(1);
            isActive = reader.GetInt64(2) != 0;
        }

        if (!isActive)
        {
            throw new InvalidOperationException(
                $"{medicationName} is not active in the inventory catalogue."
            );
        }

        if (stockQuantity < quantity)
        {
            throw new InvalidOperationException(
                $"Insufficient stock for {medicationName}. Available: {stockQuantity}, required: {quantity}."
            );
        }

        using SqliteCommand update = connection.CreateCommand();
        update.Transaction = transaction;
        update.CommandText = """
            UPDATE Medications
            SET StockQuantity = StockQuantity - $quantity
            WHERE MedicationId = $medicationId
              AND StockQuantity >= $quantity
            """;

        update.Parameters.AddWithValue("$quantity", quantity);
        update.Parameters.AddWithValue("$medicationId", medicationId);

        if (await update.ExecuteNonQueryAsync(cancellationToken) != 1)
        {
            throw new InvalidOperationException(
                $"Stock for {medicationName} changed while dispensing. Please try again."
            );
        }
    }
}
