using System;
using Microsoft.AspNetCore.Mvc;

namespace MVC.Controllers
{
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public class BookingController : Controller
    {
        #region Events

        [HttpGet]
        public IActionResult Wizard()
        {
            ViewData["Title"] = "4-Step Vehicle Reservation Wizard";
            return View();
        }

        [HttpGet]
        public IActionResult MyBookings()
        {
            ViewData["Title"] = "My Reservations, Extensions & Cancellations";
            return View();
        }

        [HttpGet]
        public IActionResult Receipt(int id)
        {
            ViewData["Title"] = "GST Tax Invoice & Payment Receipt";
            ViewData["BookingId"] = id;
            return View();
        }

        #endregion
    }
}