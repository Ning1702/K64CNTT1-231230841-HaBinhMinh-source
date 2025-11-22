using System;
using System.Collections.Generic;

namespace Quanlinhahang_Customer.Models;

public partial class HoaDon
{
    public int HoaDonId { get; set; }

    public int DatBanId { get; set; }

    public int? BanPhongId { get; set; }

    public int? TaiKhoanId { get; set; }

    public DateTime NgayLap { get; set; }

    public decimal TongTien { get; set; }

    public string? HinhThucThanhToan { get; set; }

    public int TrangThaiId { get; set; }

    public decimal? Vat { get; set; }

    public virtual BanPhong? BanPhong { get; set; }

    public virtual ICollection<ChiTietHoaDon> ChiTietHoaDons { get; set; } = new List<ChiTietHoaDon>();

    public virtual DatBan DatBan { get; set; } = null!;

    public virtual TaiKhoan? TaiKhoan { get; set; }

    public virtual TrangThaiHoaDon TrangThai { get; set; } = null!;
}
