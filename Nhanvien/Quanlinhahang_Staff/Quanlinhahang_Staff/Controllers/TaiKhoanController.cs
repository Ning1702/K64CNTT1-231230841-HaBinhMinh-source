using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Quanlinhahang_Staff.Data;
using Quanlinhahang_Staff.Models;
using Quanlinhahang_Staff.Models.ViewModels;
using System.Security.Cryptography;
using System.Text;

namespace Quanlinhahang_Staff.Controllers
{
    public class TaiKhoanController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public TaiKhoanController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // ============================================================
        // 1. HIỂN THỊ THÔNG TIN
        // ============================================================
        public IActionResult Index()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return Redirect("https://localhost:7011/Account/Login");

            var info = (
                from nv in _context.NhanViens
                join tk in _context.TaiKhoans on nv.TaiKhoanID equals tk.TaiKhoanID
                where tk.TaiKhoanID == userId
                select new TaiKhoanStaffVM
                {
                    NhanVienID = nv.NhanVienID,
                    HoTen = nv.HoTen,
                    SoDienThoai = nv.SoDienThoai,
                    ChucVu = nv.ChucVu,
                    NgayVaoLam = nv.NgayVaoLam,
                    TrangThaiNV = nv.TrangThai,

                    TaiKhoanID = tk.TaiKhoanID,
                    TenDangNhap = tk.TenDangNhap,
                    Email = tk.Email,
                    VaiTro = tk.VaiTro,
                    TrangThaiTK = tk.TrangThai,
                    MatKhauHash = tk.MatKhauHash
                }
            ).FirstOrDefault();

            if (info == null)
                return NotFound();

            return View(info);
        }

        // ============================================================
        // 2. CẬP NHẬT THÔNG TIN (GỘP CẢ ĐỔI MẬT KHẨU)
        // ============================================================
        [HttpPost]
        public IActionResult CapNhat(TaiKhoanStaffVM model, string NewPassword)
        {
            // 1. Cập nhật bảng NhanVien
            var nv = _context.NhanViens.FirstOrDefault(x => x.NhanVienID == model.NhanVienID);
            if (nv != null)
            {
                nv.HoTen = model.HoTen;
                nv.SoDienThoai = model.SoDienThoai;
                nv.ChucVu = model.ChucVu;
            }

            // 2. Cập nhật bảng TaiKhoan
            var tk = _context.TaiKhoans.FirstOrDefault(x => x.TaiKhoanID == model.TaiKhoanID);
            if (tk != null)
            {
                tk.Email = model.Email;
                tk.TenDangNhap = model.TenDangNhap;

                // 3. Xử lý Mật khẩu:
                // Chỉ cập nhật nếu người dùng có nhập mật khẩu mới 
                // và mật khẩu đó không phải là chuỗi ký tự ẩn "********"
                if (!string.IsNullOrEmpty(NewPassword) && NewPassword != "********")
                {
                    tk.MatKhauHash = GetSHA256(NewPassword);
                }
            }

            _context.SaveChanges();

            TempData["update"] = true;
            TempData["msg"] = "Cập nhật thông tin thành công!";
            return RedirectToAction("Index");
        }

        // ============================================================
        // 3. HÀM MÃ HÓA SHA256 (Helper)
        // ============================================================
        private string GetSHA256(string str)
        {
            if (string.IsNullOrEmpty(str)) return "";

            using (SHA256 sha256 = SHA256.Create())
            {
                // Chuyển chuỗi input thành mảng byte
                byte[] bytes = Encoding.UTF8.GetBytes(str);

                // Băm (Hash)
                byte[] hash = sha256.ComputeHash(bytes);

                // Chuyển thành chuỗi Base64 (Kết quả dạng: jZae7K08...)
                return Convert.ToBase64String(hash);
            }
        }

        // ======================== LOGOUT ========================
        // Chuyển thành async để dùng await HttpContext.SignOutAsync
        public async Task<IActionResult> Logout()
        {
            // 1. Xóa Cookie xác thực (Để hệ thống quên trạng thái đăng nhập)
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            // 2. Xóa Session lưu trữ dữ liệu tạm
            HttpContext.Session.Clear();

            // 3. Chuyển hướng về trang Login của Project Admin
            // LƯU Ý: Port 7011 là port của Admin (dựa theo ảnh lỗi bạn gửi trước đó)
            return Redirect("https://localhost:7011/Account/Login");
        }
    }
}