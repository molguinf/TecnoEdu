namespace TecnoEdu.Models.ViewModels;

public class InstituteReservationItem
{
    public int ReservationId { get; set; }
    public int OfferingId { get; set; }
    public string InstituteName { get; set; } = "";
    public string CourseTitle { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string StudentEmail { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime RequestedAt { get; set; }
}