using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quanlinhahang_Customer.Models; // Namespace Model
using System.Security.Cryptography;
using System.Text;

namespace Quanlinhahang_Customer.Controllers
{
    [Route("[controller]")]
    public class DatBanController : Controller
    {
        private readonly QuanLyNhaHangContext _context;

        public DatBanController(QuanLyNhaHangContext context)
        {
            _context = context;
        }

        // DTOs
        public class BookingItem
        {
            public int? id { get; set; }
            public string? name { get; set; }
            public decimal? price { get; set; }
            public int? qty { get; set; }
        }

        public class BookingRequest
        {
            public string? username { get; set; }
            public string? bookingDate { get; set; }
            public string? timeSlot { get; set; }
            public int? guestCount { get; set; }
            public int? BanPhongId { get; set; }
            public string? note { get; set; }
            public List<BookingItem>? items { get; set; }
        }

        // API: LẤY TRẠNG THÁI BÀN THEO NGÀY GIỜ
        [HttpGet("GetTableStatus")]
        public async Task<IActionResult> GetTableStatus(string date, string timeSlot)
        {
            if (!DateOnly.TryParse(date, out DateOnly bookingDate))
                return BadRequest(new { message = "Ngày không hợp lệ." });

            int khungGioId = await ResolveKhungGioId(timeSlot);
            if (khungGioId == 0)
                return BadRequest(new { message = "Vui lòng chọn khung giờ." });

            // Lấy tất cả bàn
            var allTables = await _context.BanPhongs
                                    .Include(b => b.LoaiBanPhong)
                                    .OrderBy(b => b.BanPhongId)
                                    .ToListAsync();

            // Lấy các bàn ĐÃ ĐẶT trong khung giờ đó (trừ đơn hủy)
            var bookedTableIds = await _context.DatBans
                                    .Where(d => d.NgayDen == bookingDate
                                             && d.KhungGioId == khungGioId
                                             && d.TrangThai != "Đã hủy"
                                             && d.BanPhongId != null)
                                    .Select(d => d.BanPhongId.Value)
                                    .ToListAsync();

            var result = allTables.Select(b => new
            {
                id = b.BanPhongId,
                name = b.TenBanPhong,
                capacity = b.SucChua,
                // 1 = Bận, 0 = Trống
                status = (bookedTableIds.Contains(b.BanPhongId) || b.TrangThai == 1) ? 1 : 0,
                typeName = b.LoaiBanPhong.TenLoai
            });

            return Json(new { success = true, data = result });
        }

        // POST: /DatBan/Submit
        [HttpPost("Submit")]
        public async Task<IActionResult> Submit([FromBody] BookingRequest req)
        {
            // 1. Validation
            if (string.IsNullOrWhiteSpace(req.username))
                return Unauthorized(new { success = false, message = "Bạn cần đăng nhập để đặt bàn." });

            var khachHang = await _context.KhachHangs
                                    .Include(k => k.TaiKhoan)
                                    .FirstOrDefaultAsync(k => k.TaiKhoan != null && k.TaiKhoan.TenDangNhap == req.username);

            if (khachHang == null)
                return NotFound(new { success = false, message = "Không tìm thấy thông tin khách hàng." });

            var items = req.items ?? new List<BookingItem>();
            if (items.Count == 0)
                return Json(new { success = false, message = "Giỏ hàng rỗng, không thể đặt bàn." });

            if (!DateOnly.TryParse(req.bookingDate, out DateOnly bookingDateOnly))
                return Json(new { success = false, message = "Ngày đặt không hợp lệ" });

            int khungGioId = await ResolveKhungGioId(req.timeSlot);
            if (khungGioId == 0)
                return Json(new { success = false, message = "Khung giờ không hợp lệ" });

            int? banPhongId = req.BanPhongId;

            // Kiểm tra lại bàn trống lần cuối (tránh race condition)
            if (banPhongId.HasValue && banPhongId > 0)
            {
                var banDaChon = await _context.BanPhongs.FindAsync(banPhongId.Value);

                // Check 1: Bàn có tồn tại hoặc đang bảo trì không
                if (banDaChon == null || banDaChon.TrangThai != 0)
                    return Json(new { success = false, message = "Bàn này hiện không khả dụng." });

                // Check 2: Bàn đã bị người khác đặt chưa
                bool isBooked = await _context.DatBans.AnyAsync(d =>
                    d.NgayDen == bookingDateOnly &&
                    d.KhungGioId == khungGioId &&
                    d.BanPhongId == banPhongId.Value &&
                    d.TrangThai != "Đã hủy");

                if (isBooked)
                    return Json(new { success = false, message = "Rất tiếc, bàn này vừa có người đặt. Vui lòng chọn bàn khác." });
            }

            decimal tongTienDuKien = items.Sum(i => (i.price ?? 0) * (i.qty ?? 1));

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    var datBan = new DatBan
                    {
                        KhachHangId = khachHang.KhachHangId,
                        BanPhongId = banPhongId,
                        KhungGioId = khungGioId,
                        NgayDen = bookingDateOnly,
                        SoNguoi = req.guestCount ?? 1,
                        TongTienDuKien = tongTienDuKien,
                        YeuCauDacBiet = req.note,
                        TrangThai = "Chờ xác nhận",
                        NgayTao = DateTime.Now
                    };
                    _context.DatBans.Add(datBan);
                    await _context.SaveChangesAsync();

                    var hoaDon = new HoaDon
                    {
                        DatBanId = datBan.DatBanId,
                        BanPhongId = banPhongId,
                        TaiKhoanId = null,
                        NgayLap = DateTime.Now,
                        TongTien = tongTienDuKien,
                        HinhThucThanhToan = null,
                        TrangThaiId = 1,
                        Vat = 0.10m
                 
                    };
                    _context.HoaDons.Add(hoaDon);
                    await _context.SaveChangesAsync();

                    foreach (var item in items)
                    {
                        if (item.id.HasValue && item.id.Value > 0)
                        {
                            var chiTiet = new ChiTietHoaDon
                            {
                                HoaDonId = hoaDon.HoaDonId,
                                MonAnId = item.id.Value,
                                SoLuong = item.qty ?? 1,
                                DonGia = item.price ?? 0,
                                ThanhTien = (item.price ?? 0) * (item.qty ?? 1)
                            };
                            _context.ChiTietHoaDons.Add(chiTiet);
                        }
                    }
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return Json(new { success = true, message = "Đặt bàn thành công!", datBanId = datBan.DatBanId });
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    return StatusCode(500, new { success = false, message = "Lỗi: " + ex.Message });
                }
            }
        }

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
    }
}