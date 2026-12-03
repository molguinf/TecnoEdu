using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models.Entities;
using TecnoEdu.Models.ViewModels;
using TecnoEdu.Services;

namespace TecnoEdu.Controllers;

[Authorize(Roles = "Administrator")]
[AutoValidateAntiforgeryToken]
public class AdminController(
    TecnoEduDbContext db, UserManager<ApplicationUser> users, AdminReportService dashboard,
    AdminReportPreviewService reports) : Controller
{
    public async Task<IActionResult> Index() => View(await dashboard.GetAsync(null, null));

    public async Task<IActionResult> Institutes() => View(await db.Institutes.AsNoTracking()
        .Where(i => i.VerificationStatus == "Pending").OrderBy(i => i.Name).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Review(int id)
    {
        var institute = await db.Institutes.AsNoTracking().SingleOrDefaultAsync(i => i.InstituteId == id);
        return institute is null ? NotFound() : View(institute);
    }

    [HttpPost]
    public async Task<IActionResult> Review(int id, string decision, string? reason)
    {
        if (decision is not ("Approved" or "Rejected"))
            return BadRequest();

        reason = reason?.Trim();
        if (reason?.Length > 500 || (decision == "Rejected" && string.IsNullOrEmpty(reason)))
        {
            TempData["AdminFeedback"] = "Enter a rejection reason of up to 500 characters.";
            return RedirectToAction(nameof(Review), new { id });
        }

        var reviewerId = users.GetUserId(User);
        if (reviewerId is null)
            return Forbid();

        var now = DateTime.UtcNow;
        var updated = await db.Institutes
            .Where(i => i.InstituteId == id && i.VerificationStatus == "Pending")
            .ExecuteUpdateAsync(update => update
                .SetProperty(i => i.VerificationStatus, decision)
                .SetProperty(i => i.VerifiedAt, now)
                .SetProperty(i => i.VerifiedByUserId, reviewerId)
                .SetProperty(i => i.VerificationReason, decision == "Rejected" ? reason : null));

        TempData["AdminFeedback"] = updated == 1
            ? $"Institute {decision.ToLowerInvariant()}."
            : "This institute is no longer pending.";
        return RedirectToAction(nameof(Review), new { id });
    }

    public async Task<IActionResult> Accounts(string? search, string? role, string? status, int page = 1)
    {
        const int pageSize = 15;
        var now = DateTimeOffset.UtcNow;
        var query = db.Users.AsNoTracking();
        search = search?.Trim();
        if (!string.IsNullOrEmpty(search))
            query = query.Where(u => u.FullName.Contains(search) || (u.Email != null && u.Email.Contains(search)));

        var memberships = from membership in db.UserRoles
                          join userRole in db.Roles on membership.RoleId equals userRole.Id
                          select new { membership.UserId, userRole.Name };
        if (!string.IsNullOrEmpty(role))
            query = query.Where(u => memberships.Any(m => m.UserId == u.Id && m.Name == role));

        if (status == "Locked")
            query = query.Where(u => u.LockoutEnabled && u.LockoutEnd > now);
        if (status == "Active")
            query = query.Where(u => !u.LockoutEnabled || u.LockoutEnd == null || u.LockoutEnd <= now);

        var pageCount = Math.Max(1, (int)Math.Ceiling(await query.CountAsync() / (double)pageSize));
        page = Math.Clamp(page, 1, pageCount);
        var entries = await query.OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new { u.Id, u.FullName, u.Email, Locked = u.LockoutEnabled && u.LockoutEnd > now })
            .ToListAsync();
        var ids = entries.Select(u => u.Id).ToArray();
        var assignedRoles = (await memberships.Where(m => ids.Contains(m.UserId)).ToListAsync())
            .ToLookup(m => m.UserId, m => m.Name);

        var rows = entries.Select(u => new AdminAccount(u.Id, u.FullName, u.Email, u.Locked,
            assignedRoles[u.Id].OfType<string>().OrderBy(name => name).ToArray())).ToArray();
        var roles = await db.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync();
        return View(new AdminAccounts(rows, roles, search, role, status, page, pageCount));
    }

    [HttpPost]
    public async Task<IActionResult> SetLockout(string id, bool? locked)
    {
        if (!ModelState.IsValid || string.IsNullOrEmpty(id) || locked is null)
            return BadRequest();
        if (id == users.GetUserId(User))
            return Forbid();

        var account = await users.FindByIdAsync(id);
        if (account is null)
            return NotFound();
        if (await users.IsInRoleAsync(account, "Administrator"))
            return Forbid();

        account.LockoutEnabled = true;
        account.LockoutEnd = locked.Value ? DateTimeOffset.MaxValue : null;
        account.AccessFailedCount = 0;
        account.SecurityStamp = Guid.NewGuid().ToString();
        var result = await users.UpdateAsync(account);
        TempData["AdminFeedback"] = result.Succeeded
            ? (locked.Value ? "Account locked." : "Account unlocked.")
            : string.Join(" ", result.Errors.Select(error => error.Description));
        return RedirectToAction(nameof(Accounts));
    }

    [HttpGet]
    public async Task<IActionResult> Reports(ReportFilters filters, bool csv = false)
    {
        var definition = AdminReportPreviewService.Describe(filters.Type);
        var institutes = await reports.InstitutesAsync();

        if (!Enum.IsDefined(filters.Type))
            ModelState.AddModelError(nameof(filters.Type), "Select a valid report type.");
        if (filters.InstituteId is int instituteId && !institutes.Any(i => i.Id == instituteId))
            ModelState.AddModelError(nameof(filters.InstituteId), "Select an existing institute.");
        if (filters.Status is { } status && !definition.Statuses.Contains(status))
            ModelState.AddModelError(nameof(filters.Status), "Select a status available for this report.");
        if (definition.DateLabel is null)
        {
            filters.From = null;
            filters.To = null;
        }
        if (filters.From > filters.To || filters.To == DateOnly.MaxValue)
            ModelState.AddModelError("", "Enter a valid date range.");

        if (!ModelState.IsValid)
            return View(new ReportPreview(filters, definition, institutes, null));

        var table = await reports.BuildAsync(filters);
        if (!csv)
            return View(new ReportPreview(filters, definition, institutes, table));

        var csvRows = table.Rows.Prepend(table.Columns)
            .Select(row => string.Join(",", row.Select(CsvCell)));
        var bytes = System.Text.Encoding.UTF8.GetBytes("\uFEFF" + string.Join("\r\n", csvRows) + "\r\n");
        return File(bytes, "text/csv; charset=utf-8",
            $"tecnoedu-{filters.Type.ToString().ToLowerInvariant()}.csv");
    }

    private static string CsvCell(string value)
    {
        var trimmed = value.TrimStart();
        if (trimmed.Length > 0 && trimmed[0] is '=' or '+' or '-' or '@')
            value = "'" + value;

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
