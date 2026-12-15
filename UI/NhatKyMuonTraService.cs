using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace UI
{

    public class NhatKyItem
    {
        public int Id { get; set; }
        public string NguoiMuon { get; set; } = string.Empty;
        public DateTime NgayMuon { get; set; }
        public DateTime? NgayTra { get; set; }
        public string NoiDung { get; set; } = string.Empty;
        public bool DaTra { get; set; }

        public string NgayMuonText => NgayMuon.ToString("dd/MM/yyyy");
        public string NgayTraText => DaTra && NgayTra.HasValue ? NgayTra.Value.ToString("dd/MM/yyyy") : "—";
        public string TrangThaiText => DaTra ? "Đã trả" : "Đang mượn";
        public string NoiDungText => string.IsNullOrWhiteSpace(NoiDung) ? "(Không ghi nội dung yêu cầu)" : NoiDung;

        public string SoNgayText
        {
            get
            {
                DateTime den = DaTra && NgayTra.HasValue ? NgayTra.Value : DateTime.Today;
                int n = Math.Max(0, (den.Date - NgayMuon.Date).Days);
                if (DaTra) return n == 0 ? "trong ngày" : n + " ngày";
                return "đã " + n + " ngày";
            }
        }
    }

    public class ChiTietMuonTra
    {
        public int Id { get; set; }
        public bool DaTra { get; set; }

        public string MaHoSo { get; set; } = string.Empty;
        public string LoaiHoSo { get; set; } = string.Empty;

        public string NguoiMuon { get; set; } = string.Empty;
        public string DienThoaiMuon { get; set; } = string.Empty;
        public string NgayMuonText { get; set; } = string.Empty;

        public string NguoiTra { get; set; } = string.Empty;
        public string DienThoaiTra { get; set; } = string.Empty;
        public string NgayTraText { get; set; } = string.Empty;

        public string YeuCau { get; set; } = string.Empty;
        public string MucDich { get; set; } = string.Empty;
        public string PhuongThuc { get; set; } = string.Empty;
        public string DiaChi { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;
        public string CanBo { get; set; } = string.Empty;
    }

    public class NhatKyMuonTraService : DichVuCoSo
    {
        public Task<List<NhatKyItem>> NhatKyAsync(int idHoSo)
        {
            return DocDanhSachAsync("sp_MuonTra_HoSo",
                cmd => cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = idHoSo,
                rd => new NhatKyItem
                {
                    Id = Convert.ToInt32(rd.GetValue(0)),
                    NguoiMuon = Chu(rd, 1) ?? "",
                    NgayMuon = Ngay(rd, 2) ?? DateTime.MinValue,
                    NgayTra = Ngay(rd, 3),
                    NoiDung = Chu(rd, 4) ?? "",
                    DaTra = (SoNguyen(rd, 5) ?? 0) == 1
                });
        }

            public async Task<ChiTietMuonTra?> ChiTietAsync(int idMuonTra)
            {
                List<ChiTietMuonTra> ds = await DocDanhSachAsync("sp_MuonTra_LayChiTiet", cmd => cmd.Parameters.Add("@id", SqlDbType.Int).Value = idMuonTra, rd => new ChiTietMuonTra
                    {
                        Id = Convert.ToInt32(rd.GetValue(0)),
                        MaHoSo = Or(Chu(rd, 1)),
                        LoaiHoSo = Or(Chu(rd, 2)),
                        NguoiMuon = Or(Chu(rd, 3)),
                        DienThoaiMuon = Or(Chu(rd, 4)),
                        NgayMuonText = NgayChu(Ngay(rd, 5)),
                        NguoiTra = Or(Chu(rd, 6)),
                        DienThoaiTra = Or(Chu(rd, 7)),
                        NgayTraText = NgayChu(Ngay(rd, 8)),
                        YeuCau = Or(Chu(rd, 9)),
                        MucDich = Or(Chu(rd, 10)),
                        PhuongThuc = Or(Chu(rd, 11)),
                        DiaChi = Or(Chu(rd, 12)),
                        GhiChu = Or(Chu(rd, 13)),
                        CanBo = Or(Chu(rd, 14)),
                        DaTra = (SoNguyen(rd, 15) ?? 0) == 1
                    });
                return ds.FirstOrDefault();
            }

        private static string Or(string? s) => string.IsNullOrWhiteSpace(s) ? string.Empty : s.Trim();

        private static string NgayChu(DateTime? d) => d.HasValue ? d.Value.ToString("dd/MM/yyyy") : string.Empty;
    }
}