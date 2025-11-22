using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quanlinhahang_Customer.Models; // Thay đổi namespace này nếu cần (ví dụ: Quanlinhahang.Models)
using Quanlinhahang_Customer.Models.ViewModels;
using System.Security.Cryptography;
using System.Text;

namespace Quanlinhahang_Customer.Controllers // Đảm bảo namespace khớp với dự án
{
    [Route("Account")]
    public class AccountController : Controller
    {
        private readonly QuanLyNhaHangContext _context;

        public AccountController(QuanLyNhaHangContext context)
        {
            _context = context;
        }

        // ==========================================================
        // 1. CÁC ACTIONS (GET) ĐỂ MỞ VIEW
        // ==========================================================
        [HttpGet("Dangki")] public IActionResult Dangki() => View();
        [HttpGet("Info")] public IActionResult Info() => View();
        [HttpGet("History")] public IActionResult History() => View();
        [HttpGet("Vouchers")] public IActionResult Vouchers() => View();

        // ==========================================================
        // 2. ĐĂNG KÝ (Register)
        // ==========================================================
        [HttpPost("Register")]
        public async Task<IActionResult> Register([FromBody] RegisterViewModel model)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { success = false, message = "Dữ liệu không hợp lệ." });

            // Kiểm tra trùng SĐT trong bảng TaiKhoan (SĐT là Tên đăng nhập)
            if (await _context.TaiKhoans.AnyAsync(t => t.TenDangNhap == model.Phone))
                return Conflict(new { success = false, message = "Số điện thoại này đã được đăng ký." });

            var hashedPassword = HashPassword(model.Password);

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    // A. Tạo Tài Khoản (Lưu vào bảng TaiKhoan)
                    var taiKhoan = new TaiKhoan
                    {
                        TenDangNhap = model.Phone, // Sử dụng SĐT làm Username
                        MatKhauHash = hashedPassword,
                        Email = model.Email,
                        VaiTro = "Customer", // Mặc định là Khách hàng
                        TrangThai = "Hoạt động"
                    };
                    _context.TaiKhoans.Add(taiKhoan);
                    await _context.SaveChangesAsync();

                    // B. Tạo Khách Hàng (Liên kết với Tài Khoản vừa tạo)
                    var khachHang = new KhachHang
                    {
                        HoTen = model.FullName,
                        Email = model.Email,
                        SoDienThoai = model.Phone,
                        DiaChi = model.Address,
                        DiemTichLuy = 0,
                        HangThanhVienId = 1, // Hạng mặc định
                        TaiKhoanId = taiKhoan.TaiKhoanId, // Khóa ngoại trỏ về TaiKhoan
                        NgayTao = DateTime.Now,
                        TrangThai = "Hoạt động"
                    };
                    _context.KhachHangs.Add(khachHang);
                    await _context.SaveChangesAsync();

