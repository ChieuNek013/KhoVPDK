using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace UI
{
    public static class MuonTraDAL
    {
        public const int TatCa = 0;
        public const int DangMuon = 1;
        public const int DaLuuKho = 2;

        public static async Task LuuPhieuAsync(
            ThongTinPhieuMuon phieu,
            List<string> dsMaHoSo,
            CancellationToken ct = default)
        {
            if (phieu == null) throw new ArgumentNullException(nameof(phieu));
            List<string> dsHopLe = (dsMaHoSo ?? new List<string>())
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Select(m => m.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(m => m, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (dsHopLe.Count == 0)
                throw new InvalidOperationException("Chưa có hồ sơ hợp lệ nào được chọn để mượn.");

            string maDangXuLy = string.Empty;
            using (SqlConnection conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);
                int idUser = await LayIdUserAsync(conn, ct).ConfigureAwait(false);

                using (SqlTransaction tran = conn.BeginTransaction())
                {
                    try
                    {
                        foreach (string maHoSo in dsHopLe)
                        {
                            maDangXuLy = maHoSo;
                            using (SqlCommand cmd = new SqlCommand("dbo.sp_MuonTra_Them", conn, tran))
                            {
                                cmd.CommandType = CommandType.StoredProcedure;
                                cmd.CommandTimeout = 30;
                                cmd.Parameters.AddWithValue("@maHoSo", maHoSo);
                                cmd.Parameters.AddWithValue("@user", idUser);
                                cmd.Parameters.AddWithValue("@nguoiMuon", phieu.NguoiMuon.Trim());
                                cmd.Parameters.AddWithValue("@diaChi", LayText(phieu.DiaChi));
                                cmd.Parameters.AddWithValue("@dienThoai", LayText(phieu.DienThoai));
                                cmd.Parameters.AddWithValue("@soPhieu", LayText(phieu.SoPhieu));
                                cmd.Parameters.AddWithValue("@noiDung", LayText(phieu.NoiDung));
                                cmd.Parameters.AddWithValue("@mucDich", LayText(phieu.MucDich));
                                cmd.Parameters.AddWithValue("@phuongThuc", LayText(phieu.PhuongThuc));
                                cmd.Parameters.AddWithValue("@ngayMuon", phieu.NgayMuon);
                                cmd.Parameters.AddWithValue("@ghiChu", LayText(phieu.GhiChu));
                                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                            }
                        }

                        await GhiNhatKyAsync(conn, tran, idUser, "Mượn trả", "Lập phiếu mượn", "TBLMuonTra",
                            string.Join(",", dsHopLe),
                            $"Lập phiếu mượn {dsHopLe.Count} hồ sơ cho '{phieu.NguoiMuon.Trim()}'",
                            ct).ConfigureAwait(false);

                        await tran.CommitAsync(ct).ConfigureAwait(false);
                    }
                    catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
                    {
                        try { await tran.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
                        AppLogger.LogWarning($"Xung đột mượn trùng hồ sơ '{maDangXuLy}' (SQL {ex.Number}): {ex.Message}");
                        throw new InvalidOperationException(
                            $"Hồ sơ {maDangXuLy} vừa được cán bộ khác lập phiếu mượn cùng lúc, chưa trả. Toàn bộ phiếu chưa được lưu, vui lòng kiểm tra lại danh sách.",
                            ex);
                    }
                    catch (SqlException ex) when (ex.Number == 1205)
                    {
                        try { await tran.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
                        AppLogger.LogWarning($"Deadlock khi lập phiếu mượn hồ sơ '{maDangXuLy}': {ex.Message}");
                        throw new InvalidOperationException(
                            "Hệ thống đang bận do có nhiều cán bộ cùng thao tác trên cùng hồ sơ. Vui lòng bấm Lưu phiếu lại.",
                            ex);
                    }
                    catch
                    {
                        try { await tran.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
                        throw;
                    }
                }
            }
        }

        public static async Task<List<MuonTraItem>> LayDanhSachAsync(
            string tuKhoa,
            int trangThai,
            CancellationToken ct = default)
        {
            List<MuonTraItem> ds = new List<MuonTraItem>();

            try
            {
                using (SqlConnection conn = DbConnectionProvider.GetConnection())
                using (SqlCommand cmd = new SqlCommand("dbo.sp_MuonTra_LayDanhSach", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@tuKhoa", LayText(tuKhoa));
                    cmd.Parameters.AddWithValue("@trangThai", trangThai);
                    await conn.OpenAsync(ct).ConfigureAwait(false);

                    using (SqlDataReader rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        int stt = 1;
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            MuonTraItem item = new MuonTraItem
                            {
                                Stt = stt,
                                IdMuonTra = Convert.ToInt32(rd["ID_MuonTra"]),
                                MaHoSo = DocChuoi(rd, "MaHoSo"),
                                SoHoSo = DocChuoi(rd, "SoHoSo"),
                                TenHoSo = DocChuoi(rd, "TenHoSo"),
                                LoaiHoSo = DocChuoi(rd, "LoaiHoSo"),
                                NhomHoSo = DocChuoi(rd, "NhomHoSo"),
                                SoPhieu = DocChuoi(rd, "SoPhieuYeuCau"),
                                NguoiMuon = DocChuoi(rd, "NguoiMuon"),
                                DienThoai = DocChuoi(rd, "DienThoai"),
                                NgayMuon = DocNgay(rd, "NgayMuon"),
                                NguoiTra = DocChuoi(rd, "NguoiTra"),
                                DienThoaiTra = DocChuoi(rd, "DienThoaiTra"),
                                NgayTra = DocNgay(rd, "NgayTra"),
                                MaTrangThai = Convert.ToInt32(rd["MaTrangThai"]),
                                TrangThai = DocChuoi(rd, "TrangThai"),
                                Kho = DocChuoi(rd, "Kho"),
                                Ngan = DocChuoi(rd, "Ngan"),
                                Ke = DocChuoi(rd, "Ke"),
                                GhiChu = DocChuoi(rd, "GhiChu")
                            };
                            ds.Add(item);
                            stt++;
                        }
                    }
                }
            }
            catch (Exception ex) when (DichVuCoSo.LaLoiHuy(ex, ct))
            {
                throw new OperationCanceledException("Truy vấn đã bị hủy.", ex, ct);
            }

            return ds;
        }

        public static async Task<(int SoDangMuon, int SoDaTraThangNay)> LayThongKeAsync(CancellationToken ct = default)
        {
            using (SqlConnection conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);
                try
                {
                    using (SqlCommand cmd = new SqlCommand("dbo.sp_MuonTra_ThongKe", conn)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    using (SqlDataReader rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        if (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            return (
                                rd.IsDBNull(0) ? 0 : rd.GetInt32(0),
                                rd.IsDBNull(1) ? 0 : rd.GetInt32(1)
                            );
                        }
                        return (0, 0);
                    }
                }
                catch (SqlException ex) when (ex.Number == 2812)
                {
                    const string sqlFallback = @"
                        DECLARE @dauThang DATETIME = DATEADD(MONTH, DATEDIFF(MONTH, 0, GETDATE()), 0);
                        DECLARE @thangSau DATETIME = DATEADD(MONTH, 1, @dauThang);
                        SELECT
                            ISNULL(SUM(CASE
                                WHEN NgayMuon IS NOT NULL AND LTRIM(RTRIM(ISNULL(NguoiMuon, N''))) <> N''
                                     AND (NgayTra IS NULL OR LTRIM(RTRIM(ISNULL(NguoiTra, N''))) = N'')
                                THEN 1 ELSE 0 END), 0),
                            ISNULL(SUM(CASE
                                WHEN NgayMuon IS NOT NULL AND LTRIM(RTRIM(ISNULL(NguoiMuon, N''))) <> N''
                                     AND NgayTra >= @dauThang AND NgayTra < @thangSau
                                     AND LTRIM(RTRIM(ISNULL(NguoiTra, N''))) <> N''
                                THEN 1 ELSE 0 END), 0)
                        FROM dbo.TBLMuonTra
                        WHERE IsDelete = 0;";

                    using (SqlCommand cmd = new SqlCommand(sqlFallback, conn) { CommandTimeout = 30 })
                    using (SqlDataReader rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        if (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            return (
                                rd.IsDBNull(0) ? 0 : rd.GetInt32(0),
                                rd.IsDBNull(1) ? 0 : rd.GetInt32(1)
                            );
                        }
                        return (0, 0);
                    }
                }
            }
        }

        public static async Task TraHoSoAsync(
            int idMuonTra,
            string nguoiTra,
            string dienThoaiTra,
            DateTime ngayTra,
            string? ghiChuTra = null,
            CancellationToken ct = default)
        {
            await TraNhieuHoSoAsync(new List<int> { idMuonTra }, nguoiTra, dienThoaiTra, ngayTra, ghiChuTra, ct)
                .ConfigureAwait(false);
        }

        internal static async Task TraNhieuHoSoAsync(
            List<int> dsId,
            string nguoiTra,
            string dienThoai,
            DateTime ngayTra,
            string? ghiChuTra = null,
            CancellationToken ct = default)
        {
            List<int> dsHopLe = (dsId ?? new List<int>())
                .Where(id => id > 0)
                .Distinct()
                .OrderBy(id => id)
                .ToList();

            if (dsHopLe.Count == 0)
                throw new InvalidOperationException("Chưa có phiếu mượn hợp lệ nào để xác nhận trả.");

            using (SqlConnection conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);
                int idUser = await LayIdUserAsync(conn, ct).ConfigureAwait(false);
                using (SqlTransaction tran = conn.BeginTransaction())
                {
                    try
                    {
                        foreach (int id in dsHopLe)
                        {
                            await GoiSpTraHoSoAsync(conn, tran, id, nguoiTra, dienThoai, ngayTra, ghiChuTra, ct)
                                .ConfigureAwait(false);
                        }

                        string noiDungLog = dsHopLe.Count == 1
                            ? $"Nhận trả hồ sơ phiếu #{dsHopLe[0]} từ '{nguoiTra.Trim()}'"
                            : $"Nhận trả {dsHopLe.Count} hồ sơ từ '{nguoiTra.Trim()}'";

                        await GhiNhatKyAsync(conn, tran, idUser, "Mượn trả", "Trả hồ sơ", "TBLMuonTra",
                            string.Join(",", dsHopLe), noiDungLog, ct).ConfigureAwait(false);

                        await tran.CommitAsync(ct).ConfigureAwait(false);
                    }
                    catch (SqlException ex) when (ex.Number == 1205)
                    {
                        try { await tran.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
                        AppLogger.LogWarning($"Deadlock khi xác nhận trả hồ sơ: {ex.Message}");
                        throw new InvalidOperationException(
                            "Hệ thống đang bận do có nhiều cán bộ cùng thao tác trả hồ sơ. Vui lòng bấm Lưu phiếu lại.",
                            ex);
                    }
                    catch
                    {
                        try { await tran.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
                        throw;
                    }
                }
            }
        }

        private static async Task GoiSpTraHoSoAsync(
            SqlConnection conn,
            SqlTransaction tran,
            int idMuonTra,
            string nguoiTra,
            string dienThoai,
            DateTime ngayTra,
            string? ghiChuTra,
            CancellationToken ct)
        {
            bool coGhiChu = !string.IsNullOrWhiteSpace(ghiChuTra);
            try
            {
                using (SqlCommand cmd = new SqlCommand("dbo.sp_MuonTra_TraHoSo", conn, tran))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 30;
                    cmd.Parameters.AddWithValue("@id", idMuonTra);
                    cmd.Parameters.AddWithValue("@nguoiTra", nguoiTra.Trim());
                    cmd.Parameters.AddWithValue("@dienThoaiTra", LayText(dienThoai));
                    cmd.Parameters.AddWithValue("@ngayTra", ngayTra);
                    if (coGhiChu)
                        cmd.Parameters.AddWithValue("@ghiChuTra", LayText(ghiChuTra!));
                    await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                }
            }
            catch (SqlException ex) when (coGhiChu && ex.Number == 8144)
            {
                AppLogger.LogWarning("sp_MuonTra_TraHoSo trên CSDL chưa có tham số @ghiChuTra; gọi lại chế độ tương thích ngược.");
                using (SqlCommand cmd = new SqlCommand("dbo.sp_MuonTra_TraHoSo", conn, tran))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 30;
                    cmd.Parameters.AddWithValue("@id", idMuonTra);
                    cmd.Parameters.AddWithValue("@nguoiTra", nguoiTra.Trim());
                    cmd.Parameters.AddWithValue("@dienThoaiTra", LayText(dienThoai));
                    cmd.Parameters.AddWithValue("@ngayTra", ngayTra);
                    await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                }
            }
        }

        private static async Task<int> LayIdUserAsync(SqlConnection conn, CancellationToken ct)
        {
            if (PhienDangNhap.IdUser.HasValue && PhienDangNhap.IdUser.Value > 0)
            {
                return PhienDangNhap.IdUser.Value;
            }

            using (SqlCommand cmd = new SqlCommand("dbo.sp_NguoiDung_LayMacDinh", conn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                object ketQua = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                if (ketQua == null || ketQua == DBNull.Value)
                {
                    return 0;
                }
                return Convert.ToInt32(ketQua);
            }
        }

        private static async Task GhiNhatKyAsync(
            SqlConnection conn, SqlTransaction tran, int idUser,
            string chucNang, string hanhDong, string doiTuong, string maDoiTuong, string noiDung,
            CancellationToken ct)
        {
            var phien = PhienDangNhap.HienTai;
            using (SqlCommand cmd = new SqlCommand("dbo.sp_NhatKyHeThong_Ghi", conn, tran))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = idUser > 0 ? (object)idUser : DBNull.Value;
                cmd.Parameters.Add("@userName", SqlDbType.VarChar, 50).Value = (object)phien?.UserName ?? DBNull.Value;
                cmd.Parameters.Add("@idDonVi", SqlDbType.VarChar, 5).Value = (object)phien?.IdDonVi ?? DBNull.Value;
                cmd.Parameters.Add("@tenMay", SqlDbType.NVarChar, 100).Value = Environment.MachineName;
                cmd.Parameters.Add("@chucNang", SqlDbType.NVarChar, 100).Value = chucNang;
                cmd.Parameters.Add("@hanhDong", SqlDbType.NVarChar, 50).Value = hanhDong;
                cmd.Parameters.Add("@doiTuong", SqlDbType.NVarChar, 100).Value = doiTuong;
                cmd.Parameters.Add("@maDoiTuong", SqlDbType.NVarChar, 100).Value = maDoiTuong;
                cmd.Parameters.Add("@noiDung", SqlDbType.NVarChar, 1000).Value = noiDung;
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        private static object LayText(string s)
        {
            if (s == null || s.Trim() == "")
            {
                return DBNull.Value;
            }
            return s.Trim();
        }

        private static string DocChuoi(SqlDataReader rd, string tenCot)
        {
            object giaTri = rd[tenCot];

            if (giaTri == DBNull.Value)
            {
                return string.Empty;
            }

            return giaTri.ToString() ?? string.Empty;
        }

        private static DateTime? DocNgay(SqlDataReader rd, string tenCot)
        {
            object giaTri = rd[tenCot];
            if (giaTri == DBNull.Value)
            {
                return null;
            }
            return Convert.ToDateTime(giaTri);
        }
    }

    public class ThongTinPhieuMuon
    {
        public string NguoiMuon { get; set; } = string.Empty;
        public string DienThoai { get; set; } = string.Empty;
        public string DiaChi { get; set; } = string.Empty;
        public string SoPhieu { get; set; } = string.Empty;
        public DateTime NgayMuon { get; set; } = DateTime.Today;
        public string PhuongThuc { get; set; } = string.Empty;
        public string NoiDung { get; set; } = string.Empty;
        public string MucDich { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;
    }

    public class MuonTraItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private bool _isSelected;
        public int Stt { get; set; }
        public int IdMuonTra { get; set; }
        public string MaHoSo { get; set; } = string.Empty;
        public string SoHoSo { get; set; } = string.Empty;
        public string TenHoSo { get; set; } = string.Empty;
        public string LoaiHoSo { get; set; } = string.Empty;
        public string NhomHoSo { get; set; } = string.Empty;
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
        public string Xem { get; set; } = "Xem";
        public string SoPhieu { get; set; } = string.Empty;
        public string NguoiMuon { get; set; } = string.Empty;
        public string DienThoai { get; set; } = string.Empty;
        public DateTime? NgayMuon { get; set; }
        public string NguoiTra { get; set; } = string.Empty;
        public string DienThoaiTra { get; set; } = string.Empty;
        public DateTime? NgayTra { get; set; }
        public int MaTrangThai { get; set; }
        public string TrangThai { get; set; } = string.Empty;
        public string Kho { get; set; } = string.Empty;
        public string Ngan { get; set; } = string.Empty;
        public string Ke { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;
    }
}
