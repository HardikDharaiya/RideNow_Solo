using System;
using Microsoft.AspNetCore.Mvc;

namespace MVC.Controllers
{
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public class ManageBookingController : Controller
    {
        #region Events

        [HttpGet]
        public IActionResult Index()
        {
            ViewData["Title"] = "Fleet Booking & Reservation Management";
            return View();
        }

        #endregion
    }
}