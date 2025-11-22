using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Quanlinhahang_Admin.Models;

namespace Quanlinhahang_Admin.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;

        public HomeController(ILogger<HomeController> logger)
        {
            _logger = logger;
        }

        public IActionResult Index()
        {
            // Nếu là Staff lỡ truy cập vào trang chủ Admin -> Đẩy về Staff
            if (User.Identity.IsAuthenticated && User.IsInRole("Staff"))
            {
                var userId = User.FindFirst("UserId")?.Value;
                return Redirect($"https://localhost:7163/Auth/FromAdmin?userId={userId}");
            }

            // Nếu là Admin hoặc chưa đăng nhập -> Vào khu vực Admin
            return RedirectToAction("Index", "Home", new { area = "Admin" });
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }
    }
}