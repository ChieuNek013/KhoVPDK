#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.Data.SqlClient;
using ComboBox = System.Windows.Controls.ComboBox;

namespace UI
{
    public static class PhamViDonVi
    {
        public const string MaDonViToanTinh = "VPT";
        public const string MaChanKhongCoDonVi = "__NO_";

        private static readonly ConcurrentDictionary<string, bool> _cacheThamSoSp =
            new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public static string IdDonViHienTai => (PhienDangNhap.IdDonVi ?? string.Empty).Trim();

        public static bool LaDonViToanTinh(string? idDonVi)
        {
            return string.Equals((idDonVi ?? string.Empty).Trim(), MaDonViToanTinh, StringComparison.OrdinalIgnoreCase);
        }

        public static bool CoToanQuyenDonVi => PhanQuyen.LaAdmin || LaDonViToanTinh(IdDonViHienTai);

        public static bool CoToanQuyenDonViCho(bool laAdmin, string? idDonViNguoiDung)
        {
            return laAdmin || LaDonViToanTinh(idDonViNguoiDung);
        }

        public static string? LayIdDonViLoc(string? donViChon = null)
        {
            return TinhIdDonViLoc(CoToanQuyenDonVi, IdDonViHienTai, donViChon);
        }

        public static string? TinhIdDonViLoc(bool toanQuyen, string? idDonViNguoiDung, string? donViChon = null)
        {
            if (toanQuyen)
                return string.IsNullOrWhiteSpace(donViChon) ? null : donViChon.Trim();

            string dv = (idDonViNguoiDung ?? string.Empty).Trim();
            return dv.Length > 0 ? dv : MaChanKhongCoDonVi;
        }

        public static string TaoKhoaCache(string? donViChon = null)
        {
            return LayIdDonViLoc(donViChon) ?? "__ALL__";
        }

        public static bool DuocTruyCapDonVi(string? idDonViDuLieu)
        {
            if (CoToanQuyenDonVi) return true;
            string dvUser = IdDonViHienTai;
            string dvData = (idDonViDuLieu ?? string.Empty).Trim();
            return dvUser.Length > 0 && string.Equals(dvUser, dvData, StringComparison.OrdinalIgnoreCase);
        }

        public static SqlParameter TaoThamSoDonVi(string tenThamSo = "@IdDonVi", string? donViChon = null)
        {
            string? dv = LayIdDonViLoc(donViChon);
            return new SqlParameter(tenThamSo, SqlDbType.VarChar, 10)
            {
                Value = dv == null ? (object)DBNull.Value : dv
            };
        }

        public static void GanThamSoDonVi(SqlCommand cmd, string tenThamSo = "@IdDonVi", string? donViChon = null)
        {
            cmd.Parameters.Add(TaoThamSoDonVi(tenThamSo, donViChon));
        }

        public static async Task<bool> SpCoThamSoAsync(
            SqlConnection conn,
            SqlTransaction? tran,
            string tenSp,
            string tenThamSo = "@IdDonVi",
            CancellationToken ct = default)
        {
            string spSach = tenSp.Trim();
            string key = spSach + "|" + tenThamSo.Trim();
            if (_cacheThamSoSp.TryGetValue(key, out bool daCo) && daCo)
                return true;

            try
            {
                string doiTuong = spSach.Contains('.') ? spSach : "dbo." + spSach;
                const string sql = "SELECT 1 FROM sys.parameters WHERE object_id = OBJECT_ID(@sp) AND name = @p";
                using (var cmd = new SqlCommand(sql, conn, tran) { CommandTimeout = 15 })
                {
                    cmd.Parameters.Add("@sp", SqlDbType.NVarChar, 256).Value = doiTuong;
                    cmd.Parameters.Add("@p", SqlDbType.NVarChar, 128).Value = tenThamSo.Trim();
                    object? kq = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    bool co = kq != null && kq != DBNull.Value;
                    if (co) _cacheThamSoSp[key] = true;
                    return co;
                }
            }
            catch
            {
                return false;
            }
        }

        public static async Task GanThamSoDonViAnToanAsync(
            SqlCommand cmd,
            string tenSp,
            string tenThamSo = "@IdDonVi",
            string? donViChon = null,
            CancellationToken ct = default)
        {
            if (cmd.Connection == null) return;
            if (await SpCoThamSoAsync(cmd.Connection, cmd.Transaction, tenSp, tenThamSo, ct).ConfigureAwait(false))
                GanThamSoDonVi(cmd, tenThamSo, donViChon);
        }

        public static List<DonViItem> LocDanhSachDonVi(IEnumerable<DonViItem> nguon, bool themMucTatCa, string tieuDeTatCa = "-- Tất cả đơn vị --")
        {
            var ds = new List<DonViItem>();
            if (CoToanQuyenDonVi)
            {
                if (themMucTatCa)
                    ds.Add(new DonViItem { Id = string.Empty, Ten = tieuDeTatCa });
                if (nguon != null) ds.AddRange(nguon);
                return ds;
            }

            string dvUser = IdDonViHienTai;
            if (nguon != null && dvUser.Length > 0)
            {
                DonViItem? khop = nguon.FirstOrDefault(x =>
                    string.Equals((x.Id ?? string.Empty).Trim(), dvUser, StringComparison.OrdinalIgnoreCase));
                if (khop != null) ds.Add(khop);
                else ds.Add(new DonViItem { Id = dvUser, Ten = dvUser });
            }
            return ds;
        }

        public static void ApDungComboBoxDonVi(
            ComboBox cbo,
            IEnumerable<DonViItem> nguon,
            bool themMucTatCa,
            string tieuDeTatCa = "-- Tất cả đơn vị --",
            string? idChonMacDinh = null)
        {
            List<DonViItem> ds = LocDanhSachDonVi(nguon, themMucTatCa, tieuDeTatCa);
            cbo.ItemsSource = ds;

            if (!CoToanQuyenDonVi)
            {
                cbo.SelectedIndex = ds.Count > 0 ? 0 : -1;
                cbo.IsEnabled = false;
                return;
            }

            cbo.IsEnabled = true;
            if (!string.IsNullOrWhiteSpace(idChonMacDinh))
            {
                int idx = ds.FindIndex(x =>
                    string.Equals((x.Id ?? string.Empty).Trim(), idChonMacDinh.Trim(), StringComparison.OrdinalIgnoreCase));
                cbo.SelectedIndex = idx >= 0 ? idx : (ds.Count > 0 ? 0 : -1);
            }
            else
            {
                cbo.SelectedIndex = ds.Count > 0 ? 0 : -1;
            }
        }

        public static void XoaCacheKhiDoiPhien()
        {
            TraCuuHoSoService.XoaCacheLocNhanh();
            TraCuuBanDoService.XoaCacheLocNhanh();
        }
    }
}
