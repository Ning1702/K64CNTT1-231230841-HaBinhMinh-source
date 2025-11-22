using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quanlinhahang_Staff.Data;
using Quanlinhahang_Staff.Models;
using Quanlinhahang_Staff.Models.ViewModels;
using System.Text.Json;

namespace Quanlinhahang_Staff.Controllers
{
    public class InvoicesController : BaseController
    {
        private readonly AppDbContext _db;

        public InvoicesController(AppDbContext db)
        {
            _db = db;
        }

        // ==============================
        // LIST HÓA ĐƠN
        // ==============================
        public async Task<IActionResult> Index([FromQuery] InvoiceFilterVM f, [FromQuery] int status = 0)
        {
            ViewBag.Status = status;
            ViewBag.Filter = f;

            var query = _db.HoaDons
                .Include(h => h.TrangThai)
                .Include(h => h.DatBan).ThenInclude(db => db.KhachHang)
                .Include(h => h.BanPhong).ThenInclude(bp => bp.LoaiBanPhong)
                .Include(h => h.ChiTietHoaDons)
                .AsQueryable();

            // Filter
            if (status > 0)
                query = query.Where(h => h.TrangThaiID == status);

            if (!string.IsNullOrWhiteSpace(f.Search))
            {
                string s = f.Search.Trim().ToLower();
                query = query.Where(h =>
                    (h.DatBan.KhachHang.HoTen.ToLower().Contains(s)) ||
                    (h.DatBan.KhachHang.SoDienThoai ?? "").Contains(s));
            }

            if (f.From.HasValue)
                query = query.Where(h => h.NgayLap.Date >= f.From.Value.Date);

            if (f.To.HasValue)
                query = query.Where(h => h.NgayLap.Date <= f.To.Value.Date);

            // SELECT → ViewModel
            var projectedData = query.Select(h => new
            {
                HoaDon = h,
                SubTotal = h.ChiTietHoaDons.Sum(ct => ct.ThanhTien)
            })
            .Select(x => new InvoiceRowVM
            {
                HoaDonID = x.HoaDon.HoaDonID,
                NgayLap = x.HoaDon.NgayLap,
                NgayDen = x.HoaDon.DatBan != null ? x.HoaDon.DatBan.NgayDen : DateTime.MinValue,

                KhungGio = (x.HoaDon.DatBan != null && x.HoaDon.DatBan.KhungGio != null)
               ? x.HoaDon.DatBan.KhungGio.TenKhungGio
               : "---",
                KhachHang = x.HoaDon.DatBan.KhachHang.HoTen,
                SoDienThoai = x.HoaDon.DatBan.KhachHang.SoDienThoai,

                BanPhong = x.HoaDon.BanPhong != null
                    ? x.HoaDon.BanPhong.TenBanPhong
                    : "",

                LoaiBanPhong = (x.HoaDon.BanPhong != null && x.HoaDon.BanPhong.LoaiBanPhong != null)
                    ? x.HoaDon.BanPhong.LoaiBanPhong.TenLoai
                    : "",

                ThanhTien =
                    (x.SubTotal * (1 + (x.HoaDon.VAT.HasValue ? x.HoaDon.VAT.Value : 0.10m))),

                TrangThaiID = x.HoaDon.TrangThaiID,
                TrangThaiTen = x.HoaDon.TrangThai.TenTrangThai
            });


            var list = await projectedData
                .OrderBy(x => x.HoaDonID)   // Sắp xếp theo ID tăng dần
                .ToListAsync();


            return View(list);
        }

        // ==============================
        // CHUYỂN SANG ĐANG PHỤC VỤ
        // ==============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartServing(int id, int status)
        {
            var hd = await _db.HoaDons
                .Include(h => h.TrangThai)
                .FirstOrDefaultAsync(h => h.HoaDonID == id);

            if (hd == null) return NotFound();

            if (hd.TrangThaiID == 2)
            {
                hd.TrangThaiID = 3;
                await _db.SaveChangesAsync();
                TempData["msg"] = "✅ Đã chuyển sang trạng thái phục vụ.";
            }
            else TempData["msg"] = "⚠️ Không thể phục vụ hóa đơn này.";

            return RedirectToAction(nameof(Index), new { status });
        }

