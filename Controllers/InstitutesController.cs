using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models.ViewModels;
using TecnoEdu.Services;

namespace TecnoEdu.Controllers
{
    public class InstitutesController : Controller
    {
        private readonly TecnoEduDbContext _dbContext;

        public InstitutesController(TecnoEduDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // GET: Institutes?search=tecno&city=Cochabamba
        public async Task<IActionResult> Index(string? search, string? city)
        {
            var model = new InstituteDirectoryViewModel
            {
                Search = search?.Trim() ?? "",
                City = city?.Trim() ?? ""
            };

            var approved = CatalogQueries.ApprovedInstitutes(_dbContext);

            // Cities for the drop-down list.
            model.Cities = await approved
                .Select(i => i.City.Trim())
                .Where(name => name != "")
                .Distinct()
                .OrderBy(name => name)
                .ToListAsync();

            var institutes = approved;
            if (model.Search != "")
            {
                institutes = institutes.Where(i => i.Name.Contains(model.Search));
            }
            if (model.City != "")
            {
                institutes = institutes.Where(i => i.City.Trim() == model.City);
            }

            model.Institutes = await institutes
                .OrderBy(i => i.Name)
                .ThenBy(i => i.InstituteId)
                .Select(i => new InstituteCard
                {
                    InstituteId = i.InstituteId,
                    Name = i.Name,
                    Address = i.Address,
                    City = i.City,
                    Phone = i.Phone,
                    Email = i.ContactEmail
                })
                .ToListAsync();

            return View(model);
        }

        // GET: Institutes/Details/5
        public async Task<IActionResult> Details(int id)
        {
            var institute = await CatalogQueries.ApprovedInstitutes(_dbContext)
                .FirstOrDefaultAsync(i => i.InstituteId == id);

            if (institute == null)
            {
                return NotFound();
            }

            var courses = CatalogQueries.PublicCourses(_dbContext)
                .Where(c => c.InstituteId == id)
                .OrderBy(c => c.Title);

            var model = new InstituteDetailsViewModel
            {
                InstituteId = institute.InstituteId,
                Name = institute.Name,
                Description = institute.Description,
                Address = institute.Address,
                City = institute.City,
                Phone = institute.Phone,
                Email = institute.ContactEmail,
                // Only http/https links are shown, so a value like "javascript:..." can't run.
                Website = SafeUrl(institute.Website),
                LogoUrl = SafeUrl(institute.LogoUrl),
                Courses = await CatalogQueries.ToCards(courses).ToListAsync()
            };

            return View(model);
        }

        private static string? SafeUrl(string? url)
        {
            if (Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                return uri.AbsoluteUri;
            }
            return null;
        }
    }
}
