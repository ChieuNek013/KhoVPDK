using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace UI
{

    public class DvhcCuItem
    {
        public string Id { get; set; } = string.Empty;
        public string MaHuyen { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string IdTinh { get; set; } = string.Empty;
    }

    public class TinhItem
    {
        public string Id { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
    }

    public class DvhcItem
    {
        public string Id { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string MaHuyen { get; set; } = string.Empty;
    }

    public class AnhXaItem
    {
        public string IdDVHCCu { get; set; } = string.Empty;
        public string IdDVHC { get; set; } = string.Empty;
    }

    public class DvhcDuLieu
    {
        public List<DvhcCuItem> Cu { get; } = new List<DvhcCuItem>();
        public List<DvhcItem> Moi { get; } = new List<DvhcItem>();
        public List<AnhXaItem> AnhXa { get; } = new List<AnhXaItem>();
        public List<TinhItem> TinhCu { get; } = new List<TinhItem>();
        public List<DvhcCuItem> HuyenCu { get; } = new List<DvhcCuItem>();
        public List<TinhItem> TinhMoi { get; } = new List<TinhItem>();
    }

    public class LoaiDatItem
    {
        public string Ma { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string HienThi { get { return Ma + " - " + Ten; } }
    }

    public class LoaiDatChonItem : INotifyPropertyChanged
    {
        private bool _isSelected;
        public string Ma { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string HienThi { get { return Ma + " - " + Ten; } }
        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
        public override string ToString() { return HienThi; }
    }

    public static class LoaiDatHelper
    {
        public static List<LoaiDatChonItem> TaoDanhSachChon()
        {
            return NhapHoSoDatDai.DanhSachLoaiDat
                .Select(x => new LoaiDatChonItem { Ma = x.Ma, Ten = x.Ten })
                .ToList();
        }

        public static string? GhepMaDaChon(IEnumerable<LoaiDatChonItem> ds)
        {
            if (ds == null) return null;
            var ma = ds.Where(x => x != null && x.IsSelected && !string.IsNullOrWhiteSpace(x.Ma))
                       .Select(x => x.Ma.Trim().ToUpperInvariant())
                       .Distinct(StringComparer.OrdinalIgnoreCase)
                       .ToList();
            return ma.Count == 0 ? null : string.Join("+", ma);
        }

        public static string ChuanHoaMa(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            var parts = raw.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries)
                           .Select(p => p.Trim().ToUpperInvariant())
                           .Where(p => p.Length > 0)
                           .Distinct(StringComparer.OrdinalIgnoreCase)
                           .ToList();
            return parts.Count == 0 ? string.Empty : string.Join("+", parts);
        }

        public static string DinhDangHienThi(string? maLoaiDat)
        {
            string chuan = ChuanHoaMa(maLoaiDat);
            if (chuan.Length == 0) return string.Empty;
            var parts = chuan.Split('+');
            if (parts.Length == 1)
            {
                var ld = NhapHoSoDatDai.DanhSachLoaiDat.FirstOrDefault(
                    l => string.Equals(l.Ma, parts[0], StringComparison.OrdinalIgnoreCase));
                return ld != null ? ld.HienThi : parts[0];
            }
            return chuan;
        }

        public static string DinhDangHienThiOChon(IEnumerable<LoaiDatChonItem> ds)
        {
            if (ds == null) return string.Empty;
            var daChon = ds.Where(x => x != null && x.IsSelected).ToList();
            if (daChon.Count == 0) return string.Empty;
            if (daChon.Count == 1) return daChon[0].HienThi;
            return string.Join("+", daChon.Select(x => x.Ma));
        }

        public static string DinhDangGhiChuDayDu(IEnumerable<LoaiDatChonItem> ds)
        {
            if (ds == null) return "Chọn một hoặc nhiều loại đất";
            var daChon = ds.Where(x => x != null && x.IsSelected).ToList();
            if (daChon.Count == 0) return "Chọn một hoặc nhiều loại đất";
            return string.Join(" + ", daChon.Select(x => x.HienThi));
        }

        public static void BoChonTatCa(IEnumerable<LoaiDatChonItem> ds)
        {
            if (ds == null) return;
            foreach (var item in ds)
            {
                if (item != null) item.IsSelected = false;
            }
        }

        public static void XuLyNhanMoDanhSach(System.Windows.Controls.ComboBox cbo, MouseButtonEventArgs e)
        {
            if (cbo == null || cbo.IsDropDownOpen) return;
            DependencyObject? cur = e.OriginalSource as DependencyObject;
            while (cur != null && cur != cbo)
            {
                if (cur is ToggleButton || cur is System.Windows.Controls.CheckBox) return;
                cur = VisualTreeHelper.GetParent(cur);
            }
            cbo.IsDropDownOpen = true;
            e.Handled = true;
        }
    }

    public class ThuaDatItem : System.ComponentModel.INotifyPropertyChanged
    {
        private int _stt;
        public int Stt
        {
            get => _stt;
            set
            {
                if (_stt == value) return;
                _stt = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Stt)));
            }
        }

        public int SoTo { get; set; }
        public int SoThua { get; set; }
        public decimal? DienTich { get; set; }
        public string LoaiDat { get; set; } = string.Empty;
        public string LoaiDatHienThi { get; set; } = string.Empty;

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    public class HoSoInput
    {
        public string SoHoSo { get; set; } = string.Empty;
        public string TenHoSo { get; set; } = string.Empty;
        public string TieuDe { get; set; } = string.Empty;
        public string SoQDGiay { get; set; } = string.Empty;
        public int IdLoaiHS { get; set; }
        public string IdDVHCCu { get; set; } = string.Empty;
        public string IdDVHC { get; set; } = string.Empty;
        public int IdThoiHan { get; set; }
        public int IdPhamViCC { get; set; }
        public int? IdUser { get; set; }
        public int? IdHop { get; set; }
        public DateTime? NgayBatDau { get; set; }
        public DateTime? NgayKetThuc { get; set; }
        public int? SoLuongVB { get; set; }
        public int? SoLuongTo { get; set; }
        public int? SoLuongTrang { get; set; }
        public string GhiChu { get; set; } = string.Empty;
        public List<ThuaDatItem> ThuaDat { get; } = new List<ThuaDatItem>();
        public int? IdTinhTrang { get; set; }
    }

    public class HoSoSua : HoSoInput
    {
        public long IdHoSo { get; set; }
        public string? MaHoSo { get; set; }
        public int? IdKho { get; set; }
        public int? IdKe { get; set; }
        public int? IdNgan { get; set; }
        public int? SoLuongVBTuTinh { get; set; }
        public int? SoLuongTrangTuTinh { get; set; }
    }

    public class HoSoService : DichVuCoSo
    {
        private readonly string _tienTo;
        private readonly string _connectionString;

        public static string ConnStrMacDinh => DbConnectionProvider.ConnectionString;

        public Task<List<DanhMucItem>> TinhTrangHSAsync()
        {
            return DocDanhMucAsync("sp_TinhTrangHS_LayDanhMuc");
        }
        public HoSoService(string tienTo = CauHinh.TienToMaHoSo)
            : this(DbConnectionProvider.ConnectionString, tienTo)
        {
        }

        public HoSoService(string connectionString, string tienTo)
        {
            _connectionString = connectionString;
            _tienTo = tienTo;
        }

        public Task<List<DanhMucItem>> NhomHSAsync()
        {
            return DocDanhMucAsync("sp_LinhVuc_LayDanhSach");
        }

        public Task<List<DanhMucItem>> LoaiHSAsync(int? idNhom)
        {
            if (idNhom == null)
                return DocDanhMucAsync("sp_LoaiHS_LayDanhSach");
            return DocDanhMucAsync("sp_LoaiHS_LayTheoLinhVuc", new SqlParameter("@id", SqlDbType.Int) { Value = idNhom.Value });
        }

        public async Task<List<DanhMucItem>> KhoAsync()
        {
            var ds = new List<DanhMucItem>();
            using (var conn = await MoKetNoiAsync().ConfigureAwait(false))
            using (var cmd = new SqlCommand("sp_Kho_LayDanhSach", conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                await PhamViDonVi.GanThamSoDonViAnToanAsync(cmd, "sp_Kho_LayDanhSach").ConfigureAwait(false);
                using (var rd = await cmd.ExecuteReaderAsync().ConfigureAwait(false))
                {
                    while (await rd.ReadAsync().ConfigureAwait(false))
                    {
                        ds.Add(new DanhMucItem
                        {
                            Id = Convert.ToInt32(rd.GetValue(0)),
                            Ten = Chu(rd, 1) ?? string.Empty
                        });
                    }
                }
            }
            return ds;
        }

        public Task<List<DanhMucItem>> KeAsync(int idKho)
        {
            return DocDanhMucAsync("sp_Ke_LayTheoKho", new SqlParameter("@id", SqlDbType.Int) { Value = idKho });
        }

        public Task<List<DanhMucItem>> NganAsync(int idKe)
        {
            return DocDanhMucAsync("sp_Ngan_LayTheoKe", new SqlParameter("@id", SqlDbType.Int) { Value = idKe });
        }

        public Task<List<DanhMucItem>> HopAsync(int idNgan)
        {
            return DocDanhMucAsync("sp_Hop_LayTheoNgan", new SqlParameter("@id", SqlDbType.Int) { Value = idNgan });
        }

        public Task<List<DanhMucItem>> ThoiHanAsync()
        {
            return DocDanhMucAsync("sp_ThoiHan_LayDanhSach");
        }

        public Task<List<DanhMucItem>> PhamViCungCapAsync()
        {
            return DocDanhMucAsync("sp_PhamViCungCap_LayDanhSach");
        }

        public async Task<DvhcDuLieu> DVHCTatCaAsync()
        {
            const string sql = "sp_DVHC_LayToanBo";

            var kq = new DvhcDuLieu();
            using (var conn = await MoKetNoiAsync())
            using (var cmd = new SqlCommand(sql, conn) { CommandTimeout = 30 })
            {
                cmd.CommandType = CommandType.StoredProcedure;
                using (var rd = await cmd.ExecuteReaderAsync())
                {
                    while (await rd.ReadAsync())
                    {
                        kq.Cu.Add(new DvhcCuItem
                        {
                            Id = NhapLieu.ChuanHoaMotDong(Chu(rd, 0)),
                            MaHuyen = NhapLieu.ChuanHoaMotDong(Chu(rd, 1)),
                            Ten = NhapLieu.ChuanHoaMotDong(Chu(rd, 2))
                        });
                    }

                    await rd.NextResultAsync();
                    while (await rd.ReadAsync())
                    {
                        kq.Moi.Add(new DvhcItem
                        {
                            Id = NhapLieu.ChuanHoaMotDong(Chu(rd, 0)),
                            Ten = NhapLieu.ChuanHoaMotDong(Chu(rd, 1) ?? Chu(rd, 2)),
                            MaHuyen = NhapLieu.ChuanHoaMotDong(Chu(rd, 2))
                        });
                    }

                    await rd.NextResultAsync();
                    while (await rd.ReadAsync())
                    {
                        kq.AnhXa.Add(new AnhXaItem
                        {
                            IdDVHCCu = NhapLieu.ChuanHoaMotDong(Chu(rd, 0)),
                            IdDVHC = NhapLieu.ChuanHoaMotDong(Chu(rd, 1))
                        });
                    }

                    await rd.NextResultAsync();
                    while (await rd.ReadAsync())
                        kq.TinhCu.Add(new TinhItem { Id = NhapLieu.ChuanHoaMotDong(Chu(rd, 0)), Ten = NhapLieu.ChuanHoaMotDong(Chu(rd, 1)) });

                    await rd.NextResultAsync();
                    while (await rd.ReadAsync())
                        kq.HuyenCu.Add(new DvhcCuItem { MaHuyen = NhapLieu.ChuanHoaMotDong(Chu(rd, 0)), Ten = NhapLieu.ChuanHoaMotDong(Chu(rd, 1)), IdTinh = NhapLieu.ChuanHoaMotDong(Chu(rd, 2)) });

                    await rd.NextResultAsync();
                    while (await rd.ReadAsync())
                        kq.TinhMoi.Add(new TinhItem { Id = NhapLieu.ChuanHoaMotDong(Chu(rd, 0)), Ten = NhapLieu.ChuanHoaMotDong(Chu(rd, 1)) });
                }
            }
            return kq;
        }

        public Task<string> LuuAsync(HoSoInput x)
        {
            return ChayGiaoDichAsync<string>(async (conn, tran) =>
            {
                int soHoSo;
                if (!int.TryParse((x.SoHoSo ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out soHoSo))
                    throw new InvalidOperationException("Số hồ sơ phải là số nguyên không âm.");

                string ma;
                long idHS;

                using (var cmd = new SqlCommand("sp_HoSo_Them", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 15
                })

                {
                    cmd.Parameters.Add("@tinhTrang", SqlDbType.Int).Value = Db(x.IdTinhTrang);
                    cmd.Parameters.Add("@tienTo", SqlDbType.VarChar, 20).Value = _tienTo;
                    cmd.Parameters.Add("@soHoSo", SqlDbType.Int).Value = soHoSo;
                    cmd.Parameters.Add("@tenHoSo", SqlDbType.NVarChar, CauHinh.DoDaiToiDaTenHoSo).Value = x.TenHoSo;
                    cmd.Parameters.Add("@loaiHS", SqlDbType.Int).Value = x.IdLoaiHS;
                    cmd.Parameters.Add("@dvhcCu", SqlDbType.VarChar, 5).Value = Db(x.IdDVHCCu);
                    cmd.Parameters.Add("@dvhc", SqlDbType.VarChar, 5).Value = Db(x.IdDVHC);
                    cmd.Parameters.Add("@ngayBD", SqlDbType.Date).Value = Db(x.NgayBatDau);
                    cmd.Parameters.Add("@ngayKT", SqlDbType.Date).Value = Db(x.NgayKetThuc);
                    cmd.Parameters.Add("@hop", SqlDbType.Int).Value = Db(x.IdHop);
                    int? idUser = LayIdUserThaoTac(x.IdUser);
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, -1).Value = Db(x.GhiChu);
                    cmd.Parameters.Add("@user", SqlDbType.Int).Value = Db(idUser);
                    cmd.Parameters.Add("@thoiHan", SqlDbType.Int).Value = x.IdThoiHan;
                    cmd.Parameters.Add("@phamVi", SqlDbType.Int).Value = x.IdPhamViCC;
                    cmd.Parameters.Add("@slVB", SqlDbType.Int).Value = Db(x.SoLuongVB);
                    cmd.Parameters.Add("@slTo", SqlDbType.Int).Value = Db(x.SoLuongTo);
                    cmd.Parameters.Add("@slTrang", SqlDbType.Int).Value = Db(x.SoLuongTrang);

                    using (var rd = await cmd.ExecuteReaderAsync())
                    {
                        if (!await rd.ReadAsync())
                            throw new InvalidOperationException("Không nhận được mã hồ sơ từ CSDL.");
                        ma = rd.GetString(0);
                        idHS = rd.GetInt64(1);
                    }
                }

                if (x.ThuaDat != null && x.ThuaDat.Count > 0)
                {
                    using (var cmd = new SqlCommand("sp_ThuaDat_ThemLienKet", conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 15
                    })
                    {
                        cmd.Parameters.Add("@idHS", SqlDbType.BigInt);
                        cmd.Parameters.Add("@dvhcCu", SqlDbType.VarChar, 5);
                        cmd.Parameters.Add("@dvhc", SqlDbType.VarChar, 5);
                        cmd.Parameters.Add("@soTo", SqlDbType.VarChar, 10);
                        cmd.Parameters.Add("@soThua", SqlDbType.VarChar, 10);
                        cmd.Parameters.Add("@dienTich", SqlDbType.VarChar, 50);
                        cmd.Parameters.Add("@loaiDat", SqlDbType.NVarChar, 50);

                        foreach (var t in x.ThuaDat)
                        {
                            string dienTich = t.DienTich.HasValue ? t.DienTich.Value.ToString(CultureInfo.InvariantCulture) : null;

                            cmd.Parameters["@idHS"].Value = idHS;
                            cmd.Parameters["@dvhcCu"].Value = Db(x.IdDVHCCu);
                            cmd.Parameters["@dvhc"].Value = Db(x.IdDVHC);
                            cmd.Parameters["@soTo"].Value = t.SoTo.ToString(CultureInfo.InvariantCulture);
                            cmd.Parameters["@soThua"].Value = t.SoThua.ToString(CultureInfo.InvariantCulture);
                            cmd.Parameters["@dienTich"].Value = Db(dienTich);
                            cmd.Parameters["@loaiDat"].Value = Db(t.LoaiDat);

                            await cmd.ExecuteNonQueryAsync();
                        }
                    }
                }

                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Hồ sơ đất đai", "Thêm mới",
                    "TBLHoSo", ma, $"Tạo hồ sơ số {soHoSo}: {x.TenHoSo}", LayIdUserThaoTac(x.IdUser));

                return ma;
            });
        }

        public async Task<HoSoSua> LayAsync(long idHoSo)
        {
            HoSoSua hs = null;
            using (var conn = await MoKetNoiAsync().ConfigureAwait(false))
            using (var cmd = new SqlCommand("sp_HoSo_LayTheoId", conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = idHoSo;
                await PhamViDonVi.GanThamSoDonViAnToanAsync(cmd, "sp_HoSo_LayTheoId").ConfigureAwait(false);
                using (var rd = await cmd.ExecuteReaderAsync().ConfigureAwait(false))
                {
                    if (await rd.ReadAsync().ConfigureAwait(false))
                    {
                        hs = new HoSoSua
                        {
                            IdHoSo = Convert.ToInt64(rd.GetValue(0)),
                            MaHoSo = Chu(rd, 1),
                            SoHoSo = Chu(rd, 2),
                            TenHoSo = Chu(rd, 3),
                            SoQDGiay = Chu(rd, 4),
                            IdLoaiHS = SoNguyen(rd, 5) ?? 0,
                            IdDVHCCu = Chu(rd, 6),
                            IdDVHC = Chu(rd, 7),
                            IdThoiHan = SoNguyen(rd, 8) ?? 0,
                            IdPhamViCC = SoNguyen(rd, 9) ?? 0,
                            IdHop = SoNguyen(rd, 10),
                            IdNgan = SoNguyen(rd, 11),
                            IdKe = SoNguyen(rd, 12),
                            IdKho = SoNguyen(rd, 13),
                            NgayBatDau = Ngay(rd, 14),
                            NgayKetThuc = Ngay(rd, 15),
                            GhiChu = Chu(rd, 16),
                            SoLuongVB = SoNguyen(rd, 17),
                            SoLuongTo = SoNguyen(rd, 18),
                            SoLuongTrang = SoNguyen(rd, 19),
                            SoLuongVBTuTinh = SoNguyen(rd, 20),
                            SoLuongTrangTuTinh = SoNguyen(rd, 21)
                        };
                    }
                }
            }

            if (hs == null) return null;

            var thua = await DocDanhSachAsync("sp_HoSo_LayThuaDat", cmd => cmd.Parameters.Add("@Id", SqlDbType.BigInt).Value = idHoSo, DocThuaDat);
            hs.ThuaDat.AddRange(thua);
            return hs;
        }

        private static ThuaDatItem DocThuaDat(IDataRecord rd)
        {
            int soTo, soThua;
            decimal dt;
            int.TryParse((Chu(rd, 0) ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out soTo);
            int.TryParse((Chu(rd, 1) ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out soThua);
            bool coDienTich = decimal.TryParse((Chu(rd, 2) ?? "").Trim(),
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out dt);

            return new ThuaDatItem
            {
                SoTo = soTo,
                SoThua = soThua,
                DienTich = coDienTich ? (decimal?)dt : null,
                LoaiDat = Chu(rd, 3)
            };
        }

        public Task CapNhatAsync(HoSoSua x)
        {
            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                int soHoSo;
                if (!int.TryParse((x.SoHoSo ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out soHoSo))
                    throw new InvalidOperationException("Số hồ sơ phải là số nguyên không âm.");

                HoSoSua cu = await DocHoSoCuTrongGiaoDichAsync(conn, tran, x.IdHoSo);

                using (var cmd = new SqlCommand("sp_HoSo_CapNhat", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 15
                })
                {
                    cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = x.IdHoSo;
                    cmd.Parameters.Add("@soHoSo", SqlDbType.Int).Value = soHoSo;
                    cmd.Parameters.Add("@tenHoSo", SqlDbType.NVarChar, CauHinh.DoDaiToiDaTenHoSo).Value = x.TenHoSo;
                    cmd.Parameters.Add("@soQD", SqlDbType.NVarChar, 50).Value = Db(x.SoQDGiay);
                    cmd.Parameters.Add("@loaiHS", SqlDbType.Int).Value = x.IdLoaiHS;
                    cmd.Parameters.Add("@dvhcCu", SqlDbType.VarChar, 5).Value = Db(x.IdDVHCCu);
                    cmd.Parameters.Add("@dvhc", SqlDbType.VarChar, 5).Value = Db(x.IdDVHC);
                    cmd.Parameters.Add("@ngayBD", SqlDbType.Date).Value = Db(x.NgayBatDau);
                    cmd.Parameters.Add("@ngayKT", SqlDbType.Date).Value = Db(x.NgayKetThuc);
                    cmd.Parameters.Add("@hop", SqlDbType.Int).Value = Db(x.IdHop);
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, -1).Value = Db(x.GhiChu);
                    cmd.Parameters.Add("@thoiHan", SqlDbType.Int).Value = x.IdThoiHan;
                    cmd.Parameters.Add("@phamVi", SqlDbType.Int).Value = x.IdPhamViCC;
                    cmd.Parameters.Add("@slVB", SqlDbType.Int).Value = Db(x.SoLuongVB);
                    cmd.Parameters.Add("@slTo", SqlDbType.Int).Value = Db(x.SoLuongTo);
                    cmd.Parameters.Add("@slTrang", SqlDbType.Int).Value = Db(x.SoLuongTrang);
                    cmd.Parameters.Add("@tinhTrang", SqlDbType.Int).Value = Db(x.IdTinhTrang);
                    await cmd.ExecuteNonQueryAsync();
                }

                using (var cmd = new SqlCommand("sp_ThuaDat_XoaLienKet", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 15
                })
                {
                    cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = x.IdHoSo;
                    await cmd.ExecuteNonQueryAsync();
                }

                if (x.ThuaDat.Count > 0)
                {
                    using (var cmd = new SqlCommand("sp_ThuaDat_SuaLienKet", conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 15
                    })
                    {
                        cmd.Parameters.Add("@idHS", SqlDbType.BigInt);
                        cmd.Parameters.Add("@dvhcCu", SqlDbType.VarChar, 5);
                        cmd.Parameters.Add("@dvhc", SqlDbType.VarChar, 5);
                        cmd.Parameters.Add("@soTo", SqlDbType.VarChar, 10);
                        cmd.Parameters.Add("@soThua", SqlDbType.VarChar, 10);
                        cmd.Parameters.Add("@dienTich", SqlDbType.VarChar, 50);
                        cmd.Parameters.Add("@loaiDat", SqlDbType.NVarChar, 50);

                        foreach (var t in x.ThuaDat)
                        {
                            string dienTich = t.DienTich.HasValue ? t.DienTich.Value.ToString(CultureInfo.InvariantCulture) : null;

                            cmd.Parameters["@idHS"].Value = x.IdHoSo;
                            cmd.Parameters["@dvhcCu"].Value = Db(x.IdDVHCCu);
                            cmd.Parameters["@dvhc"].Value = Db(x.IdDVHC);
                            cmd.Parameters["@soTo"].Value = t.SoTo.ToString(CultureInfo.InvariantCulture);
                            cmd.Parameters["@soThua"].Value = t.SoThua.ToString(CultureInfo.InvariantCulture);
                            cmd.Parameters["@dienTich"].Value = Db(dienTich);
                            cmd.Parameters["@loaiDat"].Value = Db(t.LoaiDat);

                            await cmd.ExecuteNonQueryAsync();
                        }
                    }
                }

                string noiDungNhatKy = TaoNoiDungThayDoiHoSo(soHoSo, cu, x);

                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran,
                    "Hồ sơ đất đai",
                    "Cập nhật",
                    "TBLHoSo",
                    x.IdHoSo.ToString(CultureInfo.InvariantCulture),
                    noiDungNhatKy);

                return true;
            });
        }

        private static async Task<HoSoSua> DocHoSoCuTrongGiaoDichAsync(SqlConnection conn, SqlTransaction tran, long idHoSo)
        {
            HoSoSua cu = null;
            using (var cmd = new SqlCommand("sp_HoSo_LayTheoId", conn, tran)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 15
            })
            {
                cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = idHoSo;
                using (var rd = await cmd.ExecuteReaderAsync())
                {
                    if (await rd.ReadAsync())
                    {
                        cu = new HoSoSua
                        {
                            IdHoSo = Convert.ToInt64(rd.GetValue(0)),
                            MaHoSo = Chu(rd, 1),
                            SoHoSo = Chu(rd, 2),
                            TenHoSo = Chu(rd, 3),
                            SoQDGiay = Chu(rd, 4),
                            IdLoaiHS = SoNguyen(rd, 5) ?? 0,
                            IdDVHCCu = Chu(rd, 6),
                            IdDVHC = Chu(rd, 7),
                            IdThoiHan = SoNguyen(rd, 8) ?? 0,
                            IdPhamViCC = SoNguyen(rd, 9) ?? 0,
                            IdHop = SoNguyen(rd, 10),
                            NgayBatDau = Ngay(rd, 14),
                            NgayKetThuc = Ngay(rd, 15),
                            GhiChu = Chu(rd, 16),
                            SoLuongVB = SoNguyen(rd, 17),
                            SoLuongTo = SoNguyen(rd, 18),
                            SoLuongTrang = SoNguyen(rd, 19)
                        };
                    }
                }
            }

            if (cu == null) return null;

            using (var cmd = new SqlCommand("sp_HoSo_LayThuaDat", conn, tran)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 15
            })
            {
                cmd.Parameters.Add("@Id", SqlDbType.BigInt).Value = idHoSo;
                using (var rd = await cmd.ExecuteReaderAsync())
                {
                    while (await rd.ReadAsync())
                        cu.ThuaDat.Add(DocThuaDat(rd));
                }
            }

            return cu;
        }

        private static string TaoNoiDungThayDoiHoSo(int soHoSo, HoSoSua cu, HoSoSua moi)
        {
            string tieuDe = $"Cập nhật HS số {soHoSo}";
            if (cu == null)
                return $"{tieuDe}: {moi.TenHoSo}";

            var ds = new List<string>();
            ThemThayDoiChuoi(ds, "SoHoSo", cu.SoHoSo, soHoSo.ToString(CultureInfo.InvariantCulture));
            ThemThayDoiChuoi(ds, "TenHoSo", cu.TenHoSo, moi.TenHoSo);
            ThemThayDoiChuoi(ds, "SoQD", cu.SoQDGiay, moi.SoQDGiay);
            ThemThayDoiSo(ds, "LoaiHS", cu.IdLoaiHS, moi.IdLoaiHS);
            ThemThayDoiChuoi(ds, "DVHCCu", cu.IdDVHCCu, moi.IdDVHCCu);
            ThemThayDoiChuoi(ds, "DVHC", cu.IdDVHC, moi.IdDVHC);
            ThemThayDoiSo(ds, "ThoiHan", cu.IdThoiHan, moi.IdThoiHan);
            ThemThayDoiSo(ds, "PhamViCC", cu.IdPhamViCC, moi.IdPhamViCC);
            ThemThayDoiSo(ds, "Hop", cu.IdHop, moi.IdHop);
            ThemThayDoiNgay(ds, "NgayBD", cu.NgayBatDau, moi.NgayBatDau);
            ThemThayDoiNgay(ds, "NgayKT", cu.NgayKetThuc, moi.NgayKetThuc);
            ThemThayDoiSo(ds, "SLVB", cu.SoLuongVB, moi.SoLuongVB);
            ThemThayDoiSo(ds, "SLTo", cu.SoLuongTo, moi.SoLuongTo);
            ThemThayDoiSo(ds, "SLTrang", cu.SoLuongTrang, moi.SoLuongTrang);
            ThemThayDoiChuoi(ds, "GhiChu", cu.GhiChu, moi.GhiChu);
            ThemThayDoiChuoi(ds, "ThuaDat", TomTatThuaDat(cu.ThuaDat), TomTatThuaDat(moi.ThuaDat));

            return GhepNoiDungThayDoi(tieuDe, ds);
        }

        private static string TomTatThuaDat(List<ThuaDatItem> ds)
        {
            if (ds == null || ds.Count == 0) return string.Empty;
            return string.Join(", ", ds.Select(t =>
                $"{t.SoTo}/{t.SoThua}" +
                (t.DienTich.HasValue ? "/" + t.DienTich.Value.ToString(CultureInfo.InvariantCulture) : "") +
                (!string.IsNullOrWhiteSpace(t.LoaiDat) ? "/" + t.LoaiDat.Trim() : "")));
        }
    }
}