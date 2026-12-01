using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models;
using TecnoEdu.Models.ViewModels;
using TecnoEdu.Services;

namespace TecnoEdu.Controllers
{
    public class HomeController : Controller
    {
        private readonly TecnoEduDbContext _dbContext;

        public HomeController(TecnoEduDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // GET: /
        public async Task<IActionResult> Index()
        {
            var model = new HomeViewModel();
            model.Filters = await CatalogQueries.LoadFiltersAsync(_dbContext);

            // The 6 most recently added courses.
            var latestCourses = CatalogQueries.PublicCourses(_dbContext)
                .OrderByDescending(c => c.CourseId)
                .Take(6);
            model.LatestCourses = await CatalogQueries.ToCards(latestCourses).ToListAsync();

            return View(model);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