        // ==============================
        // XÁC NHẬN HÓA ĐƠN
        // ==============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmInvoice(int id, int status)
        {
            var hd = await _db.HoaDons
                .Include(h => h.TrangThai)
                .FirstOrDefaultAsync(h => h.HoaDonID == id);

            if (hd == null) return NotFound();

            if (hd.TrangThaiID == 1)
            {
                hd.TrangThaiID = 2;
                await _db.SaveChangesAsync();
                TempData["msg"] = "✅ Hóa đơn đã được xác nhận.";
            }
            else TempData["msg"] = "⚠️ Không thể xác nhận hóa đơn này.";

            return RedirectToAction(nameof(Index), new { status });
        }

        // ==============================
        // HỦY HÓA ĐƠN
        // ==============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> HuyHoaDon(int id, int status)
        {
            var hd = await _db.HoaDons
                .Include(h => h.TrangThai)
                .FirstOrDefaultAsync(h => h.HoaDonID == id);

            if (hd == null) return NotFound();

            if (hd.TrangThaiID != 4)
            {
                hd.TrangThaiID = 5;
                await _db.SaveChangesAsync();
                TempData["msg"] = "🗑 Hóa đơn đã bị hủy.";
            }
            else TempData["msg"] = "⚠️ Không thể hủy hóa đơn đã thanh toán.";

            return RedirectToAction(nameof(Index), new { status });
        }

        // ==============================
        // THANH TOÁN HÓA ĐƠN
        // ==============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ThanhToan(int id, int status)
        {
            var hd = await _db.HoaDons
                .Include(h => h.ChiTietHoaDons)
                .Include(h => h.TrangThai)
                .FirstOrDefaultAsync(h => h.HoaDonID == id);

            if (hd == null) return NotFound();

            if (hd.TrangThaiID == 3)
            {
                await UpdateTongTienAsync(hd);
                hd.TrangThaiID = 4;
                await _db.SaveChangesAsync();
                TempData["msg"] = "💰 Đã thanh toán.";
            }
            else TempData["msg"] = "⚠️ Chỉ thanh toán hóa đơn đang phục vụ.";

            return RedirectToAction(nameof(Index), new { status });
        }

        // ==============================
        // TẠO HÓA ĐƠN
        // ==============================
        public async Task<IActionResult> Create(int? datBanId)
        {
            if (datBanId == null) return BadRequest("Thiếu DatBanID");

            var datBan = await _db.DatBans.FindAsync(datBanId);
            if (datBan == null) return NotFound();

            var hd = new HoaDon
            {
                DatBanID = datBan.DatBanID,
                NgayLap = DateTime.Now,
                TongTien = 0,
                TrangThaiID = 1
            };

            _db.HoaDons.Add(hd);
            await _db.SaveChangesAsync();

            return RedirectToAction(nameof(Edit), new { id = hd.HoaDonID });
        }

        // ==============================
        // EDIT (KHÔNG LƯU DB MÓN ĂN)
        // ==============================
        public async Task<IActionResult> Edit(int id, int status = 0)
        {
            ViewBag.Status = status;

            var hd = await _db.HoaDons
                .Include(h => h.ChiTietHoaDons).ThenInclude(ct => ct.MonAn)
                .Include(h => h.DatBan).ThenInclude(db => db.KhungGio)
                .Include(h => h.DatBan)
                .Include(h => h.TrangThai)
                .FirstOrDefaultAsync(h => h.HoaDonID == id);

            if (hd == null) return NotFound();

            var vm = new InvoiceEditVM
            {
                HoaDonID = hd.HoaDonID,
                DatBanID = hd.DatBanID,
                BanPhongID = hd.BanPhongID,
                HinhThucThanhToan = hd.HinhThucThanhToan,
                TrangThai = hd.TrangThai.TenTrangThai,

                Items = hd.ChiTietHoaDons.Select(ct => new InvoiceEditVM.ItemLine
                {
                    MonAnID = ct.MonAnID,
                    TenMon = ct.MonAn.TenMon,
                    SoLuong = ct.SoLuong,
                    DonGia = ct.DonGia
                }).ToList()
            };

            ViewBag.MonAn = await _db.MonAns.Where(m => m.TrangThai == "Còn bán").ToListAsync();
            ViewBag.BanPhongs = await _db.BanPhongs.ToListAsync();
            ViewBag.TrangThai = hd.TrangThai.TenTrangThai;
            ViewBag.DaThanhToan = (hd.TrangThaiID == 4);
            if (hd.DatBan != null)
            {
                // Format yyyy-MM-dd để hiển thị đúng trong input type="date"
                ViewBag.NgayDenVal = hd.DatBan.NgayDen.ToString("yyyy-MM-dd");
                ViewBag.KhungGioIdVal = hd.DatBan.KhungGioID;
            }

            // Lấy danh sách tất cả khung giờ để đổ vào dropdown
            ViewBag.ListKhungGio = await _db.KhungGios.ToListAsync();
            return View(vm);
        }

