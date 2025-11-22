using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Quanlinhahang_Admin.Data;
using Quanlinhahang_Admin.Models;
using Microsoft.Extensions.Configuration; // Thêm thư viện này
using System.IO;

namespace Quanlinhahang_Admin.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class MonAnsController : Controller
    {
        private readonly QlnhContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _configuration; // 1. Khai báo biến cấu hình

        // 2. Inject IConfiguration vào Constructor
        public MonAnsController(QlnhContext context, IWebHostEnvironment env, IConfiguration configuration)
        {
            _context = context;
            _env = env;
            _configuration = configuration;
        }

        // =============================
        // INDEX
        // =============================
        public IActionResult Index(int? DanhMucID)
        {
            var query = _context.MonAns
                .Include(m => m.DanhMuc)
                .AsQueryable();

            ViewBag.DanhMucList = _context.DanhMucMons.ToList();
            ViewBag.SelectedDanhMuc = DanhMucID;

            if (DanhMucID != null && DanhMucID > 0)
                query = query.Where(x => x.DanhMucID == DanhMucID);

            return View(query.ToList());
        }

        // =============================
        // TẠO SelectListItem TRẠNG THÁI
        // =============================
        private IEnumerable<SelectListItem> GetTrangThaiList()
        {
            return new List<SelectListItem>
            {
                new SelectListItem { Text = "Còn bán", Value = "Còn bán" },
                new SelectListItem { Text = "Ngừng bán", Value = "Ngừng bán" }
            };
        }

        // =============================
        // CREATE (GET)
        // =============================
        public IActionResult Create()
        {
            ViewBag.DanhMucID = new SelectList(_context.DanhMucMons, "DanhMucID", "TenDanhMuc");
            ViewBag.TrangThaiList = GetTrangThaiList();
            return View();
        }

        // =============================
        // CREATE (POST)
        // =============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(MonAn monAn, IFormFile? HinhAnh)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.DanhMucID = new SelectList(_context.DanhMucMons, "DanhMucID", "TenDanhMuc", monAn.DanhMucID);
                ViewBag.TrangThaiList = GetTrangThaiList();
                return View(monAn);
            }

            // Xử lý lưu ảnh sang Project Customer
            if (HinhAnh != null)
            {
                // Lấy đường dẫn folder Customer từ appsettings.json
                string customerFolder = _configuration["CustomerImageSettings:MonAnPath"];

                // Kiểm tra nếu chưa cấu hình thì báo lỗi hoặc fallback (tùy chọn)
                if (string.IsNullOrEmpty(customerFolder))
                {
                    // Fallback về folder admin nếu quên cấu hình (để tránh crash)
                    customerFolder = Path.Combine(_env.WebRootPath, "images/monan");
                }

                if (!Directory.Exists(customerFolder))
                    Directory.CreateDirectory(customerFolder);

                // Tạo tên file
                string filename = Guid.NewGuid() + Path.GetExtension(HinhAnh.FileName);
                string filePath = Path.Combine(customerFolder, filename);

                // Lưu file vật lý sang bên Customer
                using (var fs = new FileStream(filePath, FileMode.Create))
                    await HinhAnh.CopyToAsync(fs);

                // Lưu vào DB đường dẫn tương đối để Customer hiển thị được
                // Ví dụ Customer dùng: <img src="~/anh/Monan/tenfile.jpg" />
                monAn.HinhAnhURL = "anh/Monan/" + filename;
            }

            _context.MonAns.Add(monAn);
            await _context.SaveChangesAsync();

            TempData["msg"] = "Thêm món ăn thành công!";
            return RedirectToAction(nameof(Index));
        }

        // =============================
        // EDIT (GET)
        // =============================
        public async Task<IActionResult> Edit(int id)
        {
            var mon = await _context.MonAns.FindAsync(id);
            if (mon == null) return NotFound();

            ViewBag.DanhMucID = new SelectList(_context.DanhMucMons, "DanhMucID", "TenDanhMuc", mon.DanhMucID);
            ViewBag.TrangThaiList = GetTrangThaiList();

            return View(mon);
        }

        // =============================
        // EDIT (POST)
        // =============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(MonAn monAn, IFormFile? HinhAnh)
        {
            var existing = await _context.MonAns.FindAsync(monAn.MonAnID);
            if (existing == null) return NotFound();

            if (!ModelState.IsValid)
            {
                ViewBag.DanhMucID = new SelectList(_context.DanhMucMons, "DanhMucID", "TenDanhMuc", monAn.DanhMucID);
                ViewBag.TrangThaiList = GetTrangThaiList();
                return View(monAn);
            }

            // Cập nhật thông tin cơ bản
            existing.TenMon = monAn.TenMon;
            existing.DanhMucID = monAn.DanhMucID;
            existing.DonGia = monAn.DonGia;
            existing.TrangThai = monAn.TrangThai;
            existing.MoTa = monAn.MoTa;

            // Xử lý ảnh (Phần gây lỗi cũ)
            if (HinhAnh != null)
            {
                // 1. Lấy đường dẫn gốc từ cấu hình SharedStorage
                string sharedPath = _configuration["SharedStorage:Path"];

                // Kiểm tra kỹ nếu quên cấu hình thì báo lỗi rõ ràng thay vì crash
                if (string.IsNullOrEmpty(sharedPath))
                {
                    // Tạm thời fallback về thư mục gốc nếu chưa cấu hình (để không bị sập web)
                    sharedPath = Path.Combine(_env.WebRootPath, "images");
                }

                string saveFolder = Path.Combine(sharedPath, "Monan");

                // 2. Xóa ảnh cũ (nếu có)
                if (!string.IsNullOrEmpty(existing.HinhAnhURL))
                {
                    string oldFileName = Path.GetFileName(existing.HinhAnhURL);
                    // Code cũ bị lỗi ở dòng dưới đây do saveFolder bị null
                    string oldPath = Path.Combine(saveFolder, oldFileName);

                    if (System.IO.File.Exists(oldPath))
                        System.IO.File.Delete(oldPath);
                }

                // 3. Lưu ảnh mới
                if (!Directory.Exists(saveFolder)) Directory.CreateDirectory(saveFolder);

                string filename = Guid.NewGuid() + Path.GetExtension(HinhAnh.FileName);
                string filePath = Path.Combine(saveFolder, filename);

                using (var fs = new FileStream(filePath, FileMode.Create))
                    await HinhAnh.CopyToAsync(fs);

                // Cập nhật đường dẫn hiển thị
                existing.HinhAnhURL = "/img-shared/Monan/" + filename;
            }

            await _context.SaveChangesAsync();
            TempData["msg"] = "Cập nhật thành công!";
            return RedirectToAction(nameof(Index));
        }

        // =============================
        // DELETE (AJAX)
        // =============================
        [HttpPost]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var mon = await _context.MonAns.FindAsync(id);
            if (mon == null) return NotFound();

            // XÓA CHI TIẾT HÓA ĐƠN LIÊN QUAN
            var ct = await _context.ChiTietHoaDons
                                   .Where(x => x.MonAnID == id)
                                   .ToListAsync();

            if (ct.Any())
                _context.ChiTietHoaDons.RemoveRange(ct);

            // XÓA ẢNH BÊN CUSTOMER
            if (!string.IsNullOrEmpty(mon.HinhAnhURL))
            {
                string customerFolder = _configuration["CustomerImageSettings:MonAnPath"];
                string fileName = Path.GetFileName(mon.HinhAnhURL);
                string path = Path.Combine(customerFolder, fileName);

                if (System.IO.File.Exists(path))
                    System.IO.File.Delete(path);
            }

            // XÓA MÓN
            _context.MonAns.Remove(mon);
            await _context.SaveChangesAsync();

            return Ok(new { message = "success" });
        }
    }
}