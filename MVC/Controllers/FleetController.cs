using System;
using Microsoft.AspNetCore.Mvc;

namespace MVC.Controllers
{
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public class FleetController : Controller
    {
        #region Events

        [HttpGet]
        public IActionResult Index()
        {
            ViewData["Title"] = "Live Gujarat Fleet GPS Map & Telemetry";
            return View();
        }

        #endregion
    }
}