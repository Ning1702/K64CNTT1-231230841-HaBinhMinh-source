using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace Quanlinhahang_Admin.Models
{
    public partial class HoaDon
    {
        public int HoaDonID { get; set; }

        public int DatBanID { get; set; }

        public int? TaiKhoanID { get; set; }

        public DateTime NgayLap { get; set; }

        public decimal TongTien { get; set; }

        public decimal GiamGia { get; set; }

        public int DiemCong { get; set; }

        public int DiemSuDung { get; set; }

        public string? HinhThucThanhToan { get; set; }

        // ❌ KHÔNG CÓ TRONG DATABASE → PHẢI NOTMAPPED
        [NotMapped]
        public string TrangThai { get; set; } = "Chưa xác nhận";

        // Thuộc tính ảo để hiển thị
        [NotMapped]
        public string TrangThaiThanhToan
        {
            get
            {
                if (TrangThai.Contains("thanh toán", StringComparison.OrdinalIgnoreCase))
                    return "Đã thanh toán";
                return "Chưa thanh toán";
            }
            set { }
        }

        public decimal? VAT { get; set; }

        // ❌ KHÔNG CÓ TRONG DATABASE → PHẢI NOTMAPPED
        [NotMapped]
        public string? LoaiDichVu { get; set; }

        public virtual ICollection<ChiTietHoaDon> ChiTietHoaDons { get; set; } = new List<ChiTietHoaDon>();
        public virtual DatBan DatBan { get; set; } = null!;
        public virtual TaiKhoan? TaiKhoan { get; set; }
    }
}
