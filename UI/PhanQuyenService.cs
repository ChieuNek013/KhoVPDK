#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Data.SqlClient;
 

namespace UI
{
    public static class MaQuyen
    {
        public const string ThemMoi = "ThemMoi";
        public const string Sua = "Sua";
        public const string Xoa = "Xoa";
        public const string TimKiem = "TimKiem";
        public const string AddScan = "Addscan";
        public const string Xem = "Xem";
        public const string ThongKe = "ThongKe";
        public const string AdminDonVi = "Admindonvi";
        public const string ThemMoiMucLuc = "Themmoimucluc";
        public const string SuaMucLuc = "Suamucluc";
        public const string XoaMucLuc = "Xoamucluc";
        public const string NhapKhauMucLuc = "Nhapkhaumucluc";
    }

    public static class MaLinhVucQuyen
    {
        public const string DatDai = "DATDAI";
        public const string BanDo = "BANDO";
        public const string ToanQuyen = "TOANQUYEN";
    }

    public sealed class TapQuyenNguoiDung
    {
        public int IdUser { get; set; }
        public bool LaAdmin { get; set; }
        public bool ToanQuyenLinhVuc { get; set; }
        public HashSet<int> NhomQuyenIds { get; } = new HashSet<int>();
        public HashSet<string> TenNhomQuyens { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<int> QuyenIds { get; } = new HashSet<int>();
        public HashSet<string> MaQuyens { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> MaLinhVucs { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<int> LinhVucIds { get; } = new HashSet<int>();
        public HashSet<int> LoaiHoSoIds { get; } = new HashSet<int>();
        public HashSet<string> DonViIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class PhanQuyenService : DichVuCoSo
    {
        private const string SpLayTheoUser = "sp_PhanQuyen_LayTheoUser";

        public async Task<TapQuyenNguoiDung> LayQuyenTheoUserAsync(int idUser, string? userName = null, CancellationToken ct = default)
        {
            var tap = new TapQuyenNguoiDung { IdUser = idUser };

            using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
            using (var cmd = new SqlCommand(SpLayTheoUser, conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = idUser;

                using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    while (await rd.ReadAsync(ct).ConfigureAwait(false))
                    {
                        if (!rd.IsDBNull(0))
                        {
                            int idNhom = Convert.ToInt32(rd.GetValue(0));
                            tap.NhomQuyenIds.Add(idNhom);
                            if (idNhom == 1) tap.LaAdmin = true;
                        }

                        string tenNhom = Chu(rd, 1) ?? string.Empty;
                        if (tenNhom.Length > 0)
                        {
                            tap.TenNhomQuyens.Add(tenNhom);
                            if (string.Equals(tenNhom, "ADMIN", StringComparison.OrdinalIgnoreCase))
                                tap.LaAdmin = true;
                        }
                    }

                    if (await rd.NextResultAsync(ct).ConfigureAwait(false))
                    {
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            if (!rd.IsDBNull(0))
                                tap.QuyenIds.Add(Convert.ToInt32(rd.GetValue(0)));

                            string tenGon = Chu(rd, 1) ?? string.Empty;
                            if (tenGon.Length > 0)
                                tap.MaQuyens.Add(tenGon);
                        }
                    }

                    if (await rd.NextResultAsync(ct).ConfigureAwait(false))
                    {
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            string tenGonLV = Chu(rd, 1) ?? string.Empty;
                            string maLV = Chu(rd, 2) ?? string.Empty;

                            if (maLV.Length > 0) tap.MaLinhVucs.Add(maLV);
                            if (tenGonLV.Length > 0) tap.MaLinhVucs.Add(tenGonLV);

                            if (string.Equals(maLV, MaLinhVucQuyen.ToanQuyen, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(tenGonLV, MaLinhVucQuyen.ToanQuyen, StringComparison.OrdinalIgnoreCase))
                            {
                                tap.ToanQuyenLinhVuc = true;
                            }
                        }
                    }

                    if (await rd.NextResultAsync(ct).ConfigureAwait(false))
                    {
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            if (!rd.IsDBNull(0))
                                tap.LinhVucIds.Add(Convert.ToInt32(rd.GetValue(0)));
                            if (!rd.IsDBNull(1))
                                tap.LoaiHoSoIds.Add(Convert.ToInt32(rd.GetValue(1)));

                            string idDonVi = Chu(rd, 2) ?? string.Empty;
                            if (idDonVi.Length > 0)
                                tap.DonViIds.Add(idDonVi);

                            string lvPq = Chu(rd, 3) ?? string.Empty;
                            if (lvPq.Length > 0)
                                tap.MaLinhVucs.Add(lvPq);
                        }
                    }
                }
            }

            if (!tap.LaAdmin &&
                tap.NhomQuyenIds.Count == 0 &&
                tap.QuyenIds.Count == 0 &&
                string.Equals((userName ?? string.Empty).Trim(), "admin", StringComparison.OrdinalIgnoreCase))
            {
                tap.LaAdmin = true;
            }

            if (tap.LaAdmin)
                tap.ToanQuyenLinhVuc = true;

            return tap;
        }
    }

    public static class PhanQuyen
    {
        private static readonly object _khoa = new object();
        private static TapQuyenNguoiDung? _hienTai;

        public static TapQuyenNguoiDung? HienTai
        {
            get { lock (_khoa) return _hienTai; }
        }

        public static bool DaNap => HienTai != null;
        public static bool LaAdmin => HienTai?.LaAdmin == true;

        public static void DatQuyen(TapQuyenNguoiDung tapQuyen)
        {
            if (tapQuyen == null) throw new ArgumentNullException(nameof(tapQuyen));
            lock (_khoa) _hienTai = tapQuyen;
        }

        public static void XoaQuyen()
        {
            lock (_khoa) _hienTai = null;
        }

        public static async Task<TapQuyenNguoiDung> NapQuyenAsync(int idUser, string? userName = null, CancellationToken ct = default)
        {
            var svc = new PhanQuyenService();
            TapQuyenNguoiDung tap = await svc.LayQuyenTheoUserAsync(idUser, userName, ct).ConfigureAwait(false);
            DatQuyen(tap);
            return tap;
        }

        public static bool CoQuyen(string maQuyen)
        {
            var tap = HienTai;
            if (tap == null || string.IsNullOrWhiteSpace(maQuyen)) return false;
            if (tap.LaAdmin) return true;
            return tap.MaQuyens.Contains(maQuyen.Trim());
        }

        public static bool CoQuyen(int idQuyen)
        {
            var tap = HienTai;
            if (tap == null || idQuyen <= 0) return false;
            if (tap.LaAdmin) return true;
            return tap.QuyenIds.Contains(idQuyen);
        }

        public static bool CoBatKyQuyen(params string[] maQuyens)
        {
            if (maQuyens == null || maQuyens.Length == 0) return false;
            if (LaAdmin) return true;
            for (int i = 0; i < maQuyens.Length; i++)
            {
                if (CoQuyen(maQuyens[i])) return true;
            }
            return false;
        }

        public static bool CoTatCaQuyen(params string[] maQuyens)
        {
            if (maQuyens == null || maQuyens.Length == 0) return false;
            if (LaAdmin) return true;
            for (int i = 0; i < maQuyens.Length; i++)
            {
                if (!CoQuyen(maQuyens[i])) return false;
            }
            return true;
        }

        public static bool CoQuyenLinhVuc(string maLinhVuc)
        {
            var tap = HienTai;
            if (tap == null || string.IsNullOrWhiteSpace(maLinhVuc)) return false;
            if (tap.LaAdmin || tap.ToanQuyenLinhVuc) return true;
            if (tap.MaLinhVucs.Count == 0) return true;
            return tap.MaLinhVucs.Contains(maLinhVuc.Trim());
        }

        public static bool CoQuyenLoaiHoSo(int idLoaiHS)
        {
            var tap = HienTai;
            if (tap == null) return false;
            if (tap.LaAdmin || tap.ToanQuyenLinhVuc) return true;
            if (tap.LoaiHoSoIds.Count == 0) return true;
            return tap.LoaiHoSoIds.Contains(idLoaiHS);
        }

        public static bool CoQuyenDonVi(string? idDonVi)
        {
            var tap = HienTai;
            if (tap == null) return false;
            if (tap.LaAdmin) return true;
            if (string.IsNullOrWhiteSpace(idDonVi)) return true;

            string ma = idDonVi.Trim();
            if (tap.DonViIds.Count > 0)
                return tap.DonViIds.Contains(ma);

            string donViPhien = PhienDangNhap.IdDonVi;
            return string.IsNullOrWhiteSpace(donViPhien) ||
                   string.Equals(donViPhien.Trim(), ma, StringComparison.OrdinalIgnoreCase);
        }

        public static bool YeuCauQuyen(string maQuyen, string? tenThaoTac = null, System.Windows.Window? chu = null)
        {
            if (CoQuyen(maQuyen)) return true;
            string moTa = string.IsNullOrWhiteSpace(tenThaoTac)
                ? "Bạn không có quyền thực hiện chức năng này."
                : $"Bạn không có quyền {tenThaoTac}.";
            ThongBao.CanhBao(moTa, "Không có quyền truy cập", chu);
            return false;
        }

        public static bool YeuCauBatKyQuyen(string? tenThaoTac, System.Windows.Window? chu, params string[] maQuyens)
        {
            if (CoBatKyQuyen(maQuyens)) return true;
            string moTa = string.IsNullOrWhiteSpace(tenThaoTac)
                ? "Bạn không có quyền thực hiện chức năng này."
                : $"Bạn không có quyền {tenThaoTac}.";
            ThongBao.CanhBao(moTa, "Không có quyền truy cập", chu);
            return false;
        }

        public static bool YeuCauQuyenLinhVuc(string maLinhVuc, string? tenThaoTac = null, System.Windows.Window? chu = null)
        {
            if (CoQuyenLinhVuc(maLinhVuc)) return true;
            string moTa = string.IsNullOrWhiteSpace(tenThaoTac)
                ? "Bạn không có quyền truy cập lĩnh vực này."
                : $"Bạn không có quyền {tenThaoTac}.";
            ThongBao.CanhBao(moTa, "Không có quyền truy cập", chu);
            return false;
        }

        public static void BatBuocCoQuyen(string maQuyen, string? tenThaoTac = null)
        {
            if (CoQuyen(maQuyen)) return;
            string moTa = string.IsNullOrWhiteSpace(tenThaoTac)
                ? "Tài khoản không có quyền thực hiện thao tác này."
                : $"Tài khoản không có quyền {tenThaoTac}.";
            throw new UnauthorizedAccessException(moTa);
        }

        public static bool YeuCauAdmin(string? tenThaoTac = null, System.Windows.Window? chu = null)
        {
            if (LaAdmin) return true;
            string moTa = string.IsNullOrWhiteSpace(tenThaoTac)
                ? "Chỉ tài khoản quản trị (ADMIN) mới được phép truy cập chức năng này."
                : $"Chỉ tài khoản quản trị (ADMIN) mới được phép {tenThaoTac}.";
            ThongBao.CanhBao(moTa, "Không có quyền truy cập", chu);
            return false;
        }

        public static void BatBuocLaAdmin(string? tenThaoTac = null)
        {
            if (LaAdmin) return;
            string moTa = string.IsNullOrWhiteSpace(tenThaoTac)
                ? "Chỉ tài khoản quản trị (ADMIN) mới được phép thực hiện thao tác này."
                : $"Chỉ tài khoản quản trị (ADMIN) mới được phép {tenThaoTac}.";
            throw new UnauthorizedAccessException(moTa);
        }

        public static void ApDungNutAdmin(System.Windows.UIElement? control, bool anKhiKhongPhaiAdmin = false)
        {
            if (control == null) return;
            if (anKhiKhongPhaiAdmin)
                control.Visibility = LaAdmin ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            else
                control.IsEnabled = LaAdmin;
        }

        public static void ApDungNut(System.Windows.UIElement? control, string maQuyen, bool anKhiKhongCoQuyen = false)
        {
            if (control == null) return;
            bool choPhep = CoQuyen(maQuyen);
            if (anKhiKhongCoQuyen)
                control.Visibility = choPhep ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            else
                control.IsEnabled = choPhep;
        }

        public static void ApDungNutTheoLinhVuc(System.Windows.UIElement? control, string maLinhVuc, bool anKhiKhongCoQuyen = false)
        {
            if (control == null) return;
            bool choPhep = CoQuyenLinhVuc(maLinhVuc);
            if (anKhiKhongCoQuyen)
                control.Visibility = choPhep ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            else
                control.IsEnabled = choPhep;
        }
    }
}
