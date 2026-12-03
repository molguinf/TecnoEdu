using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models.ViewModels;

namespace TecnoEdu.Services;

public class AdminReportPreviewService(TecnoEduDbContext db)
{
    public static ReportDefinition Describe(ReportType type) => type switch
    {
        ReportType.Courses => new("Course inventory", "Review existing courses, their categories and publication state.", null,
            ["Published", "Unpublished"]),
        ReportType.Sessions => new("Course sessions and capacity", "Compare session availability and confirmed seats.", "Session start date",
            ["Open", "Closed"]),
        ReportType.Reservations => new("Reservation register", "Review reservation requests by course, session and outcome.", "Request date (UTC)",
            ["Pending", "Confirmed", "Rejected", "Cancelled"]),
        ReportType.Institutes => new("Institute verification register", "Review institute locations and verification decisions.", "Decision date (UTC)",
            ["Pending", "Approved", "Rejected"]),
        _ => new("Courses with the most reservation requests", "Compare the ten most requested courses in the selected period.", "Request date (UTC)", [])
    };

    public Task<List<ReportInstitute>> InstitutesAsync() => db.Institutes.AsNoTracking()
        .OrderBy(i => i.Name).ThenBy(i => i.InstituteId)
        .Select(i => new ReportInstitute(i.InstituteId, i.Name)).ToListAsync();

    public Task<ReportTable> BuildAsync(ReportFilters filters) => filters.Type switch
    {
        ReportType.Courses => CoursesAsync(filters),
        ReportType.Sessions => SessionsAsync(filters),
        ReportType.Reservations => ReservationsAsync(filters),
        ReportType.Institutes => VerificationAsync(filters),
        _ => DemandAsync(filters)
    };

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Date(DateTime? value) => value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
    private static DateTime? Start(ReportFilters filters) => filters.From?.ToDateTime(TimeOnly.MinValue);
    private static DateTime? End(ReportFilters filters) => filters.To?.AddDays(1).ToDateTime(TimeOnly.MinValue);

    private async Task<ReportTable> CoursesAsync(ReportFilters filters)
    {
        var query = db.Courses.AsNoTracking();
        if (filters.InstituteId is int instituteId)
            query = query.Where(c => c.InstituteId == instituteId);

        var result = query.Select(c => new
        {
            c.CourseId, c.Title, Institute = c.Institute.Name, Category = c.Category.Name, c.Modality,
            Published = c.IsActive && c.Institute.VerificationStatus == CatalogQueries.ApprovedInstitute,
            Sessions = c.Offerings.Count()
        });

        if (filters.Status == "Published")
            result = result.Where(c => c.Published);
        if (filters.Status == "Unpublished")
            result = result.Where(c => !c.Published);

        var rows = await result.OrderBy(c => c.Title).ThenBy(c => c.CourseId).ToListAsync();
        return new(["Course", "Institute", "Category", "Modality", "Publication", "Sessions"],
            rows.Select(c => new[] { c.Title, c.Institute, c.Category, CatalogQueries.ModalityLabel(c.Modality),
                c.Published ? "Published" : "Unpublished", Number(c.Sessions) }).ToArray());
    }

    private async Task<ReportTable> SessionsAsync(ReportFilters filters)
    {
        var query = db.CourseOfferings.AsNoTracking();
        if (filters.InstituteId is int instituteId)
            query = query.Where(o => o.Course.InstituteId == instituteId);
        if (Start(filters) is DateTime start)
            query = query.Where(o => o.StartDate >= start);
        if (End(filters) is DateTime end)
            query = query.Where(o => o.StartDate < end);
        if (filters.Status is { } status)
            query = query.Where(o => o.Status == status);

        var rows = await query.OrderBy(o => o.StartDate).ThenBy(o => o.OfferingId)
            .Select(o => new
            {
                o.OfferingId, Course = o.Course.Title, Institute = o.Course.Institute.Name, o.StartDate, o.EndDate,
                o.Status, o.TotalCapacity, Confirmed = o.Reservations.Count(r => r.Status == CatalogQueries.ConfirmedReservation)
            }).ToListAsync();
        return new(["Session", "Course", "Institute", "Starts", "Ends", "Status", "Capacity", "Confirmed", "Seats left"],
            rows.Select(o => new[] { Number(o.OfferingId), o.Course, o.Institute, Date(o.StartDate), Date(o.EndDate),
                o.Status, Number(o.TotalCapacity), Number(o.Confirmed), Number(Math.Max(0, o.TotalCapacity - o.Confirmed)) }).ToArray());
    }

