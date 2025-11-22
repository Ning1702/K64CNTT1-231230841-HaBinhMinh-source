using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quanlinhahang_Admin.Data;
using Quanlinhahang_Admin.Models;
using System.Linq;

namespace Quanlinhahang_Admin.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class KhachHangsController : Controller
    {
        private readonly QlnhContext _context;

        public KhachHangsController(QlnhContext context)
        {
            _context = context;
        }

        // ===============================
        // INDEX + FILTER
        // ===============================
        public IActionResult Index(string? searchType, string? searchPhone, string? searchRank)
        {
            searchType = searchType ?? "all";

            var query = _context.KhachHangs
                .Include(k => k.HangThanhVien)
                .AsQueryable();

            ViewBag.SearchType = searchType;
            ViewBag.SearchPhone = searchPhone ?? "";
            ViewBag.SearchRank = searchRank ?? "";

            // TẤT CẢ KHÁCH HÀNG
            if (searchType == "all")
                return View(query.ToList());

            // TÌM THEO SĐT
            if (searchType == "phone")
            {
                if (!string.IsNullOrWhiteSpace(searchPhone))
                    query = query.Where(k => k.SoDienThoai.Contains(searchPhone));
                else
                    TempData["msg"] = "Vui lòng nhập số điện thoại!";
            }

            // TÌM THEO HẠNG
            if (searchType == "rank")
            {
                if (!string.IsNullOrWhiteSpace(searchRank))
                    query = query.Where(k => k.HangThanhVien.TenHang == searchRank);
                else
                    TempData["msg"] = "Vui lòng chọn hạng thành viên!";
            }

            var list = query.ToList();

            if (!list.Any())
                TempData["msg"] = "Không tìm thấy khách hàng phù hợp!";

            return View(list);
        }

        // ===============================
        // XÓA KHÁCH HÀNG (AJAX)
        // ===============================
        [HttpPost]
        public IActionResult DeleteConfirmed(int id)
        {
            var kh = _context.KhachHangs.Find(id);
            if (kh == null)
                return NotFound();

            try
            {
                _context.KhachHangs.Remove(kh);
                _context.SaveChanges();
                return Ok();
            }
            catch (Exception ex)
            {
                return BadRequest("Không thể xóa khách hàng: " + ex.Message);
            }
        }
    }
}
