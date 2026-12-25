using HMS.Models;

namespace HMS.Models;

public class DashboardData
{
    public int TotalPatients { get; set; }

    public int TotalDoctors { get; set; }

    public int TotalDepartments { get; set; }

    public int TodayAppointments { get; set; }

    public int ActiveAdmissions { get; set; }

    public decimal OutstandingBalance { get; set; }

    public List<Appointment> UpcomingAppointments { get; set; } = new();
}