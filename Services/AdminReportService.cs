using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models.ViewModels;

namespace TecnoEdu.Services;

public class AdminReportService(TecnoEduDbContext db)
{
    public async Task<AdminReport> GetAsync(DateOnly? from, DateOnly? to)
    {
        var start = from?.ToDateTime(TimeOnly.MinValue);
        var end = to?.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var reviews = db.Institutes.AsNoTracking();
        var publicCourses = CatalogQueries.PublicCourses(db);
        var offerings = db.CourseOfferings.Where(o => o.Status == CatalogQueries.OpenOffering
            && publicCourses.Any(c => c.CourseId == o.CourseId));
        var reservations = db.Reservations.AsNoTracking();

        if (start is { } lower)
        {
            reviews = reviews.Where(i => i.VerifiedAt >= lower);
            offerings = offerings.Where(o => o.StartDate >= lower);
            reservations = reservations.Where(r => r.RequestedAt >= lower);
        }
        if (end is { } upper)
        {
            reviews = reviews.Where(i => i.VerifiedAt < upper);
            offerings = offerings.Where(o => o.StartDate < upper);
            reservations = reservations.Where(r => r.RequestedAt < upper);
        }

        var courses = publicCourses;
        if (from.HasValue || to.HasValue)
            courses = courses.Where(c => offerings.Any(o => o.CourseId == c.CourseId));

        var now = DateTimeOffset.UtcNow;
        var locked = await db.Users.CountAsync(u => u.LockoutEnabled && u.LockoutEnd > now);
        var users = await db.Users.CountAsync();
        var metrics = new List<AdminMetric>
        {
            new("Approved institutes", await reviews.CountAsync(i => i.VerificationStatus == CatalogQueries.ApprovedInstitute)),
            new("Pending institutes", await db.Institutes.CountAsync(i => i.VerificationStatus == "Pending")),
            new("Rejected institutes", await reviews.CountAsync(i => i.VerificationStatus == "Rejected")),
            new("Published courses", await courses.CountAsync()),
            new("Published offerings", await offerings.CountAsync()),
            new("Full open sessions", await offerings.CountAsync(o =>
                o.Reservations.Count(r => r.Status == CatalogQueries.ConfirmedReservation) >= o.TotalCapacity)),
            new("Open sessions with no requests", await offerings.CountAsync(o => !o.Reservations.Any())),
            new("Active users", users - locked),
            new("Locked users", locked)
        };

        var reservationCounts = await reservations.GroupBy(r => r.Status)
            .ToDictionaryAsync(g => g.Key, g => g.Count());
        foreach (var status in new[] { "Pending", "Confirmed", "Rejected", "Cancelled" }
                     .Union(reservationCounts.Keys).OrderBy(status => status))
            metrics.Add(new($"Reservations: {status}", reservationCounts.GetValueOrDefault(status)));

        return new AdminReport(from, to, metrics);
    }
}
