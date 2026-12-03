using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models.ViewModels;
using TecnoEdu.Services;

namespace TecnoEdu.Controllers
{
    public class CoursesController : Controller
    {
        private const int PageSize = 9;
        private readonly TecnoEduDbContext _dbContext;
        private readonly ISeatAvailabilityService _seatService;

        public CoursesController(TecnoEduDbContext dbContext, ISeatAvailabilityService seatService)
        {
            _dbContext = dbContext;
            _seatService = seatService;
        }

        // GET: Courses?search=web&modality=Presencial&categoryId=1&page=2
        public async Task<IActionResult> Index(string? search, string? modality, int? categoryId, int page = 1)
        {
            var filters = await CatalogQueries.LoadFiltersAsync(_dbContext);
            filters.Search = search?.Trim() ?? "";
            filters.Modality = modality?.Trim() ?? "";
            filters.CategoryId = categoryId;

            // 1. Apply the filters the visitor chose.
            var courses = CatalogQueries.PublicCourses(_dbContext);
            if (filters.Search != "")
            {
                courses = courses.Where(c => c.Title.Contains(filters.Search)
                    || c.Description.Contains(filters.Search)
                    || c.Institute.Name.Contains(filters.Search));
            }
            if (filters.Modality != "")
            {
                courses = courses.Where(c => c.Modality == filters.Modality);
            }
            if (categoryId != null)
            {
                courses = courses.Where(c => c.CategoryId == categoryId);
            }

            // 2. Work out the pages. A page number out of range goes to the closest valid page.
            int totalCourses = await courses.CountAsync();
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCourses / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            // 3. Load only the courses of the current page.
            //    Ordering by id after the title keeps courses with the same title on a fixed page.
            var pageOfCourses = courses
                .OrderBy(c => c.Title)
                .ThenBy(c => c.CourseId)
                .Skip((page - 1) * PageSize)
                .Take(PageSize);

            var model = new CourseCatalogViewModel
            {
                Filters = filters,
                Courses = await CatalogQueries.ToCards(pageOfCourses).ToListAsync(),
                TotalCourses = totalCourses,
                Page = page,
                TotalPages = totalPages
            };

            return View(model);
        }

        [HttpPost]
        [Authorize(Roles = "Student")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReserveSeat(int id, int offerId)
        {
            var belongsToCourse = await CatalogQueries.PublicCourses(_dbContext)
                .AnyAsync(c => c.CourseId == id && c.Offerings.Any(o => o.OfferingId == offerId));
            if (!belongsToCourse)
                return NotFound();

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return Challenge();

            var result = await _seatService.ReserveAsync(offerId, userId);
            TempData["ReservationFeedback"] = result.InquiryMessage;
            TempData["ReservationSuccess"] = result.Success;
            return RedirectToAction(nameof(Details), new { id });
        }

        // GET: Courses/Details/5
        public async Task<IActionResult> Details(int id)
        {
            var model = await CatalogQueries.PublicCourses(_dbContext)
                .Where(c => c.CourseId == id)
                .Select(c => new CourseDetailsViewModel
                {
                    CourseId = c.CourseId,
                    Title = c.Title,
                    Description = c.Description,
                    Requirements = c.Requirements,
                    DurationHours = c.DurationHours,
                    Modality = c.Modality,
                    CategoryId = c.CategoryId,
                    CategoryName = c.Category.Name,
                    InstituteId = c.InstituteId,
                    InstituteName = c.Institute.Name,
                    InstituteCity = c.Institute.City,
                    InstitutePhone = c.Institute.Phone,
                    InstituteEmail = c.Institute.ContactEmail,
                    // Open offers only. Free seats = capacity minus confirmed reservations.
                    Offers = c.Offerings
                        .Where(o => o.Status == CatalogQueries.OpenOffering)
                        .OrderBy(o => o.StartDate)
                        .Select(o => new OfferSummary
                        {
                            OfferId = o.OfferingId,
                            StartDate = o.StartDate,
                            EndDate = o.EndDate,
                            Schedule = o.ScheduleDescription,
                            Price = o.Price,
                            Currency = o.Currency,
                            AvailableSeats = o.TotalCapacity
                                - o.Reservations.Count(r => r.Status == CatalogQueries.ConfirmedReservation)
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync();

            if (model == null)
            {
                return NotFound();
            }

            return View(model);
        }
    }
}
