using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class LabTechnicianRepository
{
    public List<LabOrder> GetAllOrders(AppUser? actingUser = null)
        => GetAllOrdersAsync(actingUser).GetAwaiter().GetResult();

    public async Task<List<LabOrder>> GetAllOrdersAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireLaboratoryTechnician(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT
                l.LabOrderId,
                l.PatientId,
                l.DoctorId,
                l.AppointmentId,
                l.TestName,
                l.Instructions,
                l.OrderedAt,
                l.Status,
                p.FullName AS PatientName,
                d.FullName AS DoctorName
            FROM LabOrders l
            INNER JOIN Patients p
                ON l.PatientId = p.PatientId
            INNER JOIN Doctors d
                ON l.DoctorId = d.DoctorId
            ORDER BY
                CASE l.Status
                    WHEN '{LabOrderStatuses.Pending}' THEN 0
                    WHEN '{LabOrderStatuses.InProgress}' THEN 1
                    ELSE 2
                END,
                l.OrderedAt ASC
            """;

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
                PatientName = reader.GetString(8),
                DoctorName = reader.GetString(9)
            });
        }

        return orders;
    }

    public void StartTest(int labOrderId, AppUser? actingUser = null)
        => StartTestAsync(labOrderId, actingUser).GetAwaiter().GetResult();

    public async Task StartTestAsync(
        int labOrderId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser technician = AppSession.RequireLaboratoryTechnician(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            UPDATE LabOrders
            SET Status = '{LabOrderStatuses.InProgress}'
            WHERE LabOrderId = $labOrderId
              AND Status = '{LabOrderStatuses.Pending}'
            """;

        command.Parameters.AddWithValue("$labOrderId", labOrderId);

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException(
                "This test cannot be started. It may already be in progress or completed."
            );
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "LabTestStarted",
            "LabOrder",
            labOrderId,
            $"Started lab order #{labOrderId}.",
            technician,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void CompleteTest(
        int labOrderId,
        int technicianUserId,
        string resultText,
        AppUser? actingUser = null)
        => CompleteTestAsync(labOrderId, technicianUserId, resultText, actingUser).GetAwaiter().GetResult();

    public async Task CompleteTestAsync(
        int labOrderId,
        int technicianUserId,
        string resultText,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser technician = AppSession.RequireLaboratoryTechnician(actingUser);

        if (technician.UserId != technicianUserId)
        {
            throw new UnauthorizedAccessException(
                "Results must be entered by the signed-in technician."
            );
        }

        if (string.IsNullOrWhiteSpace(resultText))
        {
            throw new InvalidOperationException("Please enter the laboratory result.");
        }

        if (resultText.Trim().Length > 10000)
        {
            throw new InvalidOperationException("The result cannot exceed 10,000 characters.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand checkCommand = connection.CreateCommand();
        checkCommand.Transaction = transaction;
        checkCommand.CommandText = "SELECT Status FROM LabOrders WHERE LabOrderId = $labOrderId";
        checkCommand.Parameters.AddWithValue("$labOrderId", labOrderId);

        object? statusResult = await checkCommand.ExecuteScalarAsync(cancellationToken);

        if (statusResult == null)
        {
            throw new InvalidOperationException("The laboratory order could not be found.");
        }

        string status = Convert.ToString(statusResult)!;

        if (status != LabOrderStatuses.InProgress)
        {
            throw new InvalidOperationException("Only tests that are In Progress can be completed.");
        }

        using SqliteCommand insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;
        insertCommand.CommandText = """
            INSERT INTO LabResults
            (
                LabOrderId,
                ResultText,
                EnteredByUserId,
                ResultDate
            )
            VALUES
            (
                $labOrderId,
                $resultText,
                $technicianUserId,
                $resultDate
            )
            """;

        insertCommand.Parameters.AddWithValue("$labOrderId", labOrderId);
        insertCommand.Parameters.AddWithValue("$resultText", resultText.Trim());
        insertCommand.Parameters.AddWithValue("$technicianUserId", technicianUserId);
        insertCommand.Parameters.AddWithValue("$resultDate", DateHelper.LocalNowString());

        await insertCommand.ExecuteNonQueryAsync(cancellationToken);

        using SqliteCommand updateCommand = connection.CreateCommand();
        updateCommand.Transaction = transaction;
        updateCommand.CommandText = $"""
            UPDATE LabOrders
            SET Status = '{LabOrderStatuses.Completed}'
            WHERE LabOrderId = $labOrderId
              AND Status = '{LabOrderStatuses.InProgress}'
            """;
        updateCommand.Parameters.AddWithValue("$labOrderId", labOrderId);

        if (await updateCommand.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException("The laboratory order status could not be updated.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "LabTestCompleted",
            "LabOrder",
            labOrderId,
            $"Recorded result for lab order #{labOrderId}.",
            technician,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public LabResult? GetResult(int labOrderId, AppUser? actingUser = null)
        => GetResultAsync(labOrderId, actingUser).GetAwaiter().GetResult();

    public async Task<LabResult?> GetResultAsync(
        int labOrderId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireLaboratoryTechnician(actingUser);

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
            """;

        command.Parameters.AddWithValue("$labOrderId", labOrderId);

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
