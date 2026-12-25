namespace HMS.Models;

public static class UserRoles
{
    public const string Administrator = "Administrator";

    public const string Receptionist = "Receptionist";

    public const string Doctor = "Doctor";

    public const string LaboratoryTechnician = "Laboratory Technician";

    public const string Pharmacist = "Pharmacist";

    public static readonly string[] All =
    {
        Administrator,
        Receptionist,
        Doctor,
        LaboratoryTechnician,
        Pharmacist
    };

    public static string Normalize(string role)
    {
        return role.Trim().ToLowerInvariant() switch
        {
            "admin" => Administrator,
            "administrator" => Administrator,
            "receptionist" => Receptionist,
            "doctor" => Doctor,
            "lab technician" => LaboratoryTechnician,
            "laboratory technician" => LaboratoryTechnician,
            "pharmacist" => Pharmacist,
            "pharma" => Pharmacist,
            _ => throw new ArgumentException("Unknown user role.")
        };
    }
}