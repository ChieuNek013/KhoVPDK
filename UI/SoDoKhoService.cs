#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace UI
{
    #region Models cho Sơ đồ kho

    public sealed class DonViItem
    {
        public string Id { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public override string ToString() => Ten;
    }

    public sealed class KhoSoDoItem
    {
        public int IdKho { get; set; }
        public string TenKho { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;
        public string IdDonVi { get; set; } = string.Empty;
        public string TenDonVi { get; set; } = string.Empty;
        public int SoKe { get; set; }
        public int SoNgan { get; set; }
        public int SoHop { get; set; }
        public int PhanTramSuDung { get; set; }
        public string TrangThai { get; set; } = "Còn chỗ";
    }

    public sealed class KhoNhomItem
    {
        public string IdDonVi { get; set; } = string.Empty;
        public string TenDonVi { get; set; } = string.Empty;
        public int SoKho { get; set; }
        public int SoKe { get; set; }
        public int SoNgan { get; set; }
        public int SoHop { get; set; }
        public int PhanTramSuDung { get; set; }
        public string TrangThai { get; set; } = "Còn chỗ";
        public bool IsExpanded { get; set; }
        public List<KhoSoDoItem> Children { get; set; } = new List<KhoSoDoItem>();
    }

    public sealed class KeSoDoItem
    {
        public int IdKe { get; set; }
        public int IdKho { get; set; }
        public string TenKe { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;
        public int SoNgan { get; set; }
        public int SoNganCoHop { get; set; }
        public int SoHop { get; set; }
        public int SoLinhVuc { get; set; }
        public int PhanTramSuDung { get; set; }
        public string TrangThai { get; set; } = "Còn chỗ";
    }

    public sealed class NganSoDoItem
    {
        public int IdNgan { get; set; }
        public int IdKe { get; set; }
        public string TenNgan { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;
        public int SoHop { get; set; }
        public int SucChuaToiDa { get; set; } = SoDoKhoService.SucChuaHopMoiNgan;
        public string TrangThai { get; set; } = "Đang trống";
    }

    public sealed class HopSoDoItem
    {
        public int IdHop { get; set; }
        public int IdNgan { get; set; }
        public string TenHop { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;
        public string TenLinhVuc { get; set; } = string.Empty;
        public int SoHoSo { get; set; }
    }

    public sealed class HoSoTrongHopItem
    {
        public int IdHoSo { get; set; }
        public string MaHoSo { get; set; } = string.Empty;
        public string TenHoSo { get; set; } = string.Empty;
        public string TenLinhVuc { get; set; } = string.Empty;
        public string TenDonVi { get; set; } = string.Empty;
        public int SoLuongVB { get; set; }
        public string GhiChu { get; set; } = string.Empty;
    }

    public sealed class BangHopItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private bool _isSelected;
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }
        public int IdHop { get; set; }
        public int IdNgan { get; set; }
        public int IdKe { get; set; }
        public int IdKho { get; set; }
        public string MaHop { get; set; } = string.Empty;
        public string TenHop { get; set; } = string.Empty;
        public string LinhVuc { get; set; } = string.Empty;
        public string ViTri { get; set; } = string.Empty;
        public int SoTaiLieu { get; set; }
    }

    public enum LoaiNodeCay
    {
        ChiNhanh,
        Kho,
        Ke,
        Ngan,
        Hop,
        HoSo,
        Tam
    }

    public sealed class CayNodeItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private bool _isExpanded;
        public LoaiNodeCay Loai { get; set; }
        public int CapDo { get; set; }
        public int Id { get; set; }
        public string IdDonVi { get; set; } = string.Empty;
        public string NhanCap { get; set; } = string.Empty;
        public string TieuDe { get; set; } = string.Empty;
        public string PhuDe { get; set; } = string.Empty;
        public string SoLuongText { get; set; } = string.Empty;
        public string SucChuaText { get; set; } = string.Empty;
        public string TrangThai { get; set; } = string.Empty;
        public int? IdHoSo { get; set; }
        public bool CoCon { get; set; }
        public bool DaTaiCon { get; set; }
        public bool DangTaiCon { get; set; }

        public System.Windows.Thickness ThutLe => new System.Windows.Thickness(CapDo * 22, 0, 4, 0);
        public string KyHieuMo => !CoCon ? string.Empty : (_isExpanded ? "▾" : "▸");

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (_isExpanded == value) return;
                _isExpanded = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(KyHieuMo)));
            }
        }

        public List<CayNodeItem> Children { get; } = new List<CayNodeItem>();

        public static CayNodeItem TaoNodeTam(int capDo, string noiDung = "Đang tải...")
        {
            return new CayNodeItem
            {
                Loai = LoaiNodeCay.Tam,
                CapDo = capDo,
                TieuDe = noiDung,
                CoCon = false,
                DaTaiCon = true
            };
        }
    }

    #endregion

    public sealed class SoDoKhoService : DichVuCoSo
    {
        public const int SucChuaHopMoiNgan = 14;

        #region Tên Stored Procedure (sửa tên SP chỉ cần sửa tại đây)

        private static class TenSp
        {
            public const string LayDonVi = "sp_DonVi_LayDanhSachSoDo";
            public const string LayLinhVuc = "sp_LinhVuc_LayDanhSach";
            public const string LayDanhSachKho = "sp_Kho_LayDanhSachSoDo";
            public const string LayDanhSachKe = "sp_Ke_LayDanhSachSoDo";
            public const string LayDanhSachNgan = "sp_Ngan_LayDanhSachSoDo";
            public const string LayDanhSachHop = "sp_Hop_LayDanhSachSoDo";
            public const string LayHoSoTrongHop = "sp_HoSo_LayDanhSachTrongHopSoDo";
            public const string LayBangHop = "sp_Hop_LayBangSoDo";
            public const string ThemKho = "sp_Kho_ThemSoDo";
            public const string SuaKho = "sp_Kho_SuaSoDo";
            public const string XoaKho = "sp_Kho_XoaSoDo";
            public const string ThemKe = "sp_Ke_ThemSoDo";
            public const string SuaKe = "sp_Ke_SuaSoDo";
            public const string XoaKe = "sp_Ke_XoaSoDo";
            public const string ThemNgan = "sp_Ngan_ThemSoDo";
            public const string SuaNgan = "sp_Ngan_SuaSoDo";
            public const string XoaNgan = "sp_Ngan_XoaSoDo";
            public const string ThemHop = "sp_Hop_ThemSoDo";
            public const string SuaHop = "sp_Hop_SuaSoDo";
            public const string XoaHop = "sp_Hop_XoaSoDo";
            public const string ChuyenHop = "sp_Hop_ChuyenSoDo";
        }

        #endregion

        #region Hàm hỗ trợ tạo tham số

        private static object ChuHoacNull(string? giaTri) =>
            string.IsNullOrWhiteSpace(giaTri) ? DBNull.Value : giaTri.Trim();

        private static object SoHoacNull(int? giaTri) =>
            giaTri.HasValue ? giaTri.Value : DBNull.Value;

        private static string RutGonTenDonVi(string? tenDonVi)
        {
            string s = (tenDonVi ?? string.Empty).Trim();
            if (s.Length == 0) return string.Empty;

            string rutGon = Regex.Replace(
                s,
                @"^\s*Văn\s+phòng\s+đăng\s+ký\s+đất\s+đai\s*[-–—:/]*\s*",
                string.Empty,
                RegexOptions.IgnoreCase).Trim();

            return rutGon.Length > 0 ? rutGon : s;
        }

        private static List<T> LocTheoTrangThai<T>(List<T> ds, string? trangThai, Func<T, string> layTrangThai)
        {
            if (string.IsNullOrWhiteSpace(trangThai)) return ds;
            return ds.FindAll(x => string.Equals(layTrangThai(x), trangThai, StringComparison.OrdinalIgnoreCase));
        }

        #endregion

        #region Tính trạng thái sức chứa

        public static int TinhPhanTram(int soHop, int soNgan)
        {
            int sucChua = Math.Max(1, soNgan) * SucChuaHopMoiNgan;
            if (soNgan <= 0 || soHop <= 0) return 0;
            return Math.Min(100, (int)Math.Round(soHop * 100.0 / sucChua));
        }

        public static string TinhTrangThaiTheoPhanTram(int phanTram, int soHop)
        {
            if (soHop <= 0) return "Còn chỗ";
            if (phanTram >= 100) return "Đã đầy";
            if (phanTram >= 65) return "Gần đầy";
            return "Còn chỗ";
        }

        public static string TinhTrangThaiNgan(int soHop, int sucChua = SucChuaHopMoiNgan)
        {
            if (soHop <= 0) return "Đang trống";
            if (soHop >= sucChua) return "Đã đầy";
            if (soHop * 100 >= sucChua * 65) return "Gần đầy";
            return "Còn chỗ";
        }

        #endregion

        #region Danh mục bộ lọc

        public Task<List<DonViItem>> LayDonViAsync(CancellationToken ct = default)
        {
            return DocDanhSachAsync(TenSp.LayDonVi, null, rd => new DonViItem
            {
                Id = Chu(rd, 0) ?? string.Empty,
                Ten = RutGonTenDonVi(Chu(rd, 1))
            }, ct: ct);
        }

        public Task<List<DanhMucItem>> LayLinhVucAsync(CancellationToken ct = default)
        {
            return DocDanhSachAsync(TenSp.LayLinhVuc, null, rd => new DanhMucItem
            {
                Id = Convert.ToInt32(rd.GetValue(0)),
                Ten = Chu(rd, 1) ?? string.Empty
            }, ct: ct);
        }

        #endregion

        #region Tải dữ liệu phân cấp (Kho -> Kệ -> Ngăn -> Hộp -> Hồ sơ)

        public async Task<List<KhoSoDoItem>> LayDanhSachKhoAsync(string? idDonVi, int? idLinhVuc, string? trangThai, CancellationToken ct = default)
        {
            string? idDonViLoc = PhamViDonVi.LayIdDonViLoc(idDonVi);
            var ds = await DocDanhSachAsync(TenSp.LayDanhSachKho, cmd =>
            {
                cmd.Parameters.Add("@idDonVi", SqlDbType.VarChar, 5).Value = ChuHoacNull(idDonViLoc);
                cmd.Parameters.Add("@idLinhVuc", SqlDbType.Int).Value = SoHoacNull(idLinhVuc);
            }, rd =>
            {
                int soKe = SoNguyen(rd, 5) ?? 0;
                int soNgan = SoNguyen(rd, 6) ?? 0;
                int soHop = SoNguyen(rd, 7) ?? 0;
                int pct = TinhPhanTram(soHop, soNgan);
                return new KhoSoDoItem
                {
                    IdKho = Convert.ToInt32(rd.GetValue(0)),
                    TenKho = Chu(rd, 1) ?? string.Empty,
                    GhiChu = Chu(rd, 2) ?? string.Empty,
                    IdDonVi = Chu(rd, 3) ?? string.Empty,
                    TenDonVi = RutGonTenDonVi(Chu(rd, 4)),
                    SoKe = soKe,
                    SoNgan = soNgan,
                    SoHop = soHop,
                    PhanTramSuDung = pct,
                    TrangThai = TinhTrangThaiTheoPhanTram(pct, soHop)
                };
            }, ct: ct);

            return LocTheoTrangThai(ds, trangThai, x => x.TrangThai);
        }

        public async Task<List<KeSoDoItem>> LayDanhSachKeAsync(int idKho, int? idLinhVuc, string? trangThai, CancellationToken ct = default)
        {
            var ds = await DocDanhSachAsync(TenSp.LayDanhSachKe, cmd =>
            {
                cmd.Parameters.Add("@idKho", SqlDbType.Int).Value = idKho;
                cmd.Parameters.Add("@idLinhVuc", SqlDbType.Int).Value = SoHoacNull(idLinhVuc);
            }, rd =>
            {
                int soNgan = SoNguyen(rd, 4) ?? 0;
                int soNganCoHop = SoNguyen(rd, 5) ?? 0;
                int soHop = SoNguyen(rd, 6) ?? 0;
                int soLinhVuc = SoNguyen(rd, 7) ?? 0;
                int pct = TinhPhanTram(soHop, soNgan);
                return new KeSoDoItem
                {
                    IdKe = Convert.ToInt32(rd.GetValue(0)),
                    IdKho = Convert.ToInt32(rd.GetValue(1)),
                    TenKe = Chu(rd, 2) ?? string.Empty,
                    GhiChu = Chu(rd, 3) ?? string.Empty,
                    SoNgan = soNgan,
                    SoNganCoHop = soNganCoHop,
                    SoHop = soHop,
                    SoLinhVuc = soLinhVuc,
                    PhanTramSuDung = pct,
                    TrangThai = TinhTrangThaiTheoPhanTram(pct, soHop)
                };
            }, ct: ct);

            return LocTheoTrangThai(ds, trangThai, x => x.TrangThai);
        }

        public async Task<List<NganSoDoItem>> LayDanhSachNganAsync(int idKe, int? idLinhVuc, string? trangThai, CancellationToken ct = default)
        {
            var ds = await DocDanhSachAsync(TenSp.LayDanhSachNgan, cmd =>
            {
                cmd.Parameters.Add("@idKe", SqlDbType.Int).Value = idKe;
                cmd.Parameters.Add("@idLinhVuc", SqlDbType.Int).Value = SoHoacNull(idLinhVuc);
            }, rd =>
            {
                int soHop = SoNguyen(rd, 4) ?? 0;
                return new NganSoDoItem
                {
                    IdNgan = Convert.ToInt32(rd.GetValue(0)),
                    IdKe = Convert.ToInt32(rd.GetValue(1)),
                    TenNgan = Chu(rd, 2) ?? string.Empty,
                    GhiChu = Chu(rd, 3) ?? string.Empty,
                    SoHop = soHop,
                    SucChuaToiDa = SucChuaHopMoiNgan,
                    TrangThai = TinhTrangThaiNgan(soHop, SucChuaHopMoiNgan)
                };
            }, ct: ct);

            return LocTheoTrangThai(ds, trangThai, x => x.TrangThai);
        }

        public Task<List<HopSoDoItem>> LayDanhSachHopAsync(int idNgan, int? idLinhVuc, CancellationToken ct = default)
        {
            return DocDanhSachAsync(TenSp.LayDanhSachHop, cmd =>
            {
                cmd.Parameters.Add("@idNgan", SqlDbType.Int).Value = idNgan;
                cmd.Parameters.Add("@idLinhVuc", SqlDbType.Int).Value = SoHoacNull(idLinhVuc);
            }, rd => new HopSoDoItem
            {
                IdHop = Convert.ToInt32(rd.GetValue(0)),
                IdNgan = SoNguyen(rd, 1) ?? idNgan,
                TenHop = Chu(rd, 2) ?? string.Empty,
                GhiChu = Chu(rd, 3) ?? string.Empty,
                TenLinhVuc = Chu(rd, 4) ?? "Chưa phân loại",
                SoHoSo = SoNguyen(rd, 5) ?? 0
            }, ct: ct);
        }

        public Task<List<HoSoTrongHopItem>> LayDanhSachHoSoTrongHopAsync(int idHop, CancellationToken ct = default)
        {
            return DocDanhSachAsync(TenSp.LayHoSoTrongHop, cmd =>
            {
                cmd.Parameters.Add("@idHop", SqlDbType.Int).Value = idHop;
            }, rd => new HoSoTrongHopItem
            {
                IdHoSo = Convert.ToInt32(rd.GetValue(0)),
                MaHoSo = Chu(rd, 1) ?? string.Empty,
                TenHoSo = Chu(rd, 2) ?? string.Empty,
                TenLinhVuc = Chu(rd, 3) ?? string.Empty,
                TenDonVi = RutGonTenDonVi(Chu(rd, 4)),
                SoLuongVB = SoNguyen(rd, 5) ?? 0,
                GhiChu = Chu(rd, 6) ?? string.Empty
            }, ct: ct);
        }

        #endregion

        #region Tab Bảng và Tab Cây

        public Task<List<BangHopItem>> LayBangHopAsync(string? idDonVi, int? idLinhVuc, CancellationToken ct = default)
        {
            string? idDonViLoc = PhamViDonVi.LayIdDonViLoc(idDonVi);
            return DocDanhSachAsync(TenSp.LayBangHop, cmd =>
            {
                cmd.Parameters.Add("@idDonVi", SqlDbType.VarChar, 5).Value = ChuHoacNull(idDonViLoc);
                cmd.Parameters.Add("@idLinhVuc", SqlDbType.Int).Value = SoHoacNull(idLinhVuc);
            }, rd => new BangHopItem
            {
                IdHop = Convert.ToInt32(rd.GetValue(0)),
                IdNgan = Convert.ToInt32(rd.GetValue(1)),
                IdKe = Convert.ToInt32(rd.GetValue(2)),
                IdKho = Convert.ToInt32(rd.GetValue(3)),
                MaHop = Chu(rd, 4) ?? string.Empty,
                TenHop = Chu(rd, 5) ?? string.Empty,
                LinhVuc = Chu(rd, 6) ?? string.Empty,
                ViTri = Chu(rd, 7) ?? string.Empty,
                SoTaiLieu = SoNguyen(rd, 8) ?? 0
            }, ct: ct);
        }

        #endregion

        #region Quản lý Kho / Kệ / Ngăn / Hộp

        public Task<int> ThemKhoAsync(string tenKho, string? ghiChu, string idDonVi)
        {
            string ten = tenKho.Trim();
            string dv = idDonVi.Trim();
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.ThemKho, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@tenKho", SqlDbType.NVarChar, 255).Value = ten;
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = ChuHoacNull(ghiChu);
                    cmd.Parameters.Add("@idDonVi", SqlDbType.VarChar, 5).Value = dv;
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Thêm kho", "TBLKho", ten, $"Thêm kho \"{ten}\" (đơn vị {dv})");
                return kq;
            });
        }

        public Task<int> SuaKhoAsync(int idKho, string tenKho, string? ghiChu)
        {
            string ten = tenKho.Trim();
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.SuaKho, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@idKho", SqlDbType.Int).Value = idKho;
                    cmd.Parameters.Add("@tenKho", SqlDbType.NVarChar, 255).Value = ten;
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = ChuHoacNull(ghiChu);
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Sửa kho", "TBLKho", idKho.ToString(), $"Cập nhật kho #{idKho}: \"{ten}\"");
                return kq;
            });
        }

        public Task<int> XoaKhoAsync(int idKho, string? tenKho = null)
        {
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.XoaKho, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@idKho", SqlDbType.Int).Value = idKho;
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Xóa kho", "TBLKho", idKho.ToString(), $"Xóa mềm kho #{idKho} ({tenKho ?? ""})");
                return kq;
            });
        }

        public Task<int> ThemKeAsync(string tenKe, string? ghiChu, int idKho)
        {
            string ten = tenKe.Trim();
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.ThemKe, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@tenKe", SqlDbType.NVarChar, 255).Value = ten;
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = ChuHoacNull(ghiChu);
                    cmd.Parameters.Add("@idKho", SqlDbType.Int).Value = idKho;
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Thêm kệ", "TBLKe", ten, $"Thêm kệ \"{ten}\" vào kho #{idKho}");
                return kq;
            });
        }

        public Task<int> SuaKeAsync(int idKe, string tenKe, string? ghiChu)
        {
            string ten = tenKe.Trim();
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.SuaKe, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@idKe", SqlDbType.Int).Value = idKe;
                    cmd.Parameters.Add("@tenKe", SqlDbType.NVarChar, 255).Value = ten;
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = ChuHoacNull(ghiChu);
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Sửa kệ", "TBLKe", idKe.ToString(), $"Cập nhật kệ #{idKe}: \"{ten}\"");
                return kq;
            });
        }

        public Task<int> XoaKeAsync(int idKe, string? tenKe = null)
        {
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.XoaKe, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@idKe", SqlDbType.Int).Value = idKe;
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Xóa kệ", "TBLKe", idKe.ToString(), $"Xóa mềm kệ #{idKe} ({tenKe ?? ""})");
                return kq;
            });
        }

        public Task<int> ThemNganAsync(string tenNgan, string? ghiChu, int idKe)
        {
            string ten = tenNgan.Trim();
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.ThemNgan, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@tenNgan", SqlDbType.NVarChar, 255).Value = ten;
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = ChuHoacNull(ghiChu);
                    cmd.Parameters.Add("@idKe", SqlDbType.Int).Value = idKe;
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Thêm ngăn", "TBLNgan", ten, $"Thêm ngăn \"{ten}\" vào kệ #{idKe}");
                return kq;
            });
        }

        public Task<int> SuaNganAsync(int idNgan, string tenNgan, string? ghiChu)
        {
            string ten = tenNgan.Trim();
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.SuaNgan, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@idNgan", SqlDbType.Int).Value = idNgan;
                    cmd.Parameters.Add("@tenNgan", SqlDbType.NVarChar, 255).Value = ten;
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = ChuHoacNull(ghiChu);
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Sửa ngăn", "TBLNgan", idNgan.ToString(), $"Cập nhật ngăn #{idNgan}: \"{ten}\"");
                return kq;
            });
        }

        public Task<int> XoaNganAsync(int idNgan, string? tenNgan = null)
        {
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.XoaNgan, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@idNgan", SqlDbType.Int).Value = idNgan;
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Xóa ngăn", "TBLNgan", idNgan.ToString(), $"Xóa mềm ngăn #{idNgan} ({tenNgan ?? ""})");
                return kq;
            });
        }

        public Task<int> ThemHopAsync(string tenHop, string? ghiChu, int idNgan, string? idDonVi, int? idLinhVuc)
        {
            string ten = tenHop.Trim();
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.ThemHop, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@tenHop", SqlDbType.NVarChar, 20).Value = ten;
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 50).Value = ChuHoacNull(ghiChu);
                    cmd.Parameters.Add("@idNgan", SqlDbType.Int).Value = idNgan;
                    cmd.Parameters.Add("@idDonVi", SqlDbType.VarChar, 5).Value = ChuHoacNull(idDonVi);
                    cmd.Parameters.Add("@idLinhVuc", SqlDbType.Int).Value = SoHoacNull(idLinhVuc);
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Thêm hộp", "TBLHop", ten, $"Thêm hộp \"{ten}\" vào ngăn #{idNgan}");
                return kq;
            });
        }

        public Task<int> SuaHopAsync(int idHop, string tenHop, string? ghiChu)
        {
            string ten = tenHop.Trim();
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.SuaHop, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@idHop", SqlDbType.Int).Value = idHop;
                    cmd.Parameters.Add("@tenHop", SqlDbType.NVarChar, 20).Value = ten;
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 50).Value = ChuHoacNull(ghiChu);
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Sửa hộp", "TBLHop", idHop.ToString(), $"Cập nhật hộp #{idHop}: \"{ten}\"");
                return kq;
            });
        }

        public Task<int> XoaHopAsync(int idHop, string? tenHop = null)
        {
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int kq;
                using (var cmd = new SqlCommand(TenSp.XoaHop, conn, tran) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@idHop", SqlDbType.Int).Value = idHop;
                    kq = await cmd.ExecuteNonQueryAsync();
                }
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Xóa hộp", "TBLHop", idHop.ToString(), $"Xóa mềm hộp #{idHop} ({tenHop ?? ""})");
                return kq;
            });
        }

        #endregion

        public async Task<int> ChuyenHopAsync(IEnumerable<int> dsIdHop, int idNganDich, string? idDonViDich)
        {
            var ids = new List<int>();
            foreach (int id in dsIdHop)
            {
                if (id > 0 && !ids.Contains(id)) ids.Add(id);
            }
            if (ids.Count == 0) return 0;
            ids.Sort();

            return await ChayGiaoDichAsync(async (conn, tran) =>
            {
                int tong = 0;
                foreach (int idHop in ids)
                {
                    using var cmd = new SqlCommand(TenSp.ChuyenHop, conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    };
                    cmd.Parameters.Add("@idHop", SqlDbType.Int).Value = idHop;
                    cmd.Parameters.Add("@idNgan", SqlDbType.Int).Value = idNganDich;
                    cmd.Parameters.Add("@idDonVi", SqlDbType.VarChar, 5).Value = ChuHoacNull(idDonViDich);
                    await cmd.ExecuteNonQueryAsync();
                    tong++;
                }
                string dsMa = string.Join(",", ids);
                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Sơ đồ kho", "Chuyển hộp", "TBLHop", dsMa.Length > 100 ? dsMa.Substring(0, 100) : dsMa,
                    $"Chuyển {ids.Count} hộp ({dsMa}) sang ngăn #{idNganDich} (đơn vị {idDonViDich ?? "theo kho đích"})");
                return tong;
            });
        }
    }
}