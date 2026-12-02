using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models.ViewModels;
using TecnoEdu.Services;

namespace TecnoEdu.Controllers;

[Authorize(Policy = "InstituteAccount")]
public class InstituteReservationsController : Controller
{
    private readonly TecnoEduDbContext _db;
    private readonly ISeatAvailabilityService _service;

    public InstituteReservationsController(
        TecnoEduDbContext db,
        ISeatAvailabilityService service)
    {
        _db = db;
        _service = service;
    }

    public async Task<IActionResult> Index(string? status)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return Challenge();

        var allowed = new[] { "Pending", "Confirmed", "Rejected", "Cancelled" };

        if (!string.IsNullOrEmpty(status) && !allowed.Contains(status))
            return BadRequest("Estado no valido.");

        var query = _db.Reservations.AsNoTracking()
            .Where(r =>
                r.CourseOffering.Course.Institute.InstituteUsers.Any(i =>
                    i.UserId == userId &&
                    i.IsActive &&
                    i.InternalRole == "Owner"));

        if (!string.IsNullOrEmpty(status))
            query = query.Where(r => r.Status == status);

        var reservations = await query
            .OrderBy(r => r.Status == "Pending" ? 0 : 1)
            .ThenByDescending(r => r.RequestedAt)
            .Select(r => new InstituteReservationItem
            {
                ReservationId = r.ReservationId,
                OfferingId = r.OfferingId,
                InstituteName = r.CourseOffering.Course.Institute.Name,
                CourseTitle = r.CourseOffering.Course.Title,
                StudentName = r.User.FullName,
                StudentEmail = r.User.Email ?? "",
                Status = r.Status,
                RequestedAt = r.RequestedAt
            })
            .ToListAsync();

        ViewBag.SelectedStatus = status ?? "";

        return View(reservations);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return Challenge();

        var result = await _service.ApproveAsync(id, userId);

        TempData["ReservationFeedback"] = result.InquiryMessage;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return Challenge();

        var result = await _service.RejectAsync(id, userId);

        TempData["ReservationFeedback"] = result.InquiryMessage;

        return RedirectToAction(nameof(Index));
    }
}