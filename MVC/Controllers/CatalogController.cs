using System;
using Microsoft.AspNetCore.Mvc;

namespace MVC.Controllers
{
    public class CatalogController : Controller
    {
        #region Events

        [HttpGet]
        public IActionResult Index()
        {
            ViewData["Title"] = "Explore & Compare Gujarat Rental Fleet";
            return View();
        }

        [HttpGet]
        public IActionResult Details(int id)
        {
            ViewData["Title"] = "Vehicle Specifications & Live Price Quote";
            ViewData["VehicleId"] = id;
            return View();
        }

        #endregion
    }
}