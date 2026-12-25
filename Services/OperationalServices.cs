using HMS.Data;
using HMS.Models;

namespace HMS.Services;

public sealed class BillingService(AppUser? currentUser = null)
{
    private readonly BillingRepository repository = new();

    public Task<List<Bill>> GetAllBillsAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.GetAllBillsAsync(actor, cancellationToken);
    }

    public Task<List<Bill>> SearchBillsAsync(
        string keyword,
        string? statusFilter = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.SearchBillsAsync(keyword, statusFilter, actor, cancellationToken);
    }

    public Task<Bill?> GetBillAsync(int billId, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.GetBillAsync(billId, actor, cancellationToken);
    }

    public Task AddBillAsync(Bill bill, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.AddBillAsync(bill, actor, cancellationToken);
    }

    public Task UpdateBillAsync(Bill bill, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.UpdateBillAsync(bill, actor, cancellationToken);
    }

    public Task VoidBillAsync(int billId, string reason, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.VoidBillAsync(billId, reason, actor, cancellationToken);
    }

    public Task DeleteBillAsync(int billId, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.DeleteBillAsync(billId, actor, cancellationToken);
    }

    public Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.AddPaymentAsync(payment, actor, cancellationToken);
    }

    public Task UpdatePaymentAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.UpdatePaymentAsync(payment, actor, cancellationToken);
    }

    public Task VoidPaymentAsync(int paymentId, string reason, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.VoidPaymentAsync(paymentId, reason, actor, cancellationToken);
    }

    public Task<Payment> RecordRefundAsync(
        int billId,
        decimal amount,
        string paymentMethod,
        string reason,
        int? refundOfPaymentId = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.RecordRefundAsync(
            billId, amount, paymentMethod, reason, refundOfPaymentId, actor, cancellationToken
        );
    }

    public Task<List<Payment>> GetPaymentsAsync(int billId, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireBillingAccess(currentUser);
        return repository.GetPaymentsAsync(billId, actor, cancellationToken);
    }
}

public sealed class PharmacyService(AppUser? currentUser = null)
{
    private readonly PharmacyRepository repository = new();
    private readonly MedicationRepository medicationRepository = new();

    public Task<List<Prescription>> GetAllPrescriptionsAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequirePharmacist(currentUser);
        return repository.GetAllPrescriptionsAsync(actor, cancellationToken);
    }

    public Task<List<PrescriptionItem>> GetPrescriptionItemsAsync(
        int prescriptionId,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequirePharmacist(currentUser);
        return repository.GetPrescriptionItemsAsync(prescriptionId, actor, cancellationToken);
    }

    public Task<int> DispensePrescriptionAsync(
        int prescriptionId,
        Dictionary<int, decimal> unitPrices,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequirePharmacist(currentUser);
        return repository.DispensePrescriptionAsync(
            prescriptionId, actor.UserId, unitPrices, actor, cancellationToken
        );
    }

    public Task<Medication?> GetMedicationByNameAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequirePharmacist(currentUser);
        return medicationRepository.GetByNameAsync(name, actor, cancellationToken);
    }
}

public sealed class LaboratoryService(AppUser? currentUser = null)
{
    private readonly LabTechnicianRepository repository = new();
    private readonly LabTestRepository testRepository = new();

    public Task<List<LabOrder>> GetAllOrdersAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireLaboratoryTechnician(currentUser);
        return repository.GetAllOrdersAsync(actor, cancellationToken);
    }

    public Task StartTestAsync(int labOrderId, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireLaboratoryTechnician(currentUser);
        return repository.StartTestAsync(labOrderId, actor, cancellationToken);
    }

    public Task CompleteTestAsync(
        int labOrderId,
        string resultText,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireLaboratoryTechnician(currentUser);
        return repository.CompleteTestAsync(labOrderId, actor.UserId, resultText, actor, cancellationToken);
    }

    public Task<LabResult?> GetResultAsync(int labOrderId, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireLaboratoryTechnician(currentUser);
        return repository.GetResultAsync(labOrderId, actor, cancellationToken);
    }

    public Task<List<LabTest>> GetActiveCatalogueAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireRole(
            currentUser,
            UserRoles.Administrator,
            UserRoles.Doctor,
            UserRoles.LaboratoryTechnician
        );
        return testRepository.GetActiveAsync(actor, cancellationToken);
    }
}

public sealed class DoctorWorkspaceService(AppUser? currentUser = null)
{
    private readonly DoctorWorkspaceRepository repository = new();
    private readonly DoctorPrescriptionRepository prescriptionRepository = new();

