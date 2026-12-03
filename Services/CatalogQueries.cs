using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models.Entities;
using TecnoEdu.Models.ViewModels;

namespace TecnoEdu.Services
{
    // Queries shared by the public pages (Home, Courses, Institutes, Categories),
    // so every page follows the same rules about what visitors can see.
    public static class CatalogQueries
    {
        public const string ApprovedInstitute = "Approved";
        public const string PublishingRequiresApproval = "Your institute must be approved before you can publish courses or course sessions.";

        public static IQueryable<Institute> OwnedApprovedInstitutes(TecnoEduDbContext db, string? userId)
        {
            return ApprovedInstitutes(db).Where(i => i.InstituteUsers.Any(u =>
                u.UserId == userId && u.IsActive && u.InternalRole == "Owner"));
        }

        public static string ModalityLabel(string value) => value.Trim().ToLowerInvariant() switch
        {
            "presencial" or "in-person" => "In-person",
            "virtual" or "online" => "Online",
            "hibrida" or "híbrida" or "semipresencial" or "hybrid" => "Hybrid",
            _ => value
        };

        public static string? SafeWebUrl(string? value)
        {
            return Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                && !string.IsNullOrEmpty(uri.Host)
                ? uri.AbsoluteUri : null;
        }

        public const string OpenOffering = "Open";
        public const string ConfirmedReservation = "Confirmed";

        // Institutes that an administrator already approved.
        public static IQueryable<Institute> ApprovedInstitutes(TecnoEduDbContext db)
        {
            return db.Institutes.Where(i => i.VerificationStatus == ApprovedInstitute);
        }

        // Active courses that belong to an approved institute.
        public static IQueryable<Course> PublicCourses(TecnoEduDbContext db)
        {
            return db.Courses.Where(c => c.IsActive && c.Institute.VerificationStatus == ApprovedInstitute);
        }

        // Turns courses into the small card shown in lists.
        public static IQueryable<CourseCard> ToCards(IQueryable<Course> courses)
        {
            return courses.Select(c => new CourseCard
            {
                CourseId = c.CourseId,
                Title = c.Title,
                CategoryId = c.CategoryId,
                CategoryName = c.Category.Name,
                InstituteName = c.Institute.Name,
                DurationHours = c.DurationHours,
                Modality = c.Modality
            });
        }

        // Search form options: every category and the modalities in use.
        public static async Task<CourseFilterViewModel> LoadFiltersAsync(TecnoEduDbContext db)
        {
            var filters = new CourseFilterViewModel();

            filters.Categories = await db.Categories
                .OrderBy(c => c.Name)
                .Select(c => new CategoryItem { CategoryId = c.CategoryId, Name = c.Name })
                .ToListAsync();

            filters.Modalities = await PublicCourses(db)
                .Select(c => c.Modality)
                .Distinct()
                .OrderBy(m => m)
                .ToListAsync();

            return filters;
        }
    }
}