    private IQueryable<TecnoEdu.Models.Entities.Reservation> ReservationQuery(ReportFilters filters)
    {
        var query = db.Reservations.AsNoTracking();
        if (filters.InstituteId is int instituteId)
            query = query.Where(r => r.CourseOffering.Course.InstituteId == instituteId);
        if (Start(filters) is DateTime start)
            query = query.Where(r => r.RequestedAt >= start);
        if (End(filters) is DateTime end)
            query = query.Where(r => r.RequestedAt < end);
        return query;
    }

    private async Task<ReportTable> ReservationsAsync(ReportFilters filters)
    {
        var query = ReservationQuery(filters);
        if (filters.Status is { } status)
            query = query.Where(r => r.Status == status);

        var rows = await query.OrderByDescending(r => r.RequestedAt).ThenByDescending(r => r.ReservationId)
            .Select(r => new
            {
                r.ReservationId, r.OfferingId, Course = r.CourseOffering.Course.Title,
                Institute = r.CourseOffering.Course.Institute.Name, r.RequestedAt, r.Status
            }).ToListAsync();
        return new(["Request", "Session", "Course", "Institute", "Requested", "Status"],
            rows.Select(r => new[] { Number(r.ReservationId), Number(r.OfferingId), r.Course, r.Institute,
                Date(r.RequestedAt), r.Status }).ToArray());
    }

    private async Task<ReportTable> VerificationAsync(ReportFilters filters)
    {
        var query = db.Institutes.AsNoTracking();
        if (filters.InstituteId is int instituteId)
            query = query.Where(i => i.InstituteId == instituteId);
        if (filters.Status is { } status)
            query = query.Where(i => i.VerificationStatus == status);
        if (Start(filters) is DateTime start)
            query = query.Where(i => i.VerifiedAt >= start);
        if (End(filters) is DateTime end)
            query = query.Where(i => i.VerifiedAt < end);

        var rows = await query.OrderBy(i => i.Name).ThenBy(i => i.InstituteId)
            .Select(i => new { i.Name, i.City, i.VerificationStatus, i.VerifiedAt, i.VerificationReason }).ToListAsync();
        return new(["Institute", "Department", "Verification", "Decision date", "Rejection reason"],
            rows.Select(i => new[] { i.Name, i.City, i.VerificationStatus, Date(i.VerifiedAt), i.VerificationReason ?? "" }).ToArray());
    }

    private async Task<ReportTable> DemandAsync(ReportFilters filters)
    {
        var rows = await ReservationQuery(filters).GroupBy(r => new
            {
                r.CourseOffering.CourseId, Course = r.CourseOffering.Course.Title,
                Institute = r.CourseOffering.Course.Institute.Name
            })
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Course).ThenBy(g => g.Key.CourseId)
            .Select(g => new
            {
                g.Key.Course, g.Key.Institute, Requests = g.Count(),
                Pending = g.Count(r => r.Status == "Pending"), Confirmed = g.Count(r => r.Status == "Confirmed"),
                Rejected = g.Count(r => r.Status == "Rejected"), Cancelled = g.Count(r => r.Status == "Cancelled")
            })
            .Take(10).ToListAsync();
        return new(["Course", "Institute", "Requests", "Pending", "Confirmed", "Rejected", "Cancelled"],
            rows.Select(r => new[] { r.Course, r.Institute, Number(r.Requests), Number(r.Pending),
                Number(r.Confirmed), Number(r.Rejected), Number(r.Cancelled) }).ToArray());
    }
}