    private (AppUser Actor, int DoctorId) ResolveDoctor(int? doctorId = null)
    {
        AppUser actor = AppSession.RequireDoctor(currentUser, doctorId);
        return (actor, actor.DoctorId!.Value);
    }

    public Task<List<Appointment>> GetAppointmentsAsync(CancellationToken cancellationToken = default)
    {
        var (actor, doctorId) = ResolveDoctor();
        return repository.GetAppointmentsAsync(doctorId, actor, cancellationToken);
    }

    public Task<List<LabOrder>> GetLabOrdersAsync(CancellationToken cancellationToken = default)
    {
        var (actor, doctorId) = ResolveDoctor();
        return repository.GetLabOrdersAsync(doctorId, actor, cancellationToken);
    }

    public Task<List<ClinicalNote>> GetClinicalNotesAsync(
        int patientId,
        CancellationToken cancellationToken = default)
    {
        var (actor, doctorId) = ResolveDoctor();
        return repository.GetClinicalNotesAsync(doctorId, patientId, actor, cancellationToken);
    }

    public Task AddClinicalNoteAsync(
        int appointmentId,
        string notes,
        CancellationToken cancellationToken = default)
    {
        var (actor, doctorId) = ResolveDoctor();
        return repository.AddClinicalNoteAsync(doctorId, appointmentId, notes, actor, cancellationToken);
    }

    public Task AddLabOrderAsync(
        int appointmentId,
        string testName,
        string instructions,
        CancellationToken cancellationToken = default)
    {
        var (actor, doctorId) = ResolveDoctor();
        return repository.AddLabOrderAsync(doctorId, appointmentId, testName, instructions, actor, cancellationToken);
    }

    public Task MarkAppointmentCompletedAsync(
        int appointmentId,
        CancellationToken cancellationToken = default)
    {
        var (actor, doctorId) = ResolveDoctor();
        return repository.MarkAppointmentCompletedAsync(doctorId, appointmentId, actor, cancellationToken);
    }

    public Task<LabResult?> GetLabResultAsync(
        int labOrderId,
        CancellationToken cancellationToken = default)
    {
        var (actor, doctorId) = ResolveDoctor();
        return repository.GetLabResultAsync(doctorId, labOrderId, actor, cancellationToken);
    }

    public Task<List<Prescription>> GetPrescriptionsAsync(CancellationToken cancellationToken = default)
    {
        var (actor, doctorId) = ResolveDoctor();
        return prescriptionRepository.GetByDoctorAsync(doctorId, actor, cancellationToken);
    }

    public Task<List<PrescriptionItem>> GetPrescriptionItemsAsync(
        int prescriptionId,
        CancellationToken cancellationToken = default)
    {
        var (actor, _) = ResolveDoctor();
        return prescriptionRepository.GetItemsAsync(prescriptionId, actor, cancellationToken);
    }

    public Task CreatePrescriptionAsync(
        int appointmentId,
        string notes,
        List<PrescriptionItem> items,
        CancellationToken cancellationToken = default)
    {
        var (actor, doctorId) = ResolveDoctor();
        return prescriptionRepository.CreatePrescriptionAsync(
            doctorId, appointmentId, notes, items, actor, cancellationToken
        );
    }
}

public sealed class UserService(AppUser? currentUser = null)
{
    private readonly UserRepository repository = new();

    public Task<List<AppUser>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        return repository.GetAllAsync(actor, cancellationToken);
    }

    public Task<List<Doctor>> GetAvailableDoctorsAsync(
        int? excludeUserId = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        return repository.GetAvailableDoctorsAsync(excludeUserId, actor, cancellationToken);
    }

    public Task AddAsync(AppUser user, string password, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        return repository.AddAsync(user, password, actor, cancellationToken);
    }

    public Task UpdateAsync(AppUser user, string? newPassword, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        return repository.UpdateAsync(user, newPassword, actor.UserId, actor, cancellationToken);
    }

    public Task DeleteAsync(int userId, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        return repository.DeleteAsync(userId, actor.UserId, actor, cancellationToken);
    }
}

public sealed class DashboardService(AppUser? currentUser = null)
{
    private readonly DashboardRepository adminRepository = new();
    private readonly ReceptionistDashboardRepository receptionistRepository = new();

    public Task<DashboardData> GetAdminDashboardAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        return adminRepository.GetDashboardDataAsync(actor, cancellationToken);
    }

    public Task<ReceptionistDashboardData> GetReceptionistDashboardAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return receptionistRepository.GetDashboardDataAsync(actor, cancellationToken);
    }
}
