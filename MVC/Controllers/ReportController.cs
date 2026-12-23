using System;
using Microsoft.AspNetCore.Mvc;

namespace MVC.Controllers
{
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public class ReportController : Controller
    {
        #region Events

        [HttpGet]
        public IActionResult Index()
        {
            ViewData["Title"] = "Revenue, Fleet Utilization & Operating Cost Reports";
            return View();
        }

        #endregion
    }
}