using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models.Entities;
using TecnoEdu.Models.ViewModels;
using TecnoEdu.Services;

namespace TecnoEdu.Controllers;

[Authorize(Policy = "InstituteAccount")]
public class OfferingManagementController : Controller
{
    private readonly TecnoEduDbContext _db;

    public OfferingManagementController(TecnoEduDbContext db)
    {
        _db = db;
    }

    private string? CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier);

    private IQueryable<Course> OwnedCourses()
    {
        return _db.Courses.Where(c =>
            c.Institute.InstituteUsers.Any(x =>
                x.UserId == CurrentUserId &&
                x.IsActive &&
                x.InternalRole == "Owner"));
    }

    private IQueryable<CourseOffering> OwnedOfferings()
    {
        return OwnedCourses().SelectMany(c => c.Offerings);
    }

    private async Task FillCoursesAsync()
    {
        ViewBag.Courses = await OwnedCourses()
            .Where(c => c.Institute.VerificationStatus == CatalogQueries.ApprovedInstitute)
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Title)
            .Select(c => new SelectListItem
            {
                Value = c.CourseId.ToString(),
                Text = c.Title
            })
            .ToListAsync();
    }

    private void ValidateSession(OfferingManagementForm form)
    {
        if (decimal.Round(form.Price, 2) != form.Price)
            ModelState.AddModelError(nameof(form.Price), "Price must have at most two decimal places.");

        if (form.StartDate == default)
        {
            ModelState.AddModelError(
                nameof(form.StartDate),
                "A start date is required.");
        }

        if (form.EndDate.HasValue &&
            form.EndDate.Value.Date < form.StartDate.Date)
        {
            ModelState.AddModelError(
                nameof(form.EndDate),
                "End date cannot be before start date.");
        }
    }

    private static void Apply(
        CourseOffering offering,
        OfferingManagementForm form)
    {
        offering.StartDate = form.StartDate.Date;
        offering.EndDate = form.EndDate?.Date;
        offering.ScheduleDescription = form.ScheduleDescription.Trim();
        offering.Price = form.Price;
        offering.Currency = form.Currency.Trim();
        offering.TotalCapacity = form.TotalCapacity;
        offering.Status = form.IsOpen ? "Open" : "Closed";
    }

    private IQueryable<Institute> ApprovedInstitutes() =>
        CatalogQueries.OwnedApprovedInstitutes(_db, CurrentUserId);

    private IActionResult PublicationBlocked()
    {
        TempData["OfferingFeedback"] = CatalogQueries.PublishingRequiresApproval;
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Index(int? courseId)
    {
        ViewBag.CanPublish = await ApprovedInstitutes().AnyAsync(i => courseId == null || i.Courses.Any(c => c.CourseId == courseId));
        if (courseId.HasValue &&
            !await OwnedCourses().AnyAsync(
                c => c.CourseId == courseId.Value))
        {
            return NotFound();
        }

        var query = OwnedOfferings().AsNoTracking();

        if (courseId.HasValue)
            query = query.Where(o => o.CourseId == courseId.Value);

        var offerings = await query
            .OrderBy(o => o.Course.Title)
            .ThenByDescending(o => o.StartDate)
            .Select(o => new OfferingManagementItem
            {
                OfferingId = o.OfferingId,
                CourseId = o.CourseId,
                CourseTitle = o.Course.Title,
                StartDate = o.StartDate,
                EndDate = o.EndDate,
                ScheduleDescription = o.ScheduleDescription,
                Price = o.Price,
                Currency = o.Currency,
                TotalCapacity = o.TotalCapacity,
                ConfirmedCount = o.Reservations.Count(
                    r => r.Status == "Confirmed"),
                PendingCount = o.Reservations.Count(
                    r => r.Status == "Pending"),
                Status = o.Status,
                CanPublish = o.Course.Institute.VerificationStatus == CatalogQueries.ApprovedInstitute
            })
            .ToListAsync();

        ViewBag.CourseId = courseId;

        return View(offerings);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? courseId)
    {
        if (!await ApprovedInstitutes().AnyAsync(i => courseId == null || i.Courses.Any(c => c.CourseId == courseId)))
            return PublicationBlocked();

        var form = new OfferingManagementForm();

        if (courseId.HasValue &&
            await OwnedCourses().AnyAsync(c =>
                c.CourseId == courseId.Value && c.IsActive))
        {
            form.CourseId = courseId.Value;
        }

        await FillCoursesAsync();
        return View("Form", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(OfferingManagementForm form)
    {
        if (!await ApprovedInstitutes().AnyAsync())
            return PublicationBlocked();

        ValidateSession(form);

        if (!await OwnedCourses().AnyAsync(c =>
            c.CourseId == form.CourseId && c.IsActive &&
            c.Institute.VerificationStatus == CatalogQueries.ApprovedInstitute))
        {
            ModelState.AddModelError(
                nameof(form.CourseId),
                "Select an active course belonging to your institute.");
        }

        if (!ModelState.IsValid)
        {
            await FillCoursesAsync();
            return View("Form", form);
        }

        var offering = new CourseOffering
        {
            CourseId = form.CourseId
        };

        Apply(offering, form);

        _db.CourseOfferings.Add(offering);
        await _db.SaveChangesAsync();

        TempData["OfferingFeedback"] = "Course session created successfully.";
        return RedirectToAction(nameof(Index), new { courseId = form.CourseId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        if (await OwnedOfferings().AnyAsync(o => o.OfferingId == id
            && o.Course.Institute.VerificationStatus != CatalogQueries.ApprovedInstitute))
            return PublicationBlocked();

        var offering = await OwnedOfferings()
            .AsNoTracking()
            .Where(o => o.OfferingId == id)
            .Select(o => new OfferingManagementForm
            {
                OfferingId = o.OfferingId,
                CourseId = o.CourseId,
                CourseTitle = o.Course.Title,
                StartDate = o.StartDate,
                EndDate = o.EndDate,
                ScheduleDescription = o.ScheduleDescription,
                Price = o.Price,
                Currency = o.Currency,
                TotalCapacity = o.TotalCapacity,
                IsOpen = o.Status == "Open"
            })
            .FirstOrDefaultAsync();

        if (offering is null)
            return NotFound();

        return View("Form", offering);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(OfferingManagementForm form)
    {
        if (await OwnedOfferings().AnyAsync(o => o.OfferingId == form.OfferingId
            && o.Course.Institute.VerificationStatus != CatalogQueries.ApprovedInstitute))
            return PublicationBlocked();

        var owned = await OwnedOfferings()
            .AsNoTracking()
            .Where(o => o.OfferingId == form.OfferingId)
            .Select(o => new
            {
                o.CourseId,
                CourseTitle = o.Course.Title
            })
            .FirstOrDefaultAsync();

        if (owned is null)
            return NotFound();

        form.CourseId = owned.CourseId;
        form.CourseTitle = owned.CourseTitle;
        ModelState.Remove(nameof(form.CourseId));

        ValidateSession(form);

        if (!ModelState.IsValid)
            return View("Form", form);

        await using var tx = await _db.Database.BeginTransactionAsync();

        if (!await OfferingLock.AcquireAsync(_db, form.OfferingId))
            return Conflict("Offering is busy. Try again.");

        var offering = await OwnedOfferings()
            .FirstOrDefaultAsync(o =>
                o.OfferingId == form.OfferingId);

        if (offering is null)
            return NotFound();

        var confirmedCount = await _db.Reservations.CountAsync(r =>
            r.OfferingId == offering.OfferingId &&
            r.Status == "Confirmed");

        if (form.TotalCapacity < confirmedCount)
        {
            ModelState.AddModelError(
                nameof(form.TotalCapacity),
                "Capacity cannot be lower than confirmed reservations.");

            return View("Form", form);
        }

        Apply(offering, form);

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["OfferingFeedback"] = "Course session updated successfully.";
        return RedirectToAction(nameof(Index), new { courseId = form.CourseId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int id)
    {
        if (await OwnedOfferings().AnyAsync(o => o.OfferingId == id && o.Status != "Open"
            && o.Course.Institute.VerificationStatus != CatalogQueries.ApprovedInstitute))
            return PublicationBlocked();

        if (!await OwnedOfferings().AnyAsync(o => o.OfferingId == id))
            return NotFound();

        await using var tx = await _db.Database.BeginTransactionAsync();

        if (!await OfferingLock.AcquireAsync(_db, id))
            return Conflict("Offering is busy. Try again.");

        var offering = await OwnedOfferings()
            .FirstOrDefaultAsync(o => o.OfferingId == id);

        if (offering is null)
            return NotFound();

        offering.Status =
            offering.Status == "Open" ? "Closed" : "Open";

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["OfferingFeedback"] =
            offering.Status == "Open" ? "Course session opened." : "Course session closed.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await OwnedOfferings().AnyAsync(o => o.OfferingId == id))
            return NotFound();

        await using var tx = await _db.Database.BeginTransactionAsync();

        if (!await OfferingLock.AcquireAsync(_db, id))
            return Conflict("Offering is busy. Try again.");

        var offering = await OwnedOfferings()
            .FirstOrDefaultAsync(o => o.OfferingId == id);

        if (offering is null)
            return NotFound();

        if (await _db.Reservations.AnyAsync(r => r.OfferingId == id))
        {
            TempData["OfferingFeedback"] =
                "This offering has reservations. Close it instead.";
            return RedirectToAction(nameof(Index));
        }

        _db.CourseOfferings.Remove(offering);

        try
        {
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["OfferingFeedback"] = "Course session deleted.";
        }
        catch (DbUpdateException)
        {
            TempData["OfferingFeedback"] =
                "Offering cannot be deleted because it has related data.";
        }

        return RedirectToAction(nameof(Index));
    }

}
