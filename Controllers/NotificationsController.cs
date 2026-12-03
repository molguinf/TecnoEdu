using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models.ViewModels;

namespace TecnoEdu.Controllers;

[Authorize(Roles = "Student")]
public class NotificationsController(TecnoEduDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return Forbid();

        var decisions = await db.Reservations.AsNoTracking()
            .Where(r => r.UserId == userId && (r.DecisionStatus != null
                || r.Status == "Confirmed" || r.Status == "Rejected"))
            .OrderByDescending(r => r.DecidedAt ?? r.RequestedAt)
            .ThenByDescending(r => r.ReservationId)
            .Select(r => new ReservationNotification(
                r.CourseOffering.Course.Title, r.CourseOffering.Course.Institute.Name,
                r.CourseOffering.StartDate, r.DecisionStatus ?? r.Status, r.DecidedAt))
            .ToListAsync(cancellationToken);

        return View(decisions);
    }
}
