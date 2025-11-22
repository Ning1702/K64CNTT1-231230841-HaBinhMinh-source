using System;
using System.Collections.Generic;

namespace Quanlinhahang_Customer.Models;

public partial class TaiKhoanKhachHang
{
    public int TkkhachHangId { get; set; }

    public int KhachHangId { get; set; }

    public string TenDangNhap { get; set; } = null!;

    public string MatKhauHash { get; set; } = null!;

    public string? Email { get; set; }

    public string TrangThai { get; set; } = null!;

    public virtual KhachHang KhachHang { get; set; } = null!;
}
