namespace TecnoEdu.Models.ViewModels;

public record ReservationNotification(
    string Course, string Institute, DateTime StartDate, string Decision, DateTime? DecidedAt);