        // =======================================
        // LẤY DANH SÁCH BÀN PHÒNG (Đã sửa logic trùng giờ/ngày)
        // =======================================
        [HttpGet]
        public IActionResult GetBanPhong(int hoaDonId)
        {
            // BƯỚC 1: Lấy thông tin của Hóa đơn hiện tại để biết Ngày và Khung Giờ
            var currentHD = _db.HoaDons
                .Include(h => h.DatBan) // Include DatBan để lấy thông tin ngày giờ
                .FirstOrDefault(h => h.HoaDonID == hoaDonId);

            if (currentHD == null || currentHD.DatBan == null)
            {
                return BadRequest("Không tìm thấy thông tin đặt bàn của hóa đơn này.");
            }

            // Lưu ý: Hãy đảm bảo tên thuộc tính NgayDat và KhungGioID đúng với Model DatBan của bạn
            var checkDate = currentHD.DatBan.NgayDen.Date;
            var checkSlot = currentHD.DatBan.KhungGioID;

            // BƯỚC 2: Tìm các bàn đang bận thõa mãn 3 điều kiện:
            // 1. Trạng thái chưa xong (chưa thanh toán, chưa hủy)
            // 2. TRÙNG NGÀY với hóa đơn hiện tại
            // 3. TRÙNG KHUNG GIỜ với hóa đơn hiện tại
            var banDangDuocSuDung = _db.HoaDons
                .Include(h => h.DatBan)
                .Where(h => h.TrangThaiID != 4 && h.TrangThaiID != 5)   // != Đã Thanh Toán & != Đã Huỷ
                .Where(h => h.HoaDonID != hoaDonId)                     // Loại trừ chính hóa đơn này ra

                // --- THÊM ĐIỀU KIỆN LỌC TRÙNG ---
                .Where(h => h.DatBan.NgayDen.Date == checkDate)         // Phải trùng ngày
                .Where(h => h.DatBan.KhungGioID == checkSlot)           // Phải trùng khung giờ
                                                                        // --------------------------------

                .Select(h => h.BanPhongID)
                .Where(id => id != null)
                .Distinct()
                .ToList();

            // BƯỚC 3: Trả về danh sách bàn
            var list = _db.BanPhongs
                .Include(b => b.LoaiBanPhong)
                .Select(b => new
                {
                    banPhongID = b.BanPhongID,
                    tenBanPhong = b.TenBanPhong,
                    soChoNgoi = b.SucChua,
                    loai = b.LoaiBanPhong.TenLoai,

                    // Logic kiểm tra: Nếu ID bàn nằm trong danh sách trùng giờ ở trên thì là "Bận"
                    trangThai = banDangDuocSuDung.Contains(b.BanPhongID)
                                    ? "Bận"
                                    : "Trống"
                })
                .ToList();

            return Json(list);
        }


