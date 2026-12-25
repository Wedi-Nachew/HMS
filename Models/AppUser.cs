namespace HMS.Models;

public class AppUser
{
    public int UserId { get; set; }

    public string Username { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Role { get; set; } = UserRoles.Receptionist;

    public int? DoctorId { get; set; }

    public string DoctorName { get; set; } = string.Empty;

    public bool MustChangePassword { get; set; }
}