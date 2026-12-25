using HMS.Models;

namespace HMS.Services;

/// <summary>
/// Holds the identity of the signed-in user for the current desktop
/// session and provides scoped identity authorization checks for services
/// and repositories.
/// </summary>
public static class AppSession
{
    private static readonly object SyncRoot = new();
    private static AppUser? current;

    public static AppUser? Current
    {
        get
        {
            lock (SyncRoot)
            {
                return current;
            }
        }
    }

    public static bool IsAuthenticated => Current != null;

    public static int UserId => Current?.UserId ?? 0;

    public static string Username => Current?.Username ?? string.Empty;

    public static void Start(AppUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        lock (SyncRoot)
        {
            current = user;
        }
    }

    public static void End()
    {
        lock (SyncRoot)
        {
            current = null;
        }
    }

    public static AppUser RequireAuthenticated(AppUser? actingUser = null)
    {
        AppUser? user = actingUser ?? Current;

        if (user == null)
        {
            throw new UnauthorizedAccessException(
                "You must be signed in to perform this action."
            );
        }

        return user;
    }

    public static AppUser RequireRole(params string[] allowedRoles)
    {
        return RequireRole(null, allowedRoles);
    }

    public static AppUser RequireRole(
        AppUser? actingUser,
        params string[] allowedRoles)
    {
        AppUser user = RequireAuthenticated(actingUser);

        if (allowedRoles.Length == 0 ||
            !allowedRoles.Contains(user.Role))
        {
            throw new UnauthorizedAccessException(
                "Your account does not have permission to perform this action."
            );
        }

        return user;
    }

    public static AppUser RequireAdministrator(AppUser? actingUser = null)
    {
        return RequireRole(actingUser, UserRoles.Administrator);
    }

    public static AppUser RequireBillingAccess(AppUser? actingUser = null)
    {
        return RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Receptionist
        );
    }

    public static AppUser RequireClinicalAccess(AppUser? actingUser = null)
    {
        return RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Receptionist
        );
    }

    public static AppUser RequireDoctor(int? doctorId = null)
    {
        return RequireDoctor(null, doctorId);
    }

    public static AppUser RequireDoctor(
        AppUser? actingUser,
        int? doctorId = null)
    {
        AppUser user = RequireRole(actingUser, UserRoles.Doctor);

        if (!user.DoctorId.HasValue)
        {
            throw new UnauthorizedAccessException(
                "This doctor account is not linked to a doctor profile."
            );
        }

        if (doctorId.HasValue && user.DoctorId != doctorId.Value)
        {
            throw new UnauthorizedAccessException(
                "You can only access your own clinical records."
            );
        }

        return user;
    }

    public static AppUser RequireLaboratoryTechnician(AppUser? actingUser = null)
    {
        return RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.LaboratoryTechnician
        );
    }

    public static AppUser RequirePharmacist(AppUser? actingUser = null)
    {
        return RequireRole(
            actingUser,
            UserRoles.Administrator,
            UserRoles.Pharmacist
        );
    }
}
