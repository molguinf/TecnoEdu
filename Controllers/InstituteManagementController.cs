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
public class InstituteManagementController : Controller
{
    private readonly TecnoEduDbContext _db;

    public InstituteManagementController(TecnoEduDbContext db)
    {
        _db = db;
    }

    private string? CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier);

    private void FillDepartments(InstituteProfileForm form)
    {
        string[] departments =
        {
            "Beni", "Chuquisaca", "Cochabamba", "La Paz", "Oruro",
            "Pando", "Potosí", "Santa Cruz", "Tarija"
        };

        ViewBag.Departments = new SelectList(departments
            .Append(form.City)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct());
    }

    private IQueryable<Institute> OwnedInstitutes()
    {
        return _db.Institutes.Where(i => i.InstituteUsers.Any(x =>
            x.UserId == CurrentUserId && x.IsActive && x.InternalRole == "Owner"));
    }

    private async Task<bool> IsOwnerAsync(int instituteId)
    {
        return await OwnedInstitutes().AnyAsync(i => i.InstituteId == instituteId);
    }

    private static InstituteProfileForm ToForm(Institute institute)
    {
        return new InstituteProfileForm
        {
            Id = institute.InstituteId,
            Name = institute.Name,
            Description = institute.Description,
            City = institute.City,
            Address = institute.Address,
            Email = institute.ContactEmail,
            Website = institute.Website,
            VerificationStatus = institute.VerificationStatus,
            Phone = institute.Phone
        };
    }

    private static void ApplyForm(
        Institute institute,
        InstituteProfileForm form)
    {
        institute.Name = form.Name.Trim();
        institute.Description = form.Description.Trim();
        institute.City = form.City.Trim();
        institute.Address = form.Address.Trim();
        institute.ContactEmail = form.Email.Trim();
        institute.Website = string.IsNullOrWhiteSpace(form.Website) ? null : form.Website.Trim();
        institute.Phone = form.Phone.Trim();
    }

    private void ValidateWebsite(InstituteProfileForm form)
    {
        if (!string.IsNullOrWhiteSpace(form.Website) && CatalogQueries.SafeWebUrl(form.Website) is null)
            ModelState.AddModelError(nameof(form.Website), "Enter a full website address starting with http:// or https://.");
    }

    // GET: /InstituteManagement
    public async Task<IActionResult> Index()
    {
        var institutes = await OwnedInstitutes()
            .AsNoTracking()
            .OrderBy(i => i.Name)
            .ToListAsync();

        return View(institutes.Select(ToForm).ToList());
    }

    // GET: /InstituteManagement/Details/1
    public async Task<IActionResult> Details(int id)
    {
        var institute = await _db.Institutes
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.InstituteId == id);

        if (institute == null)
            return NotFound();

        if (!await IsOwnerAsync(id))
            return Forbid();

        return View(ToForm(institute));
    }

    // GET: /InstituteManagement/Create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        if (await OwnedInstitutes().AnyAsync())
        {
            return RedirectToAction(nameof(Index));
        }

        var form = new InstituteProfileForm();
        FillDepartments(form);
        return View(form);
    }

    // POST: /InstituteManagement/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        InstituteProfileForm form)
    {
        ValidateWebsite(form);
        if (!ModelState.IsValid)
        {
            FillDepartments(form);
            return View(form);
        }

        var userId = CurrentUserId;

        if (string.IsNullOrWhiteSpace(userId))
            return Challenge();

        if (await OwnedInstitutes().AnyAsync())
        {
            return Conflict(
                "This account already manages an institute.");
        }

        var institute = new Institute
        {
            VerificationStatus = "Pending"
        };

        ApplyForm(institute, form);

        institute.InstituteUsers.Add(new InstituteUser
        {
            UserId = userId,
            InternalRole = "Owner",
            IsActive = true
        });

        _db.Institutes.Add(institute);

        await _db.SaveChangesAsync();

        return RedirectToAction(
            nameof(Details),
            new { id = institute.InstituteId });
    }

    // GET: /InstituteManagement/Edit/1
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var institute = await _db.Institutes
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.InstituteId == id);

        if (institute == null)
            return NotFound();

        if (!await IsOwnerAsync(id))
            return Forbid();

        var form = ToForm(institute);
        FillDepartments(form);
        return View(form);
    }

    // POST: /InstituteManagement/Edit/1
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        InstituteProfileForm form)
    {
        if (id != form.Id)
            return NotFound();

        var institute = await _db.Institutes
            .FirstOrDefaultAsync(i => i.InstituteId == id);

        if (institute == null)
            return NotFound();

        if (!await IsOwnerAsync(id))
            return Forbid();

        ValidateWebsite(form);
        if (!ModelState.IsValid)
        {
            FillDepartments(form);
            return View(form);
        }

        ApplyForm(institute, form);

        await _db.SaveChangesAsync();

        return RedirectToAction(
            nameof(Details),
            new { id });
    }

    // GET: /InstituteManagement/Delete/1
    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var institute = await _db.Institutes
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.InstituteId == id);

        if (institute == null)
            return NotFound();

        if (!await IsOwnerAsync(id))
            return Forbid();

        return View(ToForm(institute));
    }

    // POST: /InstituteManagement/Delete/1
    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var institute = await _db.Institutes
            .Include(i => i.InstituteUsers)
            .FirstOrDefaultAsync(i => i.InstituteId == id);

        if (institute == null)
            return NotFound();

        if (!await IsOwnerAsync(id))
            return Forbid();

        var hasCourses = await _db.Courses
            .AnyAsync(c => c.InstituteId == id);

        if (hasCourses)
        {
            ModelState.AddModelError(
                "",
                "Cannot delete an institute with related courses.");

            return View("Delete", ToForm(institute));
        }

        _db.InstituteUsers.RemoveRange(institute.InstituteUsers);
        _db.Institutes.Remove(institute);

        await _db.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }
}
