using HMS.Data;
using HMS.Models;

namespace HMS.Services;

public sealed class PatientService(AppUser? currentUser = null)
{
    private readonly PatientRepository repository = new();

    public Task<List<Patient>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.GetAllAsync(actor, cancellationToken);
    }

    public Task<List<Patient>> SearchAsync(string keyword, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.SearchAsync(keyword, actor, cancellationToken);
    }

    public Task AddAsync(Patient patient, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        ValidatePatient(patient);
        return repository.AddAsync(patient, actor, cancellationToken);
    }

    public Task UpdateAsync(Patient patient, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        if (patient.PatientId <= 0)
        {
            throw new InvalidOperationException("Please select a valid patient.");
        }
        ValidatePatient(patient);
        return repository.UpdateAsync(patient, actor, cancellationToken);
    }

    public Task DeleteAsync(int patientId, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.DeleteAsync(patientId, actor, cancellationToken);
    }

    private static void ValidatePatient(Patient patient)
    {
        if (string.IsNullOrWhiteSpace(patient.FullName))
            throw new InvalidOperationException("Patient name is required.");
        if (string.IsNullOrWhiteSpace(patient.Gender))
            throw new InvalidOperationException("Gender is required.");
        if (patient.DateOfBirth.Date > DateTime.Today)
            throw new InvalidOperationException("Date of birth cannot be in the future.");
        if (string.IsNullOrWhiteSpace(patient.Phone))
            throw new InvalidOperationException("Phone number is required.");
        if (string.IsNullOrWhiteSpace(patient.Address))
            throw new InvalidOperationException("Address is required.");
    }
}

public sealed class DepartmentService(AppUser? currentUser = null)
{
    private readonly DepartmentRepository repository = new();

    public Task<List<Department>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAuthenticated(currentUser);
        return repository.GetAllAsync(actor, cancellationToken);
    }

    public Task<List<Department>> SearchAsync(string keyword, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAuthenticated(currentUser);
        return repository.SearchAsync(keyword, actor, cancellationToken);
    }

    public Task AddAsync(Department department, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        if (string.IsNullOrWhiteSpace(department.Name))
            throw new InvalidOperationException("Department name is required.");
        return repository.AddAsync(department, actor, cancellationToken);
    }

    public Task UpdateAsync(Department department, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        if (department.DepartmentId <= 0)
            throw new InvalidOperationException("Please select a valid department.");
        if (string.IsNullOrWhiteSpace(department.Name))
            throw new InvalidOperationException("Department name is required.");
        return repository.UpdateAsync(department, actor, cancellationToken);
    }

    public Task DeleteAsync(int departmentId, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        return repository.DeleteAsync(departmentId, actor, cancellationToken);
    }
}

public sealed class DoctorService(AppUser? currentUser = null)
{
    private readonly DoctorRepository repository = new();

    public Task<List<Doctor>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.GetAllAsync(actor, cancellationToken);
    }

    public Task<List<Doctor>> SearchAsync(
        string keyword,
        int? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.SearchAsync(keyword, departmentId, actor, cancellationToken);
    }

    public Task AddAsync(Doctor doctor, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        ValidateDoctor(doctor);
        return repository.AddAsync(doctor, actor, cancellationToken);
    }

    public Task UpdateAsync(Doctor doctor, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        if (doctor.DoctorId <= 0)
            throw new InvalidOperationException("Please select a valid doctor.");
        ValidateDoctor(doctor);
        return repository.UpdateAsync(doctor, actor, cancellationToken);
    }

    public Task DeleteAsync(int doctorId, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireAdministrator(currentUser);
        return repository.DeleteAsync(doctorId, actor, cancellationToken);
    }

    private static void ValidateDoctor(Doctor doctor)
    {
        if (string.IsNullOrWhiteSpace(doctor.FullName))
            throw new InvalidOperationException("Doctor name is required.");
        if (string.IsNullOrWhiteSpace(doctor.Specialization))
            throw new InvalidOperationException("Specialization is required.");
        if (string.IsNullOrWhiteSpace(doctor.Phone))
            throw new InvalidOperationException("Phone number is required.");
        if (doctor.DepartmentId <= 0)
            throw new InvalidOperationException("Please select a department.");
    }
}

public sealed class AppointmentService(AppUser? currentUser = null)
{
    private readonly AppointmentRepository repository = new();

    public Task<List<Appointment>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.GetAllAsync(actor, cancellationToken);
    }

    public Task<List<Appointment>> SearchAsync(
        string keyword,
        string? statusFilter = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.SearchAsync(keyword, statusFilter, actor, cancellationToken);
    }

    public Task AddAsync(Appointment appointment, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        ValidateAppointment(appointment);
        return repository.AddAsync(appointment, actor, cancellationToken);
    }

    public Task UpdateAsync(Appointment appointment, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        if (appointment.AppointmentId <= 0)
            throw new InvalidOperationException("Please select a valid appointment.");
        ValidateAppointment(appointment);
        return repository.UpdateAsync(appointment, actor, cancellationToken);
    }

    public Task DeleteAsync(int appointmentId, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.DeleteAsync(appointmentId, actor, cancellationToken);
    }

    private static void ValidateAppointment(Appointment appointment)
    {
        if (appointment.PatientId <= 0)
            throw new InvalidOperationException("Please select a valid patient.");
        if (appointment.DoctorId <= 0)
            throw new InvalidOperationException("Please select a valid doctor.");
        if (string.IsNullOrWhiteSpace(appointment.Reason))
            throw new InvalidOperationException("Appointment reason is required.");
        if (!AppointmentStatuses.IsValid(appointment.Status))
            throw new InvalidOperationException("Please select a valid appointment status.");
    }
}

public sealed class AdmissionService(AppUser? currentUser = null)
{
    private readonly AdmissionRepository repository = new();

    public Task<List<Admission>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.GetAllAsync(actor, cancellationToken);
    }

    public Task<List<Admission>> SearchAsync(
        string keyword,
        string? statusFilter = null,
        CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.SearchAsync(keyword, statusFilter, actor, cancellationToken);
    }

    public Task AddAsync(Admission admission, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.AddAsync(admission, actor, cancellationToken);
    }

    public Task UpdateAsync(Admission admission, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.UpdateAsync(admission, actor, cancellationToken);
    }

    public Task DeleteAsync(int admissionId, CancellationToken cancellationToken = default)
    {
        AppUser actor = AppSession.RequireClinicalAccess(currentUser);
        return repository.DeleteAsync(admissionId, actor, cancellationToken);
    }
}
