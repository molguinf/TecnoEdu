using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models.Entities;
using TecnoEdu.Models.ViewModels;

namespace TecnoEdu.Controllers;

[Authorize(Roles = "Administrator")]
public class CategoryManagementController : Controller
{
    private readonly TecnoEduDbContext _db;

    public CategoryManagementController(TecnoEduDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var categories = await _db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryItem
            {
                CategoryId = c.CategoryId,
                Name = c.Name,
                Description = c.Description,
                CourseCount = c.Courses.Count()
            })
            .ToListAsync();

        return View(categories);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View("Form", new CategoryManagementForm());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoryManagementForm form)
    {
        await ValidateNameAsync(form);

        if (!ModelState.IsValid)
            return View("Form", form);

        _db.Categories.Add(new Category
        {
            Name = form.Name.Trim(),
            Description = form.Description?.Trim()
        });

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var category = await _db.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CategoryId == id);

        if (category is null)
            return NotFound();

        return View("Form", new CategoryManagementForm
        {
            CategoryId = category.CategoryId,
            Name = category.Name,
            Description = category.Description
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CategoryManagementForm form)
    {
        var category = await _db.Categories
            .FirstOrDefaultAsync(c => c.CategoryId == form.CategoryId);

        if (category is null)
            return NotFound();

        await ValidateNameAsync(form);

        if (!ModelState.IsValid)
            return View("Form", form);

        category.Name = form.Name.Trim();
        category.Description = form.Description?.Trim();

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateNameAsync(CategoryManagementForm form)
    {
        if (string.IsNullOrWhiteSpace(form.Name))
        {
            ModelState.AddModelError(nameof(form.Name), "Name is required.");
            return;
        }

        var name = form.Name.Trim();

        if (await _db.Categories.AnyAsync(c =>
            c.CategoryId != form.CategoryId &&
            c.Name == name))
        {
            ModelState.AddModelError(
                nameof(form.Name), "A category with this name already exists.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await _db.Categories
            .FirstOrDefaultAsync(c => c.CategoryId == id);

        if (category is null)
            return NotFound();

        if (await _db.Courses.AnyAsync(c => c.CategoryId == id))
        {
            TempData["CategoryFeedback"] =
                "This category has courses and cannot be deleted.";
            return RedirectToAction(nameof(Index));
        }

        _db.Categories.Remove(category);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            TempData["CategoryFeedback"] =
                "The category has related records and cannot be deleted.";
        }

        return RedirectToAction(nameof(Index));
    }
}
