using Microsoft.AspNetCore.Mvc;

namespace HotelApp.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (HttpContext.Session.GetInt32("guest_id") != null)
            return View("DashboardGuest");
        if (HttpContext.Session.GetInt32("staff_id") != null)
            return View("DashboardStaff");
        return RedirectToAction("Login", "Auth");
    }
}
