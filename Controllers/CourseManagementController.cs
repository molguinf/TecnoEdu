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
public class CourseManagementController : Controller
{
    private readonly TecnoEduDbContext _db;

    public CourseManagementController(TecnoEduDbContext db)
    {
        _db = db;
    }

    private string? UserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier);

    private IQueryable<Course> OwnedCourses()
    {
        return _db.Courses.Where(c => c.Institute.InstituteUsers.Any(x =>
            x.UserId == UserId && x.IsActive && x.InternalRole == "Owner"));
    }

    private Task<Course?> OwnedCourseAsync(int id)
    {
        return OwnedCourses().FirstOrDefaultAsync(c => c.CourseId == id);
    }

    private async Task FillFormOptionsAsync(CourseManagementForm form)
    {
        ViewBag.Categories = await _db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem
            {
                Value = c.CategoryId.ToString(),
                Text = c.Name
            })
            .ToListAsync();

        string[] modalities = { "Presencial", "Virtual", "Hibrida" };
        ViewBag.Modalities = new SelectList(modalities
            .Append(form.Modality)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct().Select(value => new SelectListItem(CatalogQueries.ModalityLabel(value), value)),
            "Value", "Text");
    }

    private static void Apply(Course course, CourseManagementForm form)
    {
        course.Title = form.Title.Trim();
        course.Description = form.Description.Trim();
        course.Requirements = form.Requirements?.Trim();
        course.DurationHours = form.DurationHours;
        course.Modality = form.Modality.Trim();
        course.CategoryId = form.CategoryId;
        course.IsActive = form.IsActive;
    }

    private IQueryable<Institute> ApprovedInstitutes() =>
        CatalogQueries.OwnedApprovedInstitutes(_db, UserId);

    private IActionResult PublicationBlocked()
    {
        TempData["CourseFeedback"] = CatalogQueries.PublishingRequiresApproval;
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.CanPublish = await ApprovedInstitutes().AnyAsync();
        var courses = await OwnedCourses().AsNoTracking()
            .OrderBy(c => c.Title)
            .Select(c => new CourseManagementItem
            {
                CourseId = c.CourseId,
                Title = c.Title,
                InstituteName = c.Institute.Name,
                CategoryName = c.Category.Name,
                Modality = c.Modality,
                CanPublish = c.Institute.VerificationStatus == CatalogQueries.ApprovedInstitute,
                IsActive = c.IsActive,
                OfferingCount = c.Offerings.Count()
            })
            .ToListAsync();

        return View(courses);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        if (!await ApprovedInstitutes().AnyAsync())
            return PublicationBlocked();

        var form = new CourseManagementForm();
        await FillFormOptionsAsync(form);
        return View("Form", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CourseManagementForm form)
    {
        var instituteId = await ApprovedInstitutes().Select(i => (int?)i.InstituteId)
            .FirstOrDefaultAsync();

        if (instituteId is null)
            return PublicationBlocked();

        if (!await _db.Categories.AnyAsync(c =>
            c.CategoryId == form.CategoryId))
        {
            ModelState.AddModelError(
                nameof(form.CategoryId), "Select a valid category.");
        }

        if (!ModelState.IsValid)
        {
            await FillFormOptionsAsync(form);
            return View("Form", form);
        }

        var course = new Course
        {
            InstituteId = instituteId.Value
        };

        Apply(course, form);
        _db.Courses.Add(course);

        await _db.SaveChangesAsync();

        TempData["CourseFeedback"] = "Course created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var course = await OwnedCourseAsync(id);
        if (course is null)
            return NotFound();
        if (!await ApprovedInstitutes().AnyAsync(i => i.InstituteId == course.InstituteId))
            return PublicationBlocked();

        var form = new CourseManagementForm
        {
            CourseId = course.CourseId,
            Title = course.Title,
            Description = course.Description,
            Requirements = course.Requirements,
            DurationHours = course.DurationHours,
            Modality = course.Modality,
            CategoryId = course.CategoryId,
            IsActive = course.IsActive
        };

        await FillFormOptionsAsync(form);
        return View("Form", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CourseManagementForm form)
    {
        var course = await OwnedCourseAsync(form.CourseId);
        if (course is null)
            return NotFound();
        if (!await ApprovedInstitutes().AnyAsync(i => i.InstituteId == course.InstituteId))
            return PublicationBlocked();

        if (!await _db.Categories.AnyAsync(c =>
            c.CategoryId == form.CategoryId))
        {
            ModelState.AddModelError(
                nameof(form.CategoryId), "Select a valid category.");
        }

        if (!ModelState.IsValid)
        {
            await FillFormOptionsAsync(form);
            return View("Form", form);
        }

        Apply(course, form);
        await _db.SaveChangesAsync();

        TempData["CourseFeedback"] = "Course updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int id)
    {
        var course = await OwnedCourseAsync(id);
        if (course is null)
            return NotFound();
        if (!course.IsActive && !await ApprovedInstitutes().AnyAsync(i => i.InstituteId == course.InstituteId))
            return PublicationBlocked();

        course.IsActive = !course.IsActive;
        await _db.SaveChangesAsync();

        TempData["CourseFeedback"] =
            course.IsActive ? "Course activated." : "Course deactivated.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var course = await OwnedCourseAsync(id);
        if (course is null)
            return NotFound();

        var hasOfferings = await _db.CourseOfferings
            .AnyAsync(o => o.CourseId == id);

        if (hasOfferings)
        {
            TempData["CourseFeedback"] =
                "This course has related data. Deactivate it instead.";
            return RedirectToAction(nameof(Index));
        }

        _db.Courses.Remove(course);

        try
        {
            await _db.SaveChangesAsync();
            TempData["CourseFeedback"] = "Course deleted.";
        }
        catch (DbUpdateException)
        {
            TempData["CourseFeedback"] =
                "The course has related records and cannot be deleted.";
        }

        return RedirectToAction(nameof(Index));
    }
}
