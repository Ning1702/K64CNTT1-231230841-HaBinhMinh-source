using System;
using System.Collections.Generic;

namespace Quanlinhahang_Customer.Models;

public partial class BanPhong
{
    public int BanPhongId { get; set; }

    public int LoaiBanPhongId { get; set; }

    public string TenBanPhong { get; set; } = null!;

    public int SucChua { get; set; }

    public int TrangThai { get; set; }

    public virtual ICollection<DatBan> DatBans { get; set; } = new List<DatBan>();

    public virtual ICollection<HoaDon> HoaDons { get; set; } = new List<HoaDon>();

    public virtual LoaiBanPhong LoaiBanPhong { get; set; } = null!;
}
