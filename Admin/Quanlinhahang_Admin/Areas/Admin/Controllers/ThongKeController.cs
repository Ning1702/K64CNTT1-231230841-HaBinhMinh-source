using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quanlinhahang_Admin.Data;

namespace Quanlinhahang_Admin.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class ThongKeController : Controller
    {
        private readonly QlnhContext _ctx;
        public ThongKeController(QlnhContext ctx) => _ctx = ctx;

        public IActionResult Index() => View();

        // ============= 1) Doanh thu 12 tháng (Neo mốc năm 2025) =============
        [HttpGet]
        public async Task<IActionResult> RevenueLast12Months()
        {
            var anchorDate = new DateTime(2025, 12, 31);
            var start = new DateTime(anchorDate.Year, anchorDate.Month, 1).AddMonths(-11);

            var raw = await _ctx.HoaDons
                .Where(h => h.NgayLap >= start && h.NgayLap <= anchorDate)
                .GroupBy(h => new { h.NgayLap.Year, h.NgayLap.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(x => x.TongTien) })
                .ToListAsync();

            var result = Enumerable.Range(0, 12)
                .Select(i =>
                {
                    var d = start.AddMonths(i);
                    var hit = raw.FirstOrDefault(r => r.Year == d.Year && r.Month == d.Month);
                    return new
                    {
                        label = d.ToString("MM/yyyy"),
                        value = hit?.Total ?? 0m
                    };
                })
                .ToList();

            return Json(result);
        }

        // ============= 2) Doanh thu theo Quý (Mặc định năm 2025) =============
        [HttpGet]
        public async Task<IActionResult> RevenueQuarterAndYear(int? year)
        {
            int y = year ?? 2025;

            var raw = await _ctx.HoaDons
                .Where(h => h.NgayLap.Year == y)
                .Select(h => new { h.NgayLap.Month, h.TongTien })
                .ToListAsync();

            decimal q1 = raw.Where(x => x.Month <= 3).Sum(x => x.TongTien);
            decimal q2 = raw.Where(x => x.Month >= 4 && x.Month <= 6).Sum(x => x.TongTien);
            decimal q3 = raw.Where(x => x.Month >= 7 && x.Month <= 9).Sum(x => x.TongTien);
            decimal q4 = raw.Where(x => x.Month >= 10).Sum(x => x.TongTien);

            return Json(new { year = y, q1, q2, q3, q4, yearTotal = q1 + q2 + q3 + q4 });
        }

        // ============= 3) Tỷ lệ KH có tài khoản =============
        [HttpGet]
        public async Task<IActionResult> CustomerAccountPercent()
        {
            var total = await _ctx.KhachHangs.CountAsync();
            var haveAccount = await _ctx.KhachHangs.CountAsync(k => k.TaiKhoanID != null);

            var percent = total == 0 ? 0 : (haveAccount * 100.0 / total);
            return Json(new
            {
                totalKH = total,
                coTaiKhoan = haveAccount,
                percent = Math.Round(percent, 2)
            });
        }

        // ============= 4) Nhân viên xuất sắc nhất (theo số đơn) =============
        [HttpGet]
        public async Task<IActionResult> BestEmployee()
        {
            var bestStats = await _ctx.HoaDons
                .Where(h => h.TaiKhoanID != null)
                .GroupBy(h => h.TaiKhoanID)
                .Select(g => new
                {
                    TaiKhoanID = g.Key,
                    TotalRevenue = g.Sum(x => x.TongTien),
                    CountOrders = g.Count()
                })
                .OrderByDescending(x => x.CountOrders)
                .FirstOrDefaultAsync();

            if (bestStats != null)
            {
                string name = "Không xác định";
                int? nvID = null;

                var nv = await _ctx.NhanViens.FirstOrDefaultAsync(n => n.TaiKhoanID == bestStats.TaiKhoanID);
                if (nv != null)
                {
                    name = nv.HoTen;
                    nvID = nv.NhanVienID;
                }

                return Json(new
                {
                    HoTen = name,
                    NhanVienID = nvID,
                    TotalRevenue = bestStats.TotalRevenue,
                    CountOrders = bestStats.CountOrders
                });
            }

            return Json(new
            {
                HoTen = "Chưa có dữ liệu",
                NhanVienID = "-",
                TotalRevenue = 0m,
                CountOrders = 0
            });
        }

        // ============= 5) Top 3 Khách hàng =============
        [HttpGet]
        public async Task<IActionResult> TopCustomers()
        {
            var query = from hd in _ctx.HoaDons
                        join db in _ctx.DatBans on hd.DatBanID equals db.DatBanID
                        join kh in _ctx.KhachHangs on db.KhachHangID equals kh.KhachHangID
                        group hd by new { kh.KhachHangID, kh.HoTen, kh.SoDienThoai } into g
                        select new
                        {
                            TenKhachHang = g.Key.HoTen,
                            SoDienThoai = g.Key.SoDienThoai,
                            TotalSpent = g.Sum(x => x.TongTien)
                        };

            var top3 = await query
                .OrderByDescending(x => x.TotalSpent)
                .Take(3)
                .ToListAsync();

            return Json(top3);
        }
    }
}
