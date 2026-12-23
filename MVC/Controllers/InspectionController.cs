using System;
using Microsoft.AspNetCore.Mvc;

namespace MVC.Controllers
{
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public class InspectionController : Controller
    {
        #region Events

        [HttpGet]
        public IActionResult Index()
        {
            ViewData["Title"] = "Vehicle Damage & Check-Out / Check-In Inspections";
            return View();
        }

        #endregion
    }
}