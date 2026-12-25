using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;

namespace HMS.Data;

public class BillingRepository
{
    private const string NetPaidSql = """
        COALESCE(SUM(
            CASE
                WHEN pay.IsVoided = 1 THEN 0
                WHEN pay.EntryType = 'Refund' THEN -pay.Amount
                ELSE pay.Amount
            END
        ), 0)
        """;

    private const string SelectBillsQuery = $"""
        SELECT
            b.BillId,
            b.PatientId,
            p.FullName AS PatientName,
            b.Description,
            b.TotalAmount,
            {NetPaidSql} AS TotalPaid,
            b.BillDate,
            b.Status,
            b.IsVoided,
            b.VoidedAt,
            b.VoidedByUserId,
            b.VoidReason,
            b.CreatedByUserId,
            b.CreatedAt,
            b.ModifiedByUserId,
            b.ModifiedAt
        FROM Bills b
        INNER JOIN Patients p ON b.PatientId = p.PatientId
        LEFT JOIN Payments pay ON b.BillId = pay.BillId
        """;

    public List<Bill> GetAllBills(AppUser? actingUser = null)
        => GetAllBillsAsync(actingUser).GetAwaiter().GetResult();

    public async Task<List<Bill>> GetAllBillsAsync(
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireBillingAccess(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = SelectBillsQuery + "\n" + """
            GROUP BY b.BillId
            ORDER BY b.IsVoided ASC, b.BillDate DESC, b.BillId DESC
            """;

        return await ExecuteBillQueryAsync(command, cancellationToken);
    }

    public List<Bill> SearchBills(
        string keyword,
        string? statusFilter = null,
        AppUser? actingUser = null)
        => SearchBillsAsync(keyword, statusFilter, actingUser).GetAwaiter().GetResult();

    public async Task<List<Bill>> SearchBillsAsync(
        string keyword,
        string? statusFilter = null,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireBillingAccess(actingUser);

        bool hasKeyword = !string.IsNullOrWhiteSpace(keyword);
        bool hasStatus = !string.IsNullOrWhiteSpace(statusFilter) &&
                         !string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase);

        if (!hasKeyword && !hasStatus)
        {
            return await GetAllBillsAsync(actingUser, cancellationToken);
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();

        List<string> filters = [];
        if (hasKeyword)
        {
            filters.Add("""
                (p.FullName LIKE $keyword COLLATE NOCASE
                 OR b.Description LIKE $keyword COLLATE NOCASE
                 OR b.Status LIKE $keyword COLLATE NOCASE)
                """);
            command.Parameters.AddWithValue("$keyword", $"%{keyword.Trim()}%");
        }

        if (hasStatus)
        {
            filters.Add("b.Status = $statusFilter");
            command.Parameters.AddWithValue("$statusFilter", statusFilter);
        }

        command.CommandText = SelectBillsQuery + "\nWHERE " + string.Join(" AND ", filters) + "\n" + """
            GROUP BY b.BillId
            ORDER BY b.IsVoided ASC, b.BillDate DESC, b.BillId DESC
            """;

        return await ExecuteBillQueryAsync(command, cancellationToken);
    }

    public Bill? GetBill(int billId, AppUser? actingUser = null)
        => GetBillAsync(billId, actingUser).GetAwaiter().GetResult();

    public async Task<Bill?> GetBillAsync(
        int billId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireBillingAccess(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = SelectBillsQuery + "\n" + """
            WHERE b.BillId = $billId
            GROUP BY b.BillId
            """;

        command.Parameters.AddWithValue("$billId", billId);

        List<Bill> bills = await ExecuteBillQueryAsync(command, cancellationToken);
        return bills.FirstOrDefault();
    }

    private static async Task<List<Bill>> ExecuteBillQueryAsync(
        SqliteCommand command,
        CancellationToken cancellationToken)
    {
        List<Bill> bills = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            bills.Add(new Bill
            {
                BillId = reader.GetInt32(0),
                PatientId = reader.GetInt32(1),
                PatientName = reader.GetString(2),
                Description = reader.GetString(3),
                TotalAmount = Money.FromDatabase(reader.GetValue(4)),
                TotalPaid = Money.FromDatabase(reader.GetValue(5)),
                BillDate = DateHelper.Parse(reader.GetString(6)),
                Status = reader.GetString(7),
                IsVoided = !reader.IsDBNull(8) && reader.GetInt64(8) != 0,
                VoidedAt = reader.IsDBNull(9) ? null : DateHelper.ParseNullable(reader.GetString(9)),
                VoidedByUserId = reader.IsDBNull(10) ? null : reader.GetInt32(10),
                VoidReason = reader.IsDBNull(11) ? string.Empty : reader.GetString(11),
                CreatedByUserId = reader.IsDBNull(12) ? null : reader.GetInt32(12),
                CreatedAt = reader.IsDBNull(13) ? null : DateHelper.ParseNullable(reader.GetString(13)),
                ModifiedByUserId = reader.IsDBNull(14) ? null : reader.GetInt32(14),
                ModifiedAt = reader.IsDBNull(15) ? null : DateHelper.ParseNullable(reader.GetString(15))
            });
        }

        return bills;
    }

    public void AddBill(Bill bill, AppUser? actingUser = null)
        => AddBillAsync(bill, actingUser).GetAwaiter().GetResult();

    public async Task AddBillAsync(
        Bill bill,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(actingUser);
        ValidateBill(bill);

        bill.TotalAmount = Money.Round(bill.TotalAmount);
        string now = DateHelper.UtcNowString();

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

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

        AddBillParameters(command, bill);
        command.Parameters.AddWithValue("$createdByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("$createdAt", now);

        bill.BillId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        bill.CreatedByUserId = actor.UserId > 0 ? actor.UserId : null;
        bill.CreatedAt = DateHelper.Parse(now);
        bill.Status = BillStatuses.Unpaid;

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "BillCreated",
            "Bill",
            bill.BillId,
            $"Created bill for {bill.TotalAmount:N2}: {bill.Description}",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void UpdateBill(Bill bill, AppUser? actingUser = null)
        => UpdateBillAsync(bill, actingUser).GetAwaiter().GetResult();

    public async Task UpdateBillAsync(
        Bill bill,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(actingUser);
        ValidateBill(bill);

        bill.TotalAmount = Money.Round(bill.TotalAmount);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        if (await IsBillVoidedAsync(connection, transaction, bill.BillId, cancellationToken))
        {
            throw new InvalidOperationException("Voided bills cannot be edited.");
        }

        decimal totalPaid = await GetTotalPaidAsync(connection, transaction, bill.BillId, cancellationToken);

        if (bill.TotalAmount < totalPaid)
        {
            throw new InvalidOperationException(
                $"The bill amount cannot be less than the amount already paid ({totalPaid:N2})."
            );
        }

        string status = BillingRules.CalculateStatus(bill.TotalAmount, totalPaid);
        string now = DateHelper.UtcNowString();

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Bills
            SET
                PatientId = $patientId,
                Description = $description,
                TotalAmount = $totalAmount,
                BillDate = $billDate,
                Status = $status,
                ModifiedByUserId = $modifiedByUserId,
                ModifiedAt = $modifiedAt
            WHERE BillId = $billId
            """;

        AddBillParameters(command, bill);
        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$modifiedByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("$modifiedAt", now);
        command.Parameters.AddWithValue("$billId", bill.BillId);

        int affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);

        if (affectedRows == 0)
        {
            throw new InvalidOperationException("The bill could not be found.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "BillUpdated",
            "Bill",
            bill.BillId,
            $"Bill updated to {bill.TotalAmount:N2} ({status}): {bill.Description}",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Soft-voids an unpaid bill instead of hard-deleting it so financial records
    /// remain traceable in the audit trail. Bills with payment history cannot be
    /// deleted; void or refund their payments first.
    /// </summary>
    public void DeleteBill(int billId, AppUser? actingUser = null)
        => DeleteBillAsync(billId, actingUser).GetAwaiter().GetResult();

    public async Task DeleteBillAsync(
        int billId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        using SqliteCommand checkCommand = connection.CreateCommand();
        checkCommand.Transaction = transaction;
        checkCommand.CommandText = """
            SELECT COUNT(*)
            FROM Payments
            WHERE BillId = $billId
            """;
        checkCommand.Parameters.AddWithValue("$billId", billId);

        long paymentCount = Convert.ToInt64(await checkCommand.ExecuteScalarAsync(cancellationToken));

        if (paymentCount > 0)
        {
            throw new InvalidOperationException(
                "This bill has payment records and cannot be deleted. " +
                "Void or refund the payments instead so the audit trail is kept."
            );
        }

        await VoidBillInternalAsync(
            connection,
            transaction,
            billId,
            "Bill voided/removed prior to any payment.",
            actor,
            "BillDeleted",
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void VoidBill(int billId, string reason, AppUser? actingUser = null)
        => VoidBillAsync(billId, reason, actingUser).GetAwaiter().GetResult();

    public async Task VoidBillAsync(
        int billId,
        string reason,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(actingUser);

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidOperationException("A reason is required to void a bill.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        decimal activePaid = await GetTotalPaidAsync(connection, transaction, billId, cancellationToken);
        if (activePaid > 0)
        {
            throw new InvalidOperationException(
                "Void or refund all active payments before voiding this bill."
            );
        }

        await VoidBillInternalAsync(
            connection,
            transaction,
            billId,
            reason.Trim(),
            actor,
            "BillVoided",
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task VoidBillInternalAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int billId,
        string reason,
        AppUser actor,
        string auditAction,
        CancellationToken cancellationToken)
    {
        if (await IsBillVoidedAsync(connection, transaction, billId, cancellationToken))
        {
            throw new InvalidOperationException("This bill has already been voided.");
        }

        string now = DateHelper.UtcNowString();

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            UPDATE Bills
            SET
                IsVoided = 1,
                Status = '{BillStatuses.Voided}',
                VoidedAt = $voidedAt,
                VoidedByUserId = $voidedByUserId,
                VoidReason = $voidReason,
                ModifiedByUserId = $voidedByUserId,
                ModifiedAt = $voidedAt
            WHERE BillId = $billId
            """;

        command.Parameters.AddWithValue("$voidedAt", now);
        command.Parameters.AddWithValue("$voidedByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("$voidReason", reason);
        command.Parameters.AddWithValue("$billId", billId);

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException("The bill could not be found.");
        }

        await AuditRepository.LogAsync(
            connection,
            transaction,
            auditAction,
            "Bill",
            billId,
            $"Voided bill #{billId}. Reason: {reason}",
            actor,
            cancellationToken
        );
    }

    public void AddPayment(Payment payment, AppUser? actingUser = null)
        => AddPaymentAsync(payment, actingUser).GetAwaiter().GetResult();

    public async Task AddPaymentAsync(
        Payment payment,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(actingUser);
        ValidatePayment(payment);

        payment.Amount = Money.Round(payment.Amount);
        payment.EntryType = PaymentEntryTypes.Payment;

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        if (await IsBillVoidedAsync(connection, transaction, payment.BillId, cancellationToken))
        {
            throw new InvalidOperationException("Cannot record a payment against a voided bill.");
        }

        decimal totalAmount = await GetBillTotalAsync(connection, transaction, payment.BillId, cancellationToken);
        decimal totalPaid = await GetTotalPaidAsync(connection, transaction, payment.BillId, cancellationToken);
        decimal balance = BillingRules.Balance(totalAmount, totalPaid);

        if (payment.Amount > balance)
        {
            throw new InvalidOperationException(
                $"Payment exceeds the outstanding balance of {balance:N2}."
            );
        }

        string createdAt = DateHelper.UtcNowString();

        using SqliteCommand insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;
        insertCommand.CommandText = $"""
            INSERT INTO Payments
            (
                BillId,
                Amount,
                PaymentDate,
                PaymentMethod,
                EntryType,
                IsVoided,
                CreatedByUserId,
                CreatedAt
            )
            VALUES
            (
                $billId,
                $amount,
                $paymentDate,
                $paymentMethod,
                '{PaymentEntryTypes.Payment}',
                0,
                $createdByUserId,
                $createdAt
            )
            RETURNING PaymentId
            """;

        insertCommand.Parameters.AddWithValue("$billId", payment.BillId);
        insertCommand.Parameters.AddWithValue("$amount", Money.ToDatabase(payment.Amount));
        insertCommand.Parameters.AddWithValue("$paymentDate", DateHelper.ToTimestampString(payment.PaymentDate));
        insertCommand.Parameters.AddWithValue("$paymentMethod", payment.PaymentMethod.Trim());
        insertCommand.Parameters.AddWithValue("$createdByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        insertCommand.Parameters.AddWithValue("$createdAt", createdAt);

        payment.PaymentId = Convert.ToInt32(await insertCommand.ExecuteScalarAsync(cancellationToken));
        payment.CreatedByUserId = actor.UserId > 0 ? actor.UserId : null;
        payment.CreatedAt = DateHelper.Parse(createdAt);

        await UpdateBillStatusAsync(
            connection,
            transaction,
            payment.BillId,
            totalAmount,
            totalPaid + payment.Amount,
            actor,
            cancellationToken
        );

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "PaymentRecorded",
            "Payment",
            payment.PaymentId,
            $"Recorded {payment.Amount:N2} for bill #{payment.BillId} via {payment.PaymentMethod}.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public void RecordRefund(
        int billId,
        decimal amount,
        string paymentMethod,
        string reason,
        int? refundOfPaymentId = null,
        AppUser? actingUser = null)
        => RecordRefundAsync(billId, amount, paymentMethod, reason, refundOfPaymentId, actingUser).GetAwaiter().GetResult();

    public async Task<Payment> RecordRefundAsync(
        int billId,
        decimal amount,
        string paymentMethod,
        string reason,
        int? refundOfPaymentId = null,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(actingUser);

        amount = Money.Round(amount);
        if (amount <= 0)
        {
            throw new InvalidOperationException("Refund amount must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(paymentMethod))
        {
            throw new InvalidOperationException("Please select a refund payment method.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidOperationException("A reason is required to issue a refund.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        if (await IsBillVoidedAsync(connection, transaction, billId, cancellationToken))
        {
            throw new InvalidOperationException("Cannot issue a refund on a voided bill.");
        }

        decimal totalAmount = await GetBillTotalAsync(connection, transaction, billId, cancellationToken);
        decimal totalPaid = await GetTotalPaidAsync(connection, transaction, billId, cancellationToken);

        if (amount > totalPaid)
        {
            throw new InvalidOperationException(
                $"Refund cannot exceed the net paid amount of {totalPaid:N2}."
            );
        }

        string now = DateHelper.UtcNowString();

        using SqliteCommand insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;
        insertCommand.CommandText = $"""
            INSERT INTO Payments
            (
                BillId,
                Amount,
                PaymentDate,
                PaymentMethod,
                EntryType,
                RefundOfPaymentId,
                IsVoided,
                VoidReason,
                CreatedByUserId,
                CreatedAt
            )
            VALUES
            (
                $billId,
                $amount,
                $paymentDate,
                $paymentMethod,
                '{PaymentEntryTypes.Refund}',
                $refundOfPaymentId,
                0,
                $reason,
                $createdByUserId,
                $createdAt
            )
            RETURNING PaymentId
            """;

        insertCommand.Parameters.AddWithValue("$billId", billId);
        insertCommand.Parameters.AddWithValue("$amount", Money.ToDatabase(amount));
        insertCommand.Parameters.AddWithValue("$paymentDate", DateHelper.LocalNowString());
        insertCommand.Parameters.AddWithValue("$paymentMethod", paymentMethod.Trim());
        insertCommand.Parameters.AddWithValue(
            "$refundOfPaymentId",
            refundOfPaymentId.HasValue ? refundOfPaymentId.Value : DBNull.Value
        );
        insertCommand.Parameters.AddWithValue("$reason", reason.Trim());
        insertCommand.Parameters.AddWithValue("$createdByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        insertCommand.Parameters.AddWithValue("$createdAt", now);

        int refundId = Convert.ToInt32(await insertCommand.ExecuteScalarAsync(cancellationToken));

        await UpdateBillStatusAsync(
            connection,
            transaction,
            billId,
            totalAmount,
            totalPaid - amount,
            actor,
            cancellationToken
        );

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "PaymentRefunded",
            "Payment",
            refundId,
            $"Refunded {amount:N2} on bill #{billId} via {paymentMethod.Trim()}. Reason: {reason.Trim()}",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);

        return new Payment
        {
            PaymentId = refundId,
            BillId = billId,
            Amount = amount,
            PaymentDate = DateTime.Now,
            PaymentMethod = paymentMethod.Trim(),
            EntryType = PaymentEntryTypes.Refund,
            RefundOfPaymentId = refundOfPaymentId,
            VoidReason = reason.Trim(),
            CreatedByUserId = actor.UserId > 0 ? actor.UserId : null,
            CreatedAt = DateHelper.Parse(now)
        };
    }

    public void UpdatePayment(Payment payment, AppUser? actingUser = null)
        => UpdatePaymentAsync(payment, actingUser).GetAwaiter().GetResult();

    public async Task UpdatePaymentAsync(
        Payment payment,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(actingUser);

        if (payment.PaymentId <= 0)
        {
            throw new InvalidOperationException("Please select a payment to update.");
        }

        ValidatePayment(payment);

        payment.Amount = Money.Round(payment.Amount);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        int billId = await GetPaymentBillIdAsync(connection, transaction, payment.PaymentId, cancellationToken);

        if (await IsPaymentVoidedAsync(connection, transaction, payment.PaymentId, cancellationToken))
        {
            throw new InvalidOperationException("Voided payments cannot be edited.");
        }

        decimal totalAmount = await GetBillTotalAsync(connection, transaction, billId, cancellationToken);
        decimal otherPaid = await GetPaidExcludingPaymentAsync(
            connection, transaction, billId, payment.PaymentId, cancellationToken
        );
        decimal allowedAmount = BillingRules.Balance(totalAmount, otherPaid);

        if (payment.Amount > allowedAmount)
        {
            throw new InvalidOperationException(
                $"Payment exceeds the outstanding balance of {allowedAmount:N2}."
            );
        }

        string now = DateHelper.UtcNowString();

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Payments
            SET
                Amount = $amount,
                PaymentDate = $paymentDate,
                PaymentMethod = $paymentMethod,
                ModifiedByUserId = $modifiedByUserId,
                ModifiedAt = $modifiedAt
            WHERE PaymentId = $paymentId
            """;

        AddPaymentParameters(command, payment);
        command.Parameters.AddWithValue("$modifiedByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("$modifiedAt", now);
        command.Parameters.AddWithValue("$paymentId", payment.PaymentId);

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException("The payment could not be found.");
        }

        await UpdateBillStatusAsync(
            connection,
            transaction,
            billId,
            totalAmount,
            otherPaid + payment.Amount,
            actor,
            cancellationToken
        );

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "PaymentUpdated",
            "Payment",
            payment.PaymentId,
            $"Payment updated to {payment.Amount:N2} for bill #{billId} via {payment.PaymentMethod}.",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);

        payment.BillId = billId;
    }

    public void VoidPayment(int paymentId, string reason, AppUser? actingUser = null)
        => VoidPaymentAsync(paymentId, reason, actingUser).GetAwaiter().GetResult();

    public async Task VoidPaymentAsync(
        int paymentId,
        string reason,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(actingUser);

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidOperationException("A reason is required to void a payment.");
        }

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteTransaction transaction =
            (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        int billId = await GetPaymentBillIdAsync(connection, transaction, paymentId, cancellationToken);

        if (await IsPaymentVoidedAsync(connection, transaction, paymentId, cancellationToken))
        {
            throw new InvalidOperationException("This payment has already been voided.");
        }

        decimal amount = await GetPaymentAmountAsync(connection, transaction, paymentId, cancellationToken);
        decimal totalAmount = await GetBillTotalAsync(connection, transaction, billId, cancellationToken);
        string voidedAt = DateHelper.UtcNowString();

        using SqliteCommand voidCommand = connection.CreateCommand();
        voidCommand.Transaction = transaction;
        voidCommand.CommandText = """
            UPDATE Payments
            SET
                IsVoided = 1,
                VoidedAt = $voidedAt,
                VoidedByUserId = $voidedByUserId,
                VoidReason = $reason,
                ModifiedByUserId = $voidedByUserId,
                ModifiedAt = $voidedAt
            WHERE PaymentId = $paymentId
            """;

        voidCommand.Parameters.AddWithValue("$voidedAt", voidedAt);
        voidCommand.Parameters.AddWithValue("$voidedByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        voidCommand.Parameters.AddWithValue("$reason", reason.Trim());
        voidCommand.Parameters.AddWithValue("$paymentId", paymentId);

        if (await voidCommand.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException("The payment could not be found.");
        }

        decimal remainingPaid = await GetTotalPaidAsync(connection, transaction, billId, cancellationToken);

        await UpdateBillStatusAsync(
            connection,
            transaction,
            billId,
            totalAmount,
            remainingPaid,
            actor,
            cancellationToken
        );

        await AuditRepository.LogAsync(
            connection,
            transaction,
            "PaymentVoided",
            "Payment",
            paymentId,
            $"Voided {amount:N2} on bill #{billId}. Reason: {reason.Trim()}",
            actor,
            cancellationToken
        );

        await transaction.CommitAsync(cancellationToken);
    }

    public List<Payment> GetPayments(int billId, AppUser? actingUser = null)
        => GetPaymentsAsync(billId, actingUser).GetAwaiter().GetResult();

    public async Task<List<Payment>> GetPaymentsAsync(
        int billId,
        AppUser? actingUser = null,
        CancellationToken cancellationToken = default)
    {
        AppSession.RequireBillingAccess(actingUser);

        using SqliteConnection connection = Database.GetConnection();
        await connection.OpenAsync(cancellationToken);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                PaymentId,
                BillId,
                Amount,
                PaymentDate,
                PaymentMethod,
                EntryType,
                RefundOfPaymentId,
                IsVoided,
                VoidedAt,
                VoidedByUserId,
                VoidReason,
                CreatedByUserId,
                CreatedAt,
                ModifiedByUserId,
                ModifiedAt
            FROM Payments
            WHERE BillId = $billId
            ORDER BY IsVoided, PaymentDate DESC, PaymentId DESC
            """;

        command.Parameters.AddWithValue("$billId", billId);

        List<Payment> payments = [];

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            payments.Add(new Payment
            {
                PaymentId = reader.GetInt32(0),
                BillId = reader.GetInt32(1),
                Amount = Money.FromDatabase(reader.GetValue(2)),
                PaymentDate = DateHelper.Parse(reader.GetString(3)),
                PaymentMethod = reader.GetString(4),
                EntryType = reader.IsDBNull(5) ? PaymentEntryTypes.Payment : reader.GetString(5),
                RefundOfPaymentId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                IsVoided = reader.GetInt64(7) != 0,
                VoidedAt = reader.IsDBNull(8) ? null : DateHelper.ParseNullable(reader.GetString(8)),
                VoidedByUserId = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                VoidReason = reader.IsDBNull(10) ? string.Empty : reader.GetString(10),
                CreatedByUserId = reader.IsDBNull(11) ? null : reader.GetInt32(11),
                CreatedAt = reader.IsDBNull(12) ? null : DateHelper.ParseNullable(reader.GetString(12)),
                ModifiedByUserId = reader.IsDBNull(13) ? null : reader.GetInt32(13),
                ModifiedAt = reader.IsDBNull(14) ? null : DateHelper.ParseNullable(reader.GetString(14))
            });
        }

        return payments;
    }

    private static void ValidatePayment(Payment payment)
    {
        if (payment.BillId <= 0)
        {
            throw new InvalidOperationException("Please select a bill before recording a payment.");
        }

        if (payment.Amount <= 0)
        {
            throw new InvalidOperationException("Payment amount must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(payment.PaymentMethod))
        {
            throw new InvalidOperationException("Please select a payment method.");
        }
    }

    private static void AddPaymentParameters(
        SqliteCommand command,
        Payment payment)
    {
        command.Parameters.AddWithValue("$amount", Money.ToDatabase(payment.Amount));
        command.Parameters.AddWithValue("$paymentDate", DateHelper.ToTimestampString(payment.PaymentDate));
        command.Parameters.AddWithValue("$paymentMethod", payment.PaymentMethod.Trim());
    }

    private static async Task<int> GetPaymentBillIdAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int paymentId,
        CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT BillId FROM Payments WHERE PaymentId = $paymentId";
        command.Parameters.AddWithValue("$paymentId", paymentId);

        object? result = await command.ExecuteScalarAsync(cancellationToken);
        if (result == null)
        {
            throw new InvalidOperationException("The payment could not be found.");
        }

        return Convert.ToInt32(result);
    }

    private static async Task<bool> IsPaymentVoidedAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int paymentId,
        CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT IsVoided FROM Payments WHERE PaymentId = $paymentId";
        command.Parameters.AddWithValue("$paymentId", paymentId);

        object? result = await command.ExecuteScalarAsync(cancellationToken);
        if (result == null)
        {
            throw new InvalidOperationException("The payment could not be found.");
        }

        return Convert.ToInt64(result) != 0;
    }

    private static async Task<bool> IsBillVoidedAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int billId,
        CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT IsVoided FROM Bills WHERE BillId = $billId";
        command.Parameters.AddWithValue("$billId", billId);

        object? result = await command.ExecuteScalarAsync(cancellationToken);
        if (result == null)
        {
            throw new InvalidOperationException("The selected bill could not be found.");
        }

        return Convert.ToInt64(result) != 0;
    }

    private static async Task<decimal> GetPaymentAmountAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int paymentId,
        CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT Amount FROM Payments WHERE PaymentId = $paymentId";
        command.Parameters.AddWithValue("$paymentId", paymentId);

        return Money.FromDatabase(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task<decimal> GetBillTotalAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int billId,
        CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT TotalAmount FROM Bills WHERE BillId = $billId";
        command.Parameters.AddWithValue("$billId", billId);

        object? result = await command.ExecuteScalarAsync(cancellationToken);
        if (result == null)
        {
            throw new InvalidOperationException("The selected bill could not be found.");
        }

        return Money.FromDatabase(result);
    }

    private static async Task<decimal> GetPaidExcludingPaymentAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int billId,
        int paymentId,
        CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT COALESCE(SUM(
                CASE
                    WHEN IsVoided = 1 THEN 0
                    WHEN EntryType = 'Refund' THEN -Amount
                    ELSE Amount
                END
            ), 0)
            FROM Payments
            WHERE BillId = $billId
              AND PaymentId <> $paymentId
            """;

        command.Parameters.AddWithValue("$billId", billId);
        command.Parameters.AddWithValue("$paymentId", paymentId);

        return Money.FromDatabase(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task<decimal> GetTotalPaidAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int billId,
        CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT COALESCE(SUM(
                CASE
                    WHEN IsVoided = 1 THEN 0
                    WHEN EntryType = 'Refund' THEN -Amount
                    ELSE Amount
                END
            ), 0)
            FROM Payments
            WHERE BillId = $billId
            """;

        command.Parameters.AddWithValue("$billId", billId);

        return Money.FromDatabase(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task UpdateBillStatusAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int billId,
        decimal totalAmount,
        decimal totalPaid,
        AppUser actor,
        CancellationToken cancellationToken)
    {
        string status = BillingRules.CalculateStatus(totalAmount, totalPaid);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Bills
            SET
                Status = $status,
                ModifiedByUserId = $modifiedByUserId,
                ModifiedAt = $modifiedAt
            WHERE BillId = $billId
            """;

        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$modifiedByUserId", actor.UserId > 0 ? actor.UserId : DBNull.Value);
        command.Parameters.AddWithValue("$modifiedAt", DateHelper.UtcNowString());
        command.Parameters.AddWithValue("$billId", billId);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void ValidateBill(Bill bill)
    {
        if (bill.PatientId <= 0)
        {
            throw new InvalidOperationException("Please select a valid patient.");
        }

        if (string.IsNullOrWhiteSpace(bill.Description))
        {
            throw new InvalidOperationException("Bill description is required.");
        }

        if (bill.TotalAmount <= 0)
        {
            throw new InvalidOperationException("Bill amount must be greater than zero.");
        }
    }

    private static void AddBillParameters(
        SqliteCommand command,
        Bill bill)
    {
        command.Parameters.AddWithValue("$patientId", bill.PatientId);
        command.Parameters.AddWithValue("$description", bill.Description.Trim());
        command.Parameters.AddWithValue("$totalAmount", Money.ToDatabase(bill.TotalAmount));
        command.Parameters.AddWithValue("$billDate", DateHelper.ToTimestampString(bill.BillDate));
    }
}
