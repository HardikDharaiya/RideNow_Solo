using System;
using Microsoft.AspNetCore.Mvc;

namespace MVC.Controllers
{
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public class InventoryController : Controller
    {
        #region Events

        [HttpGet]
        public IActionResult Index()
        {
            ViewData["Title"] = "Fleet Vehicle Inventory & Specifications";
            return View();
        }

        #endregion
    }
}