        // ==============================
        // SAVE (NHẬN MÓN TỪ CLIENT — ItemsJson)
        // ==============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        // 1. THÊM THAM SỐ NewNgayDen VÀ NewKhungGioID ĐỂ HỨNG DỮ LIỆU TỪ FORM
        public async Task<IActionResult> Save(InvoiceEditVM vm, int status, string ItemsJson, DateTime? NewNgayDen, int? NewKhungGioID)
        {
            var hd = await _db.HoaDons
                .Include(h => h.ChiTietHoaDons)
                .Include(h => h.DatBan) // 2. QUAN TRỌNG: INCLUDE DATBAN ĐỂ UPDATE ĐƯỢC
                .FirstOrDefaultAsync(h => h.HoaDonID == vm.HoaDonID);

            if (hd == null) return NotFound();

            // Cập nhật thông tin chung (Bàn, Hình thức thanh toán)
            hd.BanPhongID = vm.BanPhongID;
            hd.HinhThucThanhToan = vm.HinhThucThanhToan;

            // 3. CẬP NHẬT NGÀY ĐẾN & KHUNG GIỜ VÀO BẢNG DATBAN
            if (hd.DatBan != null)
            {
                // Nếu người dùng có chọn ngày mới
                if (NewNgayDen.HasValue)
                {
                    hd.DatBan.NgayDen = NewNgayDen.Value;
                }

                // Nếu người dùng có chọn khung giờ mới
                if (NewKhungGioID.HasValue)
                {
                    hd.DatBan.KhungGioID = NewKhungGioID.Value;
                }
            }

            // Parse JSON món ăn
            if (!string.IsNullOrEmpty(ItemsJson))
            {
                var items = JsonSerializer.Deserialize<List<InvoiceEditVM.ItemLine>>(ItemsJson);

                // Xóa cũ
                _db.ChiTietHoaDons.RemoveRange(hd.ChiTietHoaDons);

                // Thêm mới
                foreach (var item in items)
                {
                    _db.ChiTietHoaDons.Add(new ChiTietHoaDon
                    {
                        HoaDonID = hd.HoaDonID,
                        MonAnID = item.MonAnID,
                        SoLuong = item.SoLuong,
                        DonGia = item.DonGia,
                        ThanhTien = item.SoLuong * item.DonGia
                    });
                }
            }

            // Cập nhật tổng tiền
            await UpdateTongTienAsync(hd);
            await _db.SaveChangesAsync();

            TempData["msg"] = "Đã lưu hóa đơn.";

            return RedirectToAction(nameof(Edit), new { id = vm.HoaDonID, status });
        }

        // ==============================
        // UPDATE TỔNG TIỀN
        // ==============================
        private Task UpdateTongTienAsync(HoaDon hd)
        {
            var sub = hd.ChiTietHoaDons.Sum(x => x.ThanhTien);
            var vat = sub * 0.1m;
            var final = sub + vat;


            if (final < 0) final = 0;

            hd.TongTien = final;
            return Task.CompletedTask;
        }

        // ==============================
        // DETAILS
        // ==============================
        public async Task<IActionResult> Details(int id, int status = 0)
        {
            var hd = await _db.HoaDons
                .Include(h => h.DatBan).ThenInclude(db => db.BanPhong).ThenInclude(bp => bp.LoaiBanPhong)
                .Include(h => h.ChiTietHoaDons).ThenInclude(ct => ct.MonAn)
                .Include(h => h.TrangThai)
                .FirstOrDefaultAsync(h => h.HoaDonID == id);

            if (hd == null) return NotFound();

            ViewBag.Status = status;

            return View(hd);
        }

        // ==============================
        // PRINT
        // ==============================
        public async Task<IActionResult> Print(int id)
        {
            var hd = await _db.HoaDons
                .Include(h => h.DatBan)
                .Include(h => h.ChiTietHoaDons).ThenInclude(ct => ct.MonAn)
                .Include(h => h.TrangThai)
                .FirstOrDefaultAsync(h => h.HoaDonID == id);

            if (hd == null) return NotFound();

            return View(hd);
        }

        // ==============================
        // DELETE
        // ==============================
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var hd = await _db.HoaDons
                .Include(h => h.DatBan)
                .Include(h => h.TrangThai)
                .FirstOrDefaultAsync(h => h.HoaDonID == id);

            if (hd == null) return NotFound();

            return View(hd);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var hd = await _db.HoaDons.FindAsync(id);
            if (hd != null)
            {
                _db.HoaDons.Remove(hd);
                await _db.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        // ==============================
        // GO MANAGE — quay lại tab đúng + highlight dòng
        // ==============================
        public IActionResult GoManage(int id)
        {
            // Lỗi xảy ra ở dòng này nếu Model HoaDon vẫn còn LoaiDichVu
            var hd = _db.HoaDons.FirstOrDefault(x => x.HoaDonID == id);

            if (hd == null) return NotFound();

            return RedirectToAction("Index", new
            {
                status = hd.TrangThaiID,
                highlight = id
            });
        }
    }
}