                    await transaction.CommitAsync();
                    return Json(new { success = true, message = "Đăng ký thành công! Vui lòng đăng nhập." });
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    return StatusCode(500, new { success = false, message = "Lỗi server: " + ex.Message });
                }
            }
        }

        // ==========================================================
        // 3. ĐĂNG NHẬP (Login)
        // ==========================================================
        [HttpPost("Login")]
        public async Task<IActionResult> Login([FromBody] LoginViewModel model)
        {
            if (!ModelState.IsValid) return BadRequest(new { success = false, message = "Dữ liệu thiếu." });

            // A. Tìm tài khoản bằng TenDangNhap (SĐT) HOẶC Email
            var taiKhoan = await _context.TaiKhoans
                .FirstOrDefaultAsync(t => t.TenDangNhap == model.Username || t.Email == model.Username);

            // B. Nếu không thấy, thử tìm SĐT trong bảng KhachHang (trường hợp dữ liệu cũ chưa đồng bộ)
            if (taiKhoan == null)
            {
                var khachHang = await _context.KhachHangs
                    .Include(k => k.TaiKhoan)
                    .FirstOrDefaultAsync(k => k.SoDienThoai == model.Username);

                if (khachHang != null && khachHang.TaiKhoan != null)
                {
                    taiKhoan = khachHang.TaiKhoan;
                }
            }

            if (taiKhoan == null)
                return Unauthorized(new { success = false, message = "Tài khoản không tồn tại." });

            // C. Kiểm tra mật khẩu
            if (taiKhoan.MatKhauHash != HashPassword(model.Password))
                return Unauthorized(new { success = false, message = "Sai mật khẩu." });

            // D. Lấy tên hiển thị
            string fullName = taiKhoan.TenDangNhap;
            if (taiKhoan.VaiTro == "Customer")
            {
                var kh = await _context.KhachHangs.FirstOrDefaultAsync(k => k.TaiKhoanId == taiKhoan.TaiKhoanId);
                if (kh != null) fullName = kh.HoTen;
            }
            else // Admin hoặc Staff
            {
                var nv = await _context.NhanViens.FirstOrDefaultAsync(n => n.TaiKhoanId == taiKhoan.TaiKhoanId);
                if (nv != null) fullName = nv.HoTen;
            }

            return Json(new
            {
                success = true,
                user = new
                {
                    username = taiKhoan.TenDangNhap,
                    fullName = fullName,
                    role = taiKhoan.VaiTro
                }
            });
        }

        // ==========================================================
        // 4. QUÊN MẬT KHẨU
        // ==========================================================
        [HttpPost("CheckUsername")]
        public async Task<IActionResult> CheckUsername([FromBody] CheckUsernameViewModel model)
        {
            if (string.IsNullOrWhiteSpace(model.Username)) return BadRequest(new { success = false });

            // Tìm trong TaiKhoan
            var exists = await _context.TaiKhoans.AnyAsync(t => t.TenDangNhap == model.Username || t.Email == model.Username);

            if (!exists) // Tìm trong KhachHang
                exists = await _context.KhachHangs.AnyAsync(k => k.SoDienThoai == model.Username);

            if (!exists) return Json(new { success = false, message = "Tài khoản không tồn tại." });

            return Json(new { success = true });
        }

        [HttpPost("ResetPassword")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordModel model)
        {
            if (!ModelState.IsValid) return BadRequest(new { success = false });

            // Tìm tài khoản
            var taiKhoan = await _context.TaiKhoans.FirstOrDefaultAsync(t => t.TenDangNhap == model.Username || t.Email == model.Username);

            if (taiKhoan == null)
            {
                var khachHang = await _context.KhachHangs.Include(k => k.TaiKhoan).FirstOrDefaultAsync(k => k.SoDienThoai == model.Username);
                if (khachHang != null) taiKhoan = khachHang.TaiKhoan;
            }

            if (taiKhoan == null) return NotFound(new { success = false, message = "Không tìm thấy tài khoản." });

            taiKhoan.MatKhauHash = HashPassword(model.NewPassword);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Đổi mật khẩu thành công!" });
        }

        // ==========================================================
        // 5. THÔNG TIN TÀI KHOẢN
        // ==========================================================
        [HttpGet("GetUserInfo")]
        public async Task<IActionResult> GetUserInfo([FromQuery] string username)
        {
            if (string.IsNullOrEmpty(username)) return BadRequest(new { success = false });

            var khachHang = await _context.KhachHangs.Include(k => k.TaiKhoan)
                .FirstOrDefaultAsync(k => k.TaiKhoan.TenDangNhap == username);

            if (khachHang == null)
            {
                // Nếu là nhân viên
                var nhanVien = await _context.NhanViens.Include(n => n.TaiKhoan)
                    .FirstOrDefaultAsync(n => n.TaiKhoan.TenDangNhap == username);

                if (nhanVien != null)
                    return Json(new { fullName = nhanVien.HoTen, email = nhanVien.TaiKhoan.Email, phone = nhanVien.SoDienThoai, address = "N/A" });

                return NotFound(new { success = false, message = "Không tìm thấy thông tin." });
            }

            return Json(new { fullName = khachHang.HoTen, email = khachHang.Email, phone = khachHang.SoDienThoai, address = khachHang.DiaChi });
        }

        [HttpPost("UpdateUserInfo")]
        public async Task<IActionResult> UpdateUserInfo([FromBody] UpdateInfoViewModel model)
        {
            if (!ModelState.IsValid) return BadRequest(new { success = false });

            var khachHang = await _context.KhachHangs.Include(k => k.TaiKhoan)
                .FirstOrDefaultAsync(k => k.TaiKhoan.TenDangNhap == model.Username);

            if (khachHang == null) return NotFound(new { success = false });

            var taiKhoan = khachHang.TaiKhoan;

            // Nếu đổi SĐT (Username) -> Kiểm tra trùng
            if (taiKhoan.TenDangNhap != model.Phone)
            {
                if (await _context.TaiKhoans.AnyAsync(t => t.TenDangNhap == model.Phone))
                    return Conflict(new { success = false, message = "Số điện thoại mới đã tồn tại." });

                taiKhoan.TenDangNhap = model.Phone;
            }

            khachHang.HoTen = model.FullName;
            khachHang.Email = model.Email;
            khachHang.SoDienThoai = model.Phone;
            khachHang.DiaChi = model.Address;
            if (taiKhoan.Email != model.Email) taiKhoan.Email = model.Email;

            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Cập nhật thành công!", newFullName = khachHang.HoTen, newUsername = taiKhoan.TenDangNhap });
        }

        // ==========================================================
        // 6. LỊCH SỬ ĐƠN HÀNG
        // ==========================================================
        [HttpGet("GetHistoryData")]
        public async Task<IActionResult> GetHistoryData([FromQuery] string username, [FromQuery] string status)
        {
            if (string.IsNullOrEmpty(username)) return BadRequest(new { success = false });

            var taiKhoan = await _context.TaiKhoans.FirstOrDefaultAsync(t => t.TenDangNhap == username);
            if (taiKhoan == null) return NotFound(new { success = false });

            IQueryable<DatBan> query = _context.DatBans
                .Include(d => d.BanPhong)
                .Include(d => d.KhachHang)
                .Include(d => d.HoaDons).ThenInclude(h => h.TrangThai);

            if (taiKhoan.VaiTro == "Customer")
            {
                var khachHang = await _context.KhachHangs.FirstOrDefaultAsync(k => k.TaiKhoanId == taiKhoan.TaiKhoanId);
                if (khachHang == null) return NotFound(new { success = false, message = "Lỗi dữ liệu khách hàng." });
                query = query.Where(d => d.KhachHangId == khachHang.KhachHangId);
            }

            // Lọc trạng thái
            int? trangThaiId = null;
            bool filterHuy = false;
            bool filterCho = false;

            switch (status.ToLower())
            {
                case "chưa xác nhận": filterCho = true; break;
                case "đã xác nhận": trangThaiId = 2; break;
                case "đang phục vụ": trangThaiId = 3; break;
                case "đã thanh toán": trangThaiId = 4; break;
                case "đã hủy": filterHuy = true; trangThaiId = 5; break;
            }

            if (filterHuy)
                query = query.Where(d => d.TrangThai == "Đã hủy" || d.HoaDons.Any(h => h.TrangThaiId == trangThaiId.Value));
            else if (trangThaiId.HasValue)
                query = query.Where(d => d.HoaDons.Any(h => h.TrangThaiId == trangThaiId.Value));
            else if (filterCho)
                query = query.Where(d => d.TrangThai == "Chờ xác nhận");

            var list = await query.OrderByDescending(d => d.NgayDen)
                .Select(d => new {
                    datBanId = d.DatBanId,
                    ngayDen = d.NgayDen.ToString("dd/MM/yyyy"),
                    tenKhachHang = d.KhachHang.HoTen,
                    tenBanPhong = d.BanPhong != null ? d.BanPhong.TenBanPhong : "N/A",
                    soNguoi = d.SoNguoi,
                    trangThaiDatBan = d.TrangThai,
                    trangThaiHoaDon = d.HoaDons.OrderByDescending(h => h.NgayLap).Select(h => h.TrangThai.TenTrangThai).FirstOrDefault()
                }).ToListAsync();

            return Json(new { success = true, list });
        }

        // ==========================================================
        // 7. CHI TIẾT, CẬP NHẬT & HỦY ĐƠN, VOUCHER
        // ==========================================================

        [HttpGet("HistoryDetail/{datBanId}")]
        public async Task<IActionResult> HistoryDetail(int datBanId)
        {
            var datBan = await _context.DatBans
                .Include(d => d.KhungGio).Include(d => d.BanPhong).Include(d => d.KhachHang)
                .Include(d => d.HoaDons).ThenInclude(h => h.TrangThai)
                .Include(d => d.HoaDons).ThenInclude(h => h.ChiTietHoaDons).ThenInclude(ct => ct.MonAn)
                .FirstOrDefaultAsync(d => d.DatBanId == datBanId);

            if (datBan == null) return NotFound("Không tìm thấy đơn đặt bàn.");

            ViewBag.DanhSachBan = await _context.BanPhongs
                .Include(b => b.LoaiBanPhong).OrderBy(b => b.BanPhongId).ToListAsync();
            ViewBag.DanhSachMonAn = await _context.MonAns
                .Where(m => m.TrangThai == "Còn bán")
                .Include(m => m.DanhMuc).OrderBy(m => m.DanhMucId).ToListAsync();

            return View(datBan);
        }

        [HttpPost("UpdateBooking")]
        public async Task<IActionResult> UpdateBooking([FromBody] UpdateBookingViewModel model)
        {
            var datBan = await _context.DatBans
                .Include(d => d.HoaDons).ThenInclude(h => h.ChiTietHoaDons)
                .FirstOrDefaultAsync(d => d.DatBanId == model.DatBanId);

            if (datBan == null) return NotFound(new { success = false });

            var hoaDon = datBan.HoaDons.FirstOrDefault();
            if (datBan.TrangThai != "Chờ xác nhận" && (hoaDon != null && hoaDon.TrangThaiId != 1))
                return BadRequest(new { success = false, message = "Không thể sửa đơn này." });

            if (!DateOnly.TryParse(model.BookingDate, out DateOnly bookingDateOnly))
                return Json(new { success = false, message = "Ngày đặt không hợp lệ." });

            int khungGioId = await ResolveKhungGioId(model.TimeSlot);
            if (khungGioId == 0) return Json(new { success = false, message = "Khung giờ lỗi." });

            if (model.BanPhongId.HasValue && model.BanPhongId != datBan.BanPhongId)
            {
                var banMoi = await _context.BanPhongs.FindAsync(model.BanPhongId.Value);
                if (banMoi == null || banMoi.TrangThai != 0)
                    return Json(new { success = false, message = "Bàn đã chọn không trống." });
            }

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    datBan.NgayDen = bookingDateOnly;
                    datBan.KhungGioId = khungGioId;
                    datBan.SoNguoi = model.GuestCount;
                    datBan.BanPhongId = model.BanPhongId;

                    if (hoaDon != null)
                    {
                        _context.ChiTietHoaDons.RemoveRange(hoaDon.ChiTietHoaDons);
                        await _context.SaveChangesAsync();

                        decimal newTotal = 0;
                        var newItems = new List<ChiTietHoaDon>();
                        foreach (var item in model.Items)
                        {
                            var thanhTien = item.DonGia * item.SoLuong;
                            newItems.Add(new ChiTietHoaDon
                            {
                                HoaDonId = hoaDon.HoaDonId,
                                MonAnId = item.MonAnId,
                                SoLuong = item.SoLuong,
                                DonGia = item.DonGia,
                                ThanhTien = thanhTien
                            });
                            newTotal += thanhTien;
                        }
                        _context.ChiTietHoaDons.AddRange(newItems);

                        hoaDon.TongTien = newTotal;
                        hoaDon.BanPhongId = model.BanPhongId;
                        datBan.TongTienDuKien = newTotal;
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    return Json(new { success = true, message = "Cập nhật thành công!" });
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    return StatusCode(500, new { success = false, message = ex.Message });
                }
            }
        }

        [HttpPost("CancelBooking")]
        public async Task<IActionResult> CancelBooking([FromBody] CancelBookingRequest req)
        {
            var taiKhoan = await _context.TaiKhoans.FirstOrDefaultAsync(t => t.TenDangNhap == req.Username);
            if (taiKhoan == null) return Unauthorized(new { success = false });

            var khachHang = await _context.KhachHangs.FirstOrDefaultAsync(k => k.TaiKhoanId == taiKhoan.TaiKhoanId);
            if (khachHang == null) return Unauthorized(new { success = false });

            var datBan = await _context.DatBans.Include(d => d.HoaDons)
                .FirstOrDefaultAsync(d => d.DatBanId == req.DatBanId && d.KhachHangId == khachHang.KhachHangId);

            if (datBan == null) return NotFound(new { success = false });
            if (datBan.TrangThai != "Chờ xác nhận") return BadRequest(new { success = false, message = "Không thể hủy." });

            datBan.TrangThai = "Đã hủy";
            var hoaDon = datBan.HoaDons.FirstOrDefault();
            if (hoaDon != null)
            {
                hoaDon.TrangThaiId = 5;
                _context.HoaDons.Update(hoaDon);
            }
            _context.DatBans.Update(datBan);
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Đã hủy đơn." });
        }

        [HttpGet("GetUserVouchers")]
        public async Task<IActionResult> GetUserVouchers([FromQuery] string username)
        {
            if (string.IsNullOrEmpty(username)) return BadRequest(new { success = false });

            var taiKhoan = await _context.TaiKhoans.FirstOrDefaultAsync(t => t.TenDangNhap == username);
            if (taiKhoan == null) return NotFound(new { success = false });

            var khachHang = await _context.KhachHangs
                .Include(k => k.HangThanhVien)
                .FirstOrDefaultAsync(k => k.TaiKhoanId == taiKhoan.TaiKhoanId);

            if (khachHang == null) return NotFound(new { success = false });

            string hangThanhVien = khachHang.HangThanhVien?.TenHang ?? "Thường";
            int diem = khachHang.DiemTichLuy;
            var vouchers = new List<object>();
            vouchers.Add(new { code = "WELCOME10", value = 10, type = "Phần trăm", minOrder = 200000, expiry = DateTime.Today.AddDays(30).ToString("dd/MM/yyyy"), description = "Giảm 10% cho đơn hàng đầu tiên." });
            if (diem >= 1000) vouchers.Add(new { code = "FREE_DRINK", value = 1, type = "Món ăn", minOrder = 0, expiry = DateTime.Today.AddMonths(3).ToString("dd/MM/yyyy"), description = $"Tặng 1 đồ uống miễn phí (Hạng {hangThanhVien})." });
            if (hangThanhVien == "Kim cương") vouchers.Add(new { code = "KIMCUONG20", value = 20, type = "Phần trăm", minOrder = 500000, expiry = DateTime.Today.AddYears(1).ToString("dd/MM/yyyy"), description = "Giảm 20% đặc biệt cho khách hạng Kim cương." });

            return Json(new { success = true, diemTichLuy = diem, hangThanhVien = hangThanhVien, list = vouchers });
        }


        // HÀM PHỤ
        private async Task<int> ResolveKhungGioId(string? timeSlot)
        {
            if (string.IsNullOrWhiteSpace(timeSlot)) return 0;
            string key = timeSlot.Trim().ToLower();
            if (key.Contains("trua") || key.Contains("trưa")) key = "Trưa";
            else if (key.Contains("toi") || key.Contains("tối")) key = "Tối";
            else return 0;
            var khungGio = await _context.KhungGios.FirstOrDefaultAsync(k => k.TenKhungGio.ToLower() == key.ToLower());
            return khungGio?.KhungGioId ?? 0;
        }

        private string HashPassword(string password)
        {
            using (var sha256 = SHA256.Create())
            {
                return Convert.ToBase64String(sha256.ComputeHash(Encoding.UTF8.GetBytes(password)));
            }
        }
    }
}