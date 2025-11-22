using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quanlinhahang_Admin.Data;
using Quanlinhahang_Admin.Models;

namespace Quanlinhahang_Admin.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class NhanViensController : Controller
    {
        private readonly QlnhContext _context;

        public NhanViensController(QlnhContext context)
        {
            _context = context;
        }

        // ================== INDEX ==================
        public IActionResult Index(string? searchType, string? keyword)
        {
            var list = _context.NhanViens
                .Include(n => n.TaiKhoan)
                .ToList();

            ViewBag.SearchType = searchType ?? "";
            ViewBag.Keyword = keyword ?? "";
            ViewBag.EmptyError = "";
            ViewBag.NotFound = "";

            if (!string.IsNullOrEmpty(searchType))
            {
                if (string.IsNullOrWhiteSpace(keyword))
                {
                    ViewBag.EmptyError = "Vui lòng nhập dữ liệu tìm kiếm!";
                    return View(list);
                }

                switch (searchType)
                {
                    case "id":
                        if (int.TryParse(keyword, out int idValue))
                        {
                            list = list.Where(x => x.NhanVienID == idValue).ToList();
                            if (!list.Any()) ViewBag.NotFound = "Không tìm thấy nhân viên!";
                        }
                        else ViewBag.EmptyError = "ID phải là số!";
                        break;

                    case "phone":
                        list = list.Where(x => x.SoDienThoai != null &&
                            x.SoDienThoai.Contains(keyword)).ToList();
                        if (!list.Any()) ViewBag.NotFound = "Không tìm thấy nhân viên!";
                        break;
                }
            }

            return View(list);
        }

        // ================== CREATE (GET) ==================
        // ================== CREATE (GET) ==================
        public IActionResult Create()
        {
            // Lấy ID tiếp theo
            int nextId = 1;
            if (_context.NhanViens.Any())
                nextId = _context.NhanViens.Max(n => n.NhanVienID) + 1;

            ViewBag.NextID = nextId;

            ViewBag.TenDangNhap = "";
            ViewBag.MatKhau = "";
            ViewBag.VaiTro = "Nhân viên";

            return View();
        }

        // ================== CREATE (POST) ==================
        [HttpPost]
        public IActionResult Create(NhanVien nv, string TenDangNhap, string MatKhau, string VaiTro)
        {
            bool hasError = false;

            // CHECK TRÙNG SĐT
            if (_context.NhanViens.Any(x => x.SoDienThoai == nv.SoDienThoai))
            {
                ViewBag.PhoneError = "Số điện thoại đã tồn tại!";
                hasError = true;
            }

            // CHECK TRÙNG USERNAME
            if (_context.TaiKhoans.Any(t => t.TenDangNhap == TenDangNhap))
            {
                ViewBag.UsernameError = "Tên đăng nhập đã tồn tại!";
                hasError = true;
            }

            // GIỮ LẠI DỮ LIỆU
            if (_context.NhanViens.Any())
                ViewBag.NextID = _context.NhanViens.Max(n => n.NhanVienID) + 1;
            else
                ViewBag.NextID = 1;

            ViewBag.TenDangNhap = TenDangNhap;
            ViewBag.MatKhau = MatKhau;
            ViewBag.VaiTro = VaiTro;

            if (hasError)
                return View(nv);

            // Thêm nhân viên
            _context.NhanViens.Add(nv);
            _context.SaveChanges();

            // Tạo tài khoản
            var acc = new TaiKhoan
            {
                TenDangNhap = TenDangNhap,
                MatKhauHash = MatKhau,
                Email = $"{TenDangNhap}@quanlynhahang.vn",
                VaiTro = VaiTro
            };

            _context.TaiKhoans.Add(acc);
            _context.SaveChanges();

            nv.TaiKhoanID = acc.TaiKhoanID;
            _context.SaveChanges();

            TempData["msg"] = "Thêm nhân viên thành công!";
            return RedirectToAction(nameof(Index));
        }


        // ================== EDIT (GET) ==================
        public IActionResult Edit(int id, string? returnUrl)
        {
            var nv = _context.NhanViens
                .Include(x => x.TaiKhoan)
                .FirstOrDefault(x => x.NhanVienID == id);

            if (nv == null)
            {
                TempData["msg"] = "Không tìm thấy nhân viên!";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.ReturnUrl = returnUrl;

            return View(nv);
        }

        // ================== EDIT (POST) ==================
        [HttpPost]
        public IActionResult Edit(int id, NhanVien nv, string TenDangNhap, string MatKhau, string VaiTro, string? returnUrl)
        {
            if (id != nv.NhanVienID)
            {
                TempData["msg"] = "Dữ liệu không hợp lệ!";
                return RedirectToAction(nameof(Index));
            }

            var tk = _context.TaiKhoans.FirstOrDefault(t => t.TaiKhoanID == nv.TaiKhoanID);
            if (tk == null)
            {
                TempData["msg"] = "Không tìm thấy tài khoản!";
                return RedirectToAction(nameof(Index));
            }

            // ⭐ KIỂM TRA SỐ ĐIỆN THOẠI HỢP LỆ
            if (string.IsNullOrWhiteSpace(nv.SoDienThoai) ||
                nv.SoDienThoai.Length != 10 ||
                !nv.SoDienThoai.All(char.IsDigit) ||
                !nv.SoDienThoai.StartsWith("0"))
            {
                ViewBag.PhoneError = "Số điện thoại phải gồm 10 số và bắt đầu bằng số 0!";
                nv.TaiKhoan = tk;
                ViewBag.ReturnUrl = returnUrl;
                return View(nv);
            }

            // ⭐ CHECK TRÙNG SĐT
            if (_context.NhanViens.Any(x => x.SoDienThoai == nv.SoDienThoai && x.NhanVienID != id))
            {
                ViewBag.PhoneError = "Số điện thoại đã tồn tại!";
                nv.TaiKhoan = tk;
                ViewBag.ReturnUrl = returnUrl;
                return View(nv);
            }

            // CHECK TRÙNG USERNAME với người khác
            if (_context.TaiKhoans.Any(t => t.TenDangNhap == TenDangNhap && t.TaiKhoanID != tk.TaiKhoanID))
            {
                ViewBag.UsernameError = "Tên đăng nhập đã tồn tại!";
                nv.TaiKhoan = tk;
                ViewBag.ReturnUrl = returnUrl;
                return View(nv);
            }

            // Cập nhật TK
            tk.TenDangNhap = TenDangNhap;
            tk.MatKhauHash = MatKhau;
            tk.VaiTro = VaiTro;

            // Cập nhật NV
            _context.NhanViens.Update(nv);
            _context.SaveChanges();

            TempData["msg"] = "Cập nhật thành công!";

            // TRẢ VỀ ĐÚNG TRANG GỐC
            if (!string.IsNullOrEmpty(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction(nameof(Index));
        }

        // ================== DELETE ==================
        [HttpPost]
        public IActionResult DeleteConfirmed(int id)
        {
            var nv = _context.NhanViens.FirstOrDefault(x => x.NhanVienID == id);

            if (nv == null)
                return NotFound(new { message = "Không tìm thấy nhân viên!" });

            _context.NhanViens.Remove(nv);
            _context.SaveChanges();

            return Ok(new { message = "Đã xóa nhân viên!" });
        }
    }
}
