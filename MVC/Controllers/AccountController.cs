using System;
using Microsoft.AspNetCore.Mvc;

namespace MVC.Controllers
{
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public class AccountController : Controller
    {
        #region Events

        [HttpGet]
        public IActionResult Login()
        {
            ViewData["Title"] = "Sign In to RideNow";
            return View();
        }

        [HttpGet]
        public IActionResult Register()
        {
            ViewData["Title"] = "Create Your Driver Account";
            return View();
        }

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            ViewData["Title"] = "Reset Your Account Password";
            return View();
        }

        #endregion
    }
}