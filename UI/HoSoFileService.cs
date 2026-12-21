using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace UI
{
    public class FileDinhKem
    {
        public int IdFile { get; set; }
        public string Location { get; set; } = string.Empty;
        public string TenGoc { get; set; } = string.Empty;

        public string TenHienThi => string.IsNullOrWhiteSpace(TenGoc)
            ? Path.GetFileName(Location)
            : TenGoc;
    }

    public class HoSoFileService : DichVuCoSo
    {
        public const long DungLuongToiDa = 100L * 1024 * 1024;
        public const long DungLuongToiDaDgn = 200L * 1024 * 1024;
        private const int BufferCopyBytes = 81920;

        private const byte MaKhoA4 = 1;
        private const byte MaKhoA3 = 2;
        private const byte MaKhoA2 = 3;
        private const byte MaKhoA1 = 4;
        private const byte MaKhoA0 = 5;

        private const string FormatPdf = "Application/PDF";
        private const string FormatDgn = "Application/DGN";
        private const string ThuMucMacDinh = "QLKHO_VPDK";
        private static bool? _hoTroGiuFileCu;
        private static bool? _hoTroGiuFileCuBD;

        private static class TenSp
        {
            public const string Them = "sp_HoSoFile_Them";
            public const string Xoa = "sp_HoSoFile_Xoa";
            public const string ThemFileBD = "sp_HoSoFileBD_Them";
            public const string XoaFileBD = "sp_HoSoFileBD_Xoa";
            public const string LayThongTinLuuPdf = "sp_HoSoFile_LayThongTinLuu";
            public const string LayThongTinLuuDgn = "sp_HoSoFileBD_LayThongTinLuu";
            public const string LuuSoLuongKhoGiay = "sp_SoLuongKhoGiay_Luu";
            public const string LaySoLuongKhoGiay = "sp_SoLuongKhoGiay_LayTheoFile";
            public const string LayTheoHoSo = "sp_HoSoFile_LayTheoHoSo";
            public const string LayTheoChiTiet = "sp_HoSoFile_LayTheoChiTiet";
            public const string LayFileBDTheoHoSo = "sp_HoSoFileBD_LayTheoHoSo";
        }

        private sealed class ThongTinLuuPdf
        {
            public string ThuMucDonVi { get; set; } = ThuMucMacDinh;
            public string SoHoSo { get; set; } = string.Empty;
            public DateTime? NgayTao { get; set; }
            public int Stt { get; set; } = 1;
        }

        private sealed class ThongTinLuuDgn
        {
            public string ThuMucDonVi { get; set; } = ThuMucMacDinh;
            public string TapBDSo { get; set; } = string.Empty;
            public DateTime? NgayTao { get; set; }
        }

        public static string DuongDanDayDu(string location)
        {
            if (string.IsNullOrWhiteSpace(location))
                throw new InvalidOperationException("Văn bản này chưa có file đính kèm.");

            string thuMucGoc = CauHinh.ThuMucFileScan;
            if (string.IsNullOrWhiteSpace(thuMucGoc))
                throw new InvalidOperationException("Chưa cấu hình thư mục lưu file scan (CauHinh.ThuMucFileScan).");

            string goc = Path.GetFullPath(thuMucGoc)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string tuongDoi = location.Trim().TrimStart('\\', '/')
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);
            string full = Path.GetFullPath(Path.Combine(goc, tuongDoi));

            if (!full.StartsWith(goc + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Đường dẫn file không hợp lệ.");

            return full;
        }

        private static string LamSachTenDuongDan(string? giaTri, string macDinh)
        {
            if (string.IsNullOrWhiteSpace(giaTri))
                return macDinh;

            char[] kyTuCam = Path.GetInvalidFileNameChars();
            var sb = new System.Text.StringBuilder(giaTri.Length);
            bool vuaThemGach = false;
            foreach (char c in giaTri.Trim())
            {
                bool cam = char.IsWhiteSpace(c) || c == '/' || c == '\\' || Array.IndexOf(kyTuCam, c) >= 0;
                if (cam)
                {
                    if (!vuaThemGach && sb.Length > 0)
                    {
                        sb.Append('_');
                        vuaThemGach = true;
                    }
                }
                else
                {
                    sb.Append(c);
                    vuaThemGach = false;
                }
            }

            string kq = sb.ToString().Trim('_', '.');
            while (kq.Contains(".."))
                kq = kq.Replace("..", "_");

            return string.IsNullOrWhiteSpace(kq) ? macDinh : kq;
        }

        private static string LamSachTenFile(string? tenFile, string duoiBatBuoc, string macDinh)
        {
            string tenKhongDuoi = string.IsNullOrWhiteSpace(tenFile)
                ? string.Empty
                : Path.GetFileNameWithoutExtension(tenFile);
            string sach = LamSachTenDuongDan(tenKhongDuoi, string.Empty);
            if (string.IsNullOrWhiteSpace(sach))
                return macDinh;

            string ketQua = sach + duoiBatBuoc;
            if (ketQua.Length > 255)
            {
                int toiDa = Math.Max(1, 255 - duoiBatBuoc.Length);
                ketQua = sach.Substring(0, Math.Min(sach.Length, toiDa)) + duoiBatBuoc;
            }
            return ketQua;
        }

        private static string ChuanHoaThuMucDonVi(string? thuMuc, string? idDonVi)
        {
            if (!string.IsNullOrWhiteSpace(thuMuc))
                return LamSachTenDuongDan(thuMuc, ThuMucMacDinh);

            string? maDonVi = !string.IsNullOrWhiteSpace(idDonVi) ? idDonVi : PhienDangNhap.IdDonVi;
            if (string.IsNullOrWhiteSpace(maDonVi))
                return ThuMucMacDinh;

            string maSach = LamSachTenDuongDan(maDonVi.Trim().ToUpperInvariant(), string.Empty);
            if (string.IsNullOrWhiteSpace(maSach) || string.Equals(maSach, "VPT", StringComparison.OrdinalIgnoreCase))
                return ThuMucMacDinh;

            return ThuMucMacDinh + maSach;
        }

        private static async Task<ThongTinLuuPdf> LayThongTinLuuPdfAsync(
            int idHoSo,
            int? idChiTiet,
            CancellationToken ct)
        {
            var kq = new ThongTinLuuPdf
            {
                ThuMucDonVi = ChuanHoaThuMucDonVi(null, null),
                SoHoSo = idHoSo.ToString(CultureInfo.InvariantCulture),
                NgayTao = DateTime.Now,
                Stt = 1
            };

            try
            {
                using (var conn = DbConnectionProvider.GetConnection())
                {
                    await conn.OpenAsync(ct).ConfigureAwait(false);
                    using (var cmd = new SqlCommand(TenSp.LayThongTinLuuPdf, conn)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@idHoSo", SqlDbType.Int).Value = idHoSo;
                        cmd.Parameters.Add("@idChiTiet", SqlDbType.Int).Value = idChiTiet.HasValue ? (object)idChiTiet.Value : DBNull.Value;

                        using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                        {
                            if (await rd.ReadAsync(ct).ConfigureAwait(false))
                            {
                                string? idDonVi = rd["IdDonVi"] == DBNull.Value ? null : rd["IdDonVi"].ToString();
                                string? thuMuc = rd["ThuMucChuaFile"] == DBNull.Value ? null : rd["ThuMucChuaFile"].ToString();
                                string? soHoSo = rd["SoHoSo"] == DBNull.Value ? null : rd["SoHoSo"].ToString();
                                DateTime? ngayTao = rd["NgayTao"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(rd["NgayTao"], CultureInfo.InvariantCulture);
                                int stt = rd["Stt"] == DBNull.Value ? 1 : Convert.ToInt32(rd["Stt"], CultureInfo.InvariantCulture);

                                kq.ThuMucDonVi = ChuanHoaThuMucDonVi(thuMuc, idDonVi);
                                kq.SoHoSo = string.IsNullOrWhiteSpace(soHoSo)
                                    ? idHoSo.ToString(CultureInfo.InvariantCulture)
                                    : soHoSo.Trim();
                                kq.NgayTao = ngayTao ?? DateTime.Now;
                                kq.Stt = stt > 0 ? stt : 1;
                            }
                        }
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == 2812)
            {
            }

            return kq;
        }

        private static async Task<ThongTinLuuDgn> LayThongTinLuuDgnAsync(
            int idHoSoBD,
            CancellationToken ct)
        {
            var kq = new ThongTinLuuDgn
            {
                ThuMucDonVi = ChuanHoaThuMucDonVi(null, null),
                TapBDSo = idHoSoBD.ToString(CultureInfo.InvariantCulture),
                NgayTao = DateTime.Now
            };

            try
            {
                using (var conn = DbConnectionProvider.GetConnection())
                {
                    await conn.OpenAsync(ct).ConfigureAwait(false);
                    using (var cmd = new SqlCommand(TenSp.LayThongTinLuuDgn, conn)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@idHoSoBD", SqlDbType.Int).Value = idHoSoBD;

                        using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                        {
                            if (await rd.ReadAsync(ct).ConfigureAwait(false))
                            {
                                string? idDonVi = rd["IdDonVi"] == DBNull.Value ? null : rd["IdDonVi"].ToString();
                                string? thuMuc = rd["ThuMucChuaFile"] == DBNull.Value ? null : rd["ThuMucChuaFile"].ToString();
                                string? tapBDSo = rd["TapBDSo"] == DBNull.Value ? null : rd["TapBDSo"].ToString();
                                DateTime? ngayTao = rd["NgayTao"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(rd["NgayTao"], CultureInfo.InvariantCulture);

                                kq.ThuMucDonVi = ChuanHoaThuMucDonVi(thuMuc, idDonVi);
                                kq.TapBDSo = string.IsNullOrWhiteSpace(tapBDSo)
                                    ? idHoSoBD.ToString(CultureInfo.InvariantCulture)
                                    : tapBDSo.Trim();
                                kq.NgayTao = ngayTao ?? DateTime.Now;
                            }
                        }
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == 2812)
            {
            }

            return kq;
        }

        public static void KiemTraPdf(string duongDan)
        {
            if (string.IsNullOrWhiteSpace(duongDan) || !File.Exists(duongDan))
                throw new FileNotFoundException("Không tìm thấy file đã chọn.");

            if (!string.Equals(Path.GetExtension(duongDan), ".pdf", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Chỉ nhận file PDF (.pdf).");

            var fi = new FileInfo(duongDan);
            if (fi.Length == 0)
                throw new InvalidOperationException("File rỗng.");
            if (fi.Length > DungLuongToiDa)
                throw new InvalidOperationException("File quá lớn (tối đa " + (DungLuongToiDa / 1024 / 1024) + " MB).");

            byte[] dau = new byte[5];
            using (var fs = new FileStream(duongDan, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                int doc = fs.Read(dau, 0, dau.Length);
                if (doc < 5 || dau[0] != '%' || dau[1] != 'P' || dau[2] != 'D' || dau[3] != 'F' || dau[4] != '-')
                    throw new InvalidOperationException("File không phải định dạng PDF hợp lệ.");
            }
        }

        internal sealed class FilePdfTamLuu
        {
            public Guid FileGuid { get; set; }
            public string TenLuu { get; set; } = string.Empty;
            public string TuongDoi { get; set; } = string.Empty;
            public string DuongDanDich { get; set; } = string.Empty;
            public string TenGoc { get; set; } = string.Empty;
            public string Format { get; set; } = FormatPdf;
        }

        internal static async Task<FilePdfTamLuu> SaoChepPdfTamAsync(
            int idHoSo,
            string duongDanNguon,
            CancellationToken cancellationToken = default,
            int? idChiTiet = null)
        {
            if (idHoSo <= 0)
                throw new ArgumentOutOfRangeException(nameof(idHoSo), "Mã hồ sơ không hợp lệ.");

            KiemTraPdf(duongDanNguon);

            ThongTinLuuPdf tt = await LayThongTinLuuPdfAsync(idHoSo, idChiTiet, cancellationToken).ConfigureAwait(false);

            Guid guid = Guid.NewGuid();
            string soHoSoAnToan = LamSachTenDuongDan(tt.SoHoSo, idHoSo.ToString(CultureInfo.InvariantCulture));
            string thangNam = (tt.NgayTao ?? DateTime.Now).ToString("yyyyMM", CultureInfo.InvariantCulture);
            string thuMucHoSo = thangNam + "_" + soHoSoAnToan;
            string dauThoiGian = DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            string tenCoBan = "_" + soHoSoAnToan + "_" + tt.Stt.ToString(CultureInfo.InvariantCulture) + "_" + dauThoiGian;
            string tenLuu = tenCoBan + ".pdf";
            string tuongDoi = "/" + tt.ThuMucDonVi + "/HOSODATDAI/" + thuMucHoSo + "/" + tenLuu;
            string dich = DuongDanDayDu(tuongDoi);

            int demTrung = 1;
            while (File.Exists(dich))
            {
                tenLuu = tenCoBan + "_" + demTrung.ToString(CultureInfo.InvariantCulture) + ".pdf";
                tuongDoi = "/" + tt.ThuMucDonVi + "/HOSODATDAI/" + thuMucHoSo + "/" + tenLuu;
                dich = DuongDanDayDu(tuongDoi);
                demTrung++;
            }

            if (tenLuu.Length > 255)
            {
                tenLuu = guid.ToString("D") + ".pdf";
                tuongDoi = "/" + tt.ThuMucDonVi + "/HOSODATDAI/" + thuMucHoSo + "/" + tenLuu;
                dich = DuongDanDayDu(tuongDoi);
            }

            string tenGoc = Path.GetFileName(duongDanNguon);
            string tenGocCat = tenGoc.Length > 255 ? tenGoc.Substring(0, 255) : tenGoc;

            try
            {
                string? thuMucDich = Path.GetDirectoryName(dich);
                if (!string.IsNullOrWhiteSpace(thuMucDich))
                    Directory.CreateDirectory(thuMucDich);
            }
            catch (Exception ex)
            {
                throw new IOException(
                    "Không tạo được thư mục lưu file: " + CauHinh.ThuMucFileScan +
                    "\nKiểm tra lại cấu hình CauHinh.ThuMucFileScan và quyền ghi.\n" + ex.Message,
                    ex);
            }

            try
            {
                using (var src = new FileStream(duongDanNguon, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, BufferCopyBytes, useAsync: true))
                using (var dst = new FileStream(dich, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferCopyBytes, useAsync: true))
                {
                    await src.CopyToAsync(dst, BufferCopyBytes, cancellationToken).ConfigureAwait(false);
                    await dst.FlushAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            catch
            {
                XoaFileTamAnToan(dich);
                throw;
            }

            return new FilePdfTamLuu
            {
                FileGuid = guid,
                TenLuu = tenLuu,
                TuongDoi = tuongDoi,
                DuongDanDich = dich,
                TenGoc = tenGocCat
            };
        }

        private static async Task<bool> HoTroGiuFileCuAsync(SqlConnection conn, SqlTransaction tran, CancellationToken ct)
        {
            if (_hoTroGiuFileCu == true)
                return true;

            try
            {
                const string sql = "SELECT 1 FROM sys.parameters WHERE object_id = OBJECT_ID(N'dbo.sp_HoSoFile_Them') AND name = N'@giuFileCu'";
                using (var cmd = new SqlCommand(sql, conn, tran) { CommandTimeout = 15 })
                {
                    object? kq = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    bool co = kq != null && kq != DBNull.Value;
                    if (co) _hoTroGiuFileCu = true;
                    return co;
                }
            }
            catch
            {
                return false;
            }
        }

        internal static async Task<FileDinhKem> GhiBanGhiFileTrongGiaoDichAsync(
            SqlConnection conn,
            SqlTransaction tran,
            int idChiTiet,
            int idHoSo,
            FilePdfTamLuu fileTam,
            int idUser,
            AutoSign.KetQuaDemTrangMotFile? ketQuaKhoGiay = null,
            CancellationToken ct = default,
            bool giuFileCu = false)
        {
            bool truyenGiuFileCu = giuFileCu && await HoTroGiuFileCuAsync(conn, tran, ct).ConfigureAwait(false);

            int idFile;
            using (var cmd = new SqlCommand(TenSp.Them, conn, tran)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@fileGuid", SqlDbType.UniqueIdentifier).Value = fileTam.FileGuid;
                cmd.Parameters.Add("@idChiTiet", SqlDbType.Int).Value = idChiTiet;
                cmd.Parameters.Add("@format", SqlDbType.VarChar, 50).Value = FormatPdf;
                cmd.Parameters.Add("@location", SqlDbType.NVarChar, 500).Value = fileTam.TuongDoi;
                cmd.Parameters.Add("@ten", SqlDbType.NVarChar, 255).Value = fileTam.TenLuu;
                cmd.Parameters.Add("@tenGoc", SqlDbType.NVarChar, 255).Value = fileTam.TenGoc;
                cmd.Parameters.Add("@user", SqlDbType.Int).Value = idUser;
                if (truyenGiuFileCu)
                    cmd.Parameters.Add("@giuFileCu", SqlDbType.Bit).Value = true;

                object? kq = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                if (kq == null || kq == DBNull.Value)
                    throw new InvalidOperationException("Không nhận được mã file PDF từ CSDL.");
                idFile = Convert.ToInt32(kq, CultureInfo.InvariantCulture);
            }

            if (ketQuaKhoGiay != null && ketQuaKhoGiay.ThanhCong && idFile > 0)
            {
                await LuuSoLuongKhoGiayTrongGiaoDichAsync(
                    conn, tran, idFile,
                    ketQuaKhoGiay.SoTrangA4,
                    ketQuaKhoGiay.SoTrangA3,
                    ketQuaKhoGiay.SoTrangA2,
                    ketQuaKhoGiay.SoTrangA1,
                    ketQuaKhoGiay.SoTrangA0,
                    idUser,
                    ghiNhatKy: false,
                    ct: ct).ConfigureAwait(false);
            }

            string moTaKhoGiay = (ketQuaKhoGiay != null && ketQuaKhoGiay.ThanhCong)
                ? $" (A4:{ketQuaKhoGiay.SoTrangA4}, A3:{ketQuaKhoGiay.SoTrangA3}, A2:{ketQuaKhoGiay.SoTrangA2}, A1:{ketQuaKhoGiay.SoTrangA1}, A0:{ketQuaKhoGiay.SoTrangA0})"
                : string.Empty;

            await GhiNhatKyTrongGiaoDichAsync(
                conn, tran,
                "Văn bản hồ sơ",
                "Đính kèm file",
                "TBLHoSoFile",
                idFile.ToString(CultureInfo.InvariantCulture),
                $"Đính kèm file '{fileTam.TenGoc}' vào văn bản #{idChiTiet} thuộc HS #{idHoSo}{moTaKhoGiay}",
                idUser).ConfigureAwait(false);

            return new FileDinhKem
            {
                IdFile = idFile,
                Location = fileTam.TuongDoi,
                TenGoc = fileTam.TenGoc
            };
        }

        internal static async Task XoaTrongGiaoDichAsync(
            SqlConnection conn,
            SqlTransaction tran,
            int idFile,
            int idUser,
            CancellationToken ct = default)
        {
            using (var cmd = new SqlCommand(TenSp.Xoa, conn, tran)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@idFile", SqlDbType.Int).Value = idFile;
                cmd.Parameters.Add("@user", SqlDbType.Int).Value = idUser;
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            await GhiNhatKyTrongGiaoDichAsync(
                conn, tran,
                "Văn bản hồ sơ",
                "Gỡ file",
                "TBLHoSoFile",
                idFile.ToString(CultureInfo.InvariantCulture),
                $"Gỡ file đính kèm #{idFile}",
                idUser).ConfigureAwait(false);
        }

        internal static async Task LuuSoLuongKhoGiayTrongGiaoDichAsync(
            SqlConnection conn,
            SqlTransaction tran,
            int idFile,
            int soLuongA4,
            int soLuongA3,
            int soLuongA2,
            int soLuongA1,
            int soLuongA0,
            int? idUser,
            bool ghiNhatKy = true,
            CancellationToken ct = default)
        {
            int slA4 = Math.Max(0, soLuongA4);
            int slA3 = Math.Max(0, soLuongA3);
            int slA2 = Math.Max(0, soLuongA2);
            int slA1 = Math.Max(0, soLuongA1);
            int slA0 = Math.Max(0, soLuongA0);

            bool coSp;
            using (var cmdCheck = new SqlCommand(
                "SELECT CASE WHEN OBJECT_ID(N'dbo.sp_SoLuongKhoGiay_Luu', N'P') IS NOT NULL THEN 1 ELSE 0 END;",
                conn, tran)
            { CommandTimeout = 15 })
            {
                coSp = Convert.ToInt32(await cmdCheck.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) == 1;
            }

            if (coSp)
            {
                using (var cmd = new SqlCommand(TenSp.LuuSoLuongKhoGiay, conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@idFile", SqlDbType.Int).Value = idFile;
                    cmd.Parameters.Add("@slA4", SqlDbType.Int).Value = slA4;
                    cmd.Parameters.Add("@slA3", SqlDbType.Int).Value = slA3;
                    cmd.Parameters.Add("@slA2", SqlDbType.Int).Value = slA2;
                    cmd.Parameters.Add("@slA1", SqlDbType.Int).Value = slA1;
                    cmd.Parameters.Add("@slA0", SqlDbType.Int).Value = slA0;
                    await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                }
            }
            else
            {
                const string sqlUpsert = @"
DELETE FROM dbo.TBLSoLuongKhoGiay WHERE ID_File = @idFile;

INSERT INTO dbo.TBLSoLuongKhoGiay (ID_File, ID_KhoGiay, SoLuongKhoGiay)
SELECT @idFile, V.ID_KhoGiay, V.SoLuong
FROM (VALUES
    (CAST(1 AS TINYINT), @slA4),
    (CAST(2 AS TINYINT), @slA3),
    (CAST(3 AS TINYINT), @slA2),
    (CAST(4 AS TINYINT), @slA1),
    (CAST(5 AS TINYINT), @slA0)
) AS V(ID_KhoGiay, SoLuong)
WHERE V.SoLuong > 0;";

                using (var cmd = new SqlCommand(sqlUpsert, conn, tran) { CommandTimeout = 30 })
                {
                    cmd.Parameters.Add("@idFile", SqlDbType.Int).Value = idFile;
                    cmd.Parameters.Add("@slA4", SqlDbType.Int).Value = slA4;
                    cmd.Parameters.Add("@slA3", SqlDbType.Int).Value = slA3;
                    cmd.Parameters.Add("@slA2", SqlDbType.Int).Value = slA2;
                    cmd.Parameters.Add("@slA1", SqlDbType.Int).Value = slA1;
                    cmd.Parameters.Add("@slA0", SqlDbType.Int).Value = slA0;
                    await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                }
            }

            if (ghiNhatKy)
            {
                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran,
                    "Văn bản hồ sơ",
                    "Lưu số lượng khổ giấy",
                    "TBLSoLuongKhoGiay",
                    idFile.ToString(CultureInfo.InvariantCulture),
                    $"Lưu số lượng khổ giấy (A4: {slA4}, A3: {slA3}, A2: {slA2}, A1: {slA1}, A0: {slA0}) cho file #{idFile}",
                    LayIdUserThaoTac(idUser)).ConfigureAwait(false);
            }
        }

        public Task<FileDinhKem> ThemPdfAsync(
            int idChiTiet,
            int idHoSo,
            string duongDanNguon,
            int? idUser = null,
            CancellationToken cancellationToken = default)
        {
            return ThemPdfKemKhoGiayAsync(idChiTiet, idHoSo, duongDanNguon, null, idUser, cancellationToken);
        }

        public async Task<FileDinhKem> ThemPdfKemKhoGiayAsync(
            int idChiTiet,
            int idHoSo,
            string duongDanNguon,
            AutoSign.KetQuaDemTrangMotFile? ketQuaKhoGiay,
            int? idUser = null,
            CancellationToken cancellationToken = default)
        {
            if (idChiTiet <= 0)
                throw new ArgumentOutOfRangeException(nameof(idChiTiet), "Mã văn bản chi tiết không hợp lệ.");
            if (idHoSo <= 0)
                throw new ArgumentOutOfRangeException(nameof(idHoSo), "Mã hồ sơ không hợp lệ.");

            int user = LayIdUserBatBuoc(idUser);
            FilePdfTamLuu fileTam = await SaoChepPdfTamAsync(idHoSo, duongDanNguon, cancellationToken, idChiTiet).ConfigureAwait(false);

            try
            {
                return await ChayGiaoDichAsync(
                    (conn, tran) => GhiBanGhiFileTrongGiaoDichAsync(conn, tran, idChiTiet, idHoSo, fileTam, user, ketQuaKhoGiay, cancellationToken),
                    cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                XoaFileTamAnToan(fileTam.DuongDanDich);
                throw;
            }
        }

        public async Task<List<FileDinhKem>> ThemNhieuPdfKemKhoGiayAsync(
            int idChiTiet,
            int idHoSo,
            IReadOnlyList<(string DuongDan, AutoSign.KetQuaDemTrangMotFile? KhoGiay)> dsFile,
            int? idUser = null,
            CancellationToken cancellationToken = default)
        {
            if (idChiTiet <= 0)
                throw new ArgumentOutOfRangeException(nameof(idChiTiet), "Mã văn bản chi tiết không hợp lệ.");
            if (idHoSo <= 0)
                throw new ArgumentOutOfRangeException(nameof(idHoSo), "Mã hồ sơ không hợp lệ.");
            if (dsFile == null || dsFile.Count == 0)
                return new List<FileDinhKem>();

            int user = LayIdUserBatBuoc(idUser);
            var dsTam = new List<(FilePdfTamLuu Tam, AutoSign.KetQuaDemTrangMotFile? KhoGiay)>(dsFile.Count);

            try
            {
                foreach (var item in dsFile)
                {
                    if (string.IsNullOrWhiteSpace(item.DuongDan)) continue;
                    FilePdfTamLuu tam = await SaoChepPdfTamAsync(idHoSo, item.DuongDan, cancellationToken, idChiTiet).ConfigureAwait(false);
                    dsTam.Add((tam, item.KhoGiay));
                }

                if (dsTam.Count == 0)
                    return new List<FileDinhKem>();

                return await ChayGiaoDichAsync(async (conn, tran) =>
                {
                    var ketQua = new List<FileDinhKem>(dsTam.Count);
                    foreach (var item in dsTam)
                    {
                        FileDinhKem daLuu = await GhiBanGhiFileTrongGiaoDichAsync(
                            conn, tran, idChiTiet, idHoSo, item.Tam, user, item.KhoGiay, cancellationToken, giuFileCu: true).ConfigureAwait(false);
                        ketQua.Add(daLuu);
                    }
                    return ketQua;
                }, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                foreach (var item in dsTam)
                    XoaFileTamAnToan(item.Tam.DuongDanDich);
                throw;
            }
        }

        public async Task<Dictionary<int, List<FileDinhKem>>> LayDanhSachFileTheoHoSoAsync(
            int idHoSo,
            CancellationToken ct = default)
        {
            var ketQua = new Dictionary<int, List<FileDinhKem>>();
            if (idHoSo <= 0) return ketQua;

            try
            {
                using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
                using (var cmd = new SqlCommand(TenSp.LayTheoHoSo, conn)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = idHoSo;
                    using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            int idFile = Convert.ToInt32(rd.GetValue(0), CultureInfo.InvariantCulture);
                            int idChiTiet = Convert.ToInt32(rd.GetValue(1), CultureInfo.InvariantCulture);
                            string loc = rd.IsDBNull(2) ? string.Empty : rd.GetString(2);
                            string tenGoc = rd.IsDBNull(3) ? string.Empty : rd.GetString(3);

                            if (!ketQua.TryGetValue(idChiTiet, out var list))
                            {
                                list = new List<FileDinhKem>();
                                ketQua[idChiTiet] = list;
                            }

                            list.Add(new FileDinhKem
                            {
                                IdFile = idFile,
                                Location = loc,
                                TenGoc = tenGoc
                            });
                        }
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == 2812)
            {
            }

            return ketQua;
        }

        public Task XoaAsync(int idFile, int? idUser = null)
        {
            if (idFile <= 0)
                throw new ArgumentOutOfRangeException(nameof(idFile), "Mã file không hợp lệ.");

            int user = LayIdUserBatBuoc(idUser);
            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                await XoaTrongGiaoDichAsync(conn, tran, idFile, user).ConfigureAwait(false);
                return true;
            });
        }

        public Task LuuSoLuongKhoGiayAsync(int idFile, AutoSign.KetQuaDemTrangMotFile ketQua, int? idUser = null)
        {
            if (ketQua == null)
                throw new ArgumentNullException(nameof(ketQua));

            return LuuSoLuongKhoGiayAsync(
                idFile,
                ketQua.SoTrangA4,
                ketQua.SoTrangA3,
                ketQua.SoTrangA2,
                ketQua.SoTrangA1,
                ketQua.SoTrangA0,
                idUser);
        }

        public Task LuuSoLuongKhoGiayAsync(
            int idFile,
            int soLuongA4,
            int soLuongA3,
            int soLuongA2,
            int soLuongA1,
            int soLuongA0,
            int? idUser = null)
        {
            if (idFile <= 0)
                throw new ArgumentOutOfRangeException(nameof(idFile), "Mã file không hợp lệ.");

            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                await LuuSoLuongKhoGiayTrongGiaoDichAsync(
                    conn, tran, idFile,
                    soLuongA4, soLuongA3, soLuongA2, soLuongA1, soLuongA0,
                    idUser, ghiNhatKy: true).ConfigureAwait(false);
                return true;
            });
        }

        public async Task<AutoSign.KetQuaDemTrangMotFile?> LaySoLuongKhoGiayAsync(int idFile)
        {
            if (idFile <= 0)
                return null;

            List<(byte IdKho, int SoLuong)> dong;
            try
            {
                dong = await DocKhoGiayTheoCauLenhAsync(TenSp.LaySoLuongKhoGiay, idFile, laSp: true).ConfigureAwait(false);
            }
            catch (SqlException ex) when (ex.Number == 2812)
            {
                const string sql = "SELECT ID_KhoGiay, SoLuongKhoGiay FROM dbo.TBLSoLuongKhoGiay WHERE ID_File = @idFile;";
                dong = await DocKhoGiayTheoCauLenhAsync(sql, idFile, laSp: false).ConfigureAwait(false);
            }

            if (dong.Count == 0)
                return null;

            var kq = new AutoSign.KetQuaDemTrangMotFile();
            foreach (var item in dong)
            {
                if (item.SoLuong <= 0) continue;
                switch (item.IdKho)
                {
                    case MaKhoA4: kq.SoTrangA4 += item.SoLuong; break;
                    case MaKhoA3: kq.SoTrangA3 += item.SoLuong; break;
                    case MaKhoA2: kq.SoTrangA2 += item.SoLuong; break;
                    case MaKhoA1: kq.SoTrangA1 += item.SoLuong; break;
                    case MaKhoA0: kq.SoTrangA0 += item.SoLuong; break;
                }
            }

            kq.TongSoTrang = kq.SoTrangA4 + kq.SoTrangA3 + kq.SoTrangA2 + kq.SoTrangA1 + kq.SoTrangA0;
            return kq.TongSoTrang > 0 ? kq : null;
        }

        private async Task<List<(byte IdKho, int SoLuong)>> DocKhoGiayTheoCauLenhAsync(string cauLenh, int idFile, bool laSp)
        {
            var ds = new List<(byte IdKho, int SoLuong)>();
            using (var conn = await MoKetNoiAsync().ConfigureAwait(false))
            using (var cmd = new SqlCommand(cauLenh, conn)
            {
                CommandType = laSp ? CommandType.StoredProcedure : CommandType.Text,
                CommandTimeout = 15
            })
            {
                cmd.Parameters.Add("@idFile", SqlDbType.Int).Value = idFile;
                using (var rd = await cmd.ExecuteReaderAsync().ConfigureAwait(false))
                {
                    while (await rd.ReadAsync().ConfigureAwait(false))
                    {
                        if (rd.IsDBNull(0) || rd.IsDBNull(1)) continue;
                        byte idKho = Convert.ToByte(rd.GetValue(0), CultureInfo.InvariantCulture);
                        int sl = Convert.ToInt32(rd.GetValue(1), CultureInfo.InvariantCulture);
                        ds.Add((idKho, sl));
                    }
                }
            }
            return ds;
        }

        public static void Mo(string location)
        {
            MoDuongDan(DuongDanDayDu(location));
        }

        public static void MoDuongDan(string duongDanDayDu)
        {
            if (string.IsNullOrWhiteSpace(duongDanDayDu) || !File.Exists(duongDanDayDu))
                throw new FileNotFoundException("Không tìm thấy file:\n" + duongDanDayDu);

            Process.Start(new ProcessStartInfo(duongDanDayDu) { UseShellExecute = true });
        }

        public static List<string> ChonNhieuTepPdf(string tieuDe = "Chọn các file PDF (scan)")
        {
            var ketQua = new List<string>();
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = tieuDe,
                Filter = "Tệp PDF (*.pdf)|*.pdf",
                CheckFileExists = true,
                Multiselect = true
            };

            if (dlg.ShowDialog() != true || dlg.FileNames == null || dlg.FileNames.Length == 0)
                return ketQua;

            var loi = new List<string>();
            foreach (string duongDan in dlg.FileNames)
            {
                try
                {
                    KiemTraPdf(duongDan);
                    ketQua.Add(duongDan);
                }
                catch (Exception ex)
                {
                    loi.Add(Path.GetFileName(duongDan) + ": " + ex.Message);
                }
            }

            if (loi.Count > 0)
            {
                ThongBao.CanhBao(
                    "Một số file không hợp lệ đã bị bỏ qua:\n- " + string.Join("\n- ", loi),
                    "File PDF không hợp lệ");
            }

            return ketQua;
        }

        public static void MoTheoDanhSach(System.Windows.FrameworkElement? anchor, IReadOnlyList<FileDinhKem> files)
        {
            if (files == null || files.Count == 0) return;

            if (files.Count == 1)
            {
                MoAnToan(files[0].Location);
                return;
            }

            var menu = new System.Windows.Controls.ContextMenu();
            foreach (FileDinhKem f in files)
            {
                FileDinhKem fileChon = f;
                var item = new System.Windows.Controls.MenuItem { Header = fileChon.TenHienThi };
                item.Click += (s, e) => MoAnToan(fileChon.Location);
                menu.Items.Add(item);
            }

            if (anchor != null)
            {
                menu.PlacementTarget = anchor;
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            }
            menu.IsOpen = true;
        }

        public static string? ChonTepPdf(string tieuDe = "Chọn file PDF (scan)")
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = tieuDe,
                Filter = "Tệp PDF (*.pdf)|*.pdf",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dlg.ShowDialog() != true)
                return null;

            try
            {
                KiemTraPdf(dlg.FileName);
                return dlg.FileName;
            }
            catch (Exception ex)
            {
                ThongBao.CanhBao(ex.Message, "File PDF không hợp lệ");
                return null;
            }
        }

        public static void MoAnToan(string? location, string? duongDanTam = null)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(duongDanTam))
                    MoDuongDan(duongDanTam);
                else
                    Mo(location ?? string.Empty);
            }
            catch (FileNotFoundException ex)
            {
                ThongBao.CanhBao(ex.Message, "Không tìm thấy file");
            }
            catch (InvalidOperationException ex)
            {
                ThongBao.CanhBao(ex.Message, "Không mở được file");
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không mở được file.", ex);
            }
        }

        internal static void XoaFileTamAnToan(string duongDan)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(duongDan) && File.Exists(duongDan))
                    File.Delete(duongDan);
            }
            catch
            {
            }
        }

        public static void KiemTraDgn(string duongDan)
        {
            if (string.IsNullOrWhiteSpace(duongDan) || !File.Exists(duongDan))
                throw new FileNotFoundException("Không tìm thấy file đã chọn.");

            string ext = Path.GetExtension(duongDan);
            if (string.Equals(ext, ".pdf", StringComparison.OrdinalIgnoreCase))
            {
                KiemTraPdf(duongDan);
                return;
            }

            if (!string.Equals(ext, ".dgn", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Chỉ nhận file bản đồ DGN (.dgn) hoặc PDF (.pdf).");

            var fi = new FileInfo(duongDan);
            if (fi.Length == 0)
                throw new InvalidOperationException("File DGN rỗng.");
            if (fi.Length > DungLuongToiDaDgn)
                throw new InvalidOperationException("File DGN quá lớn (tối đa " + (DungLuongToiDaDgn / 1024 / 1024) + " MB).");
        }

        public static List<string> ChonNhieuTepDgn(string tieuDe = "Chọn tệp bản đồ (DGN / PDF)")
        {
            var ketQua = new List<string>();
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = tieuDe,
                Filter = "Tệp bản đồ (*.dgn;*.pdf)|*.dgn;*.pdf|Tệp bản đồ DGN (*.dgn)|*.dgn|Tệp PDF (*.pdf)|*.pdf",
                CheckFileExists = true,
                Multiselect = true
            };

            if (dlg.ShowDialog() != true || dlg.FileNames == null || dlg.FileNames.Length == 0)
                return ketQua;

            var loi = new List<string>();
            foreach (string duongDan in dlg.FileNames)
            {
                try
                {
                    KiemTraDgn(duongDan);
                    ketQua.Add(duongDan);
                }
                catch (Exception ex)
                {
                    loi.Add(Path.GetFileName(duongDan) + ": " + ex.Message);
                }
            }

            if (loi.Count > 0)
            {
                ThongBao.CanhBao(
                    "Một số file không hợp lệ đã bị bỏ qua:\n- " + string.Join("\n- ", loi),
                    "File không hợp lệ");
            }

            return ketQua;
        }

        public static string? ChonTepDgn(string tieuDe = "Chọn tệp bản đồ (DGN / PDF)")
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = tieuDe,
                Filter = "Tệp bản đồ (*.dgn;*.pdf)|*.dgn;*.pdf|Tệp bản đồ DGN (*.dgn)|*.dgn|Tệp PDF (*.pdf)|*.pdf",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dlg.ShowDialog() != true)
                return null;

            try
            {
                KiemTraDgn(dlg.FileName);
                return dlg.FileName;
            }
            catch (Exception ex)
            {
                ThongBao.CanhBao(ex.Message, "File không hợp lệ");
                return null;
            }
        }

        internal static async Task<FilePdfTamLuu> SaoChepDgnTamAsync(
            int idHoSoBD,
            string duongDanNguon,
            CancellationToken cancellationToken = default)
        {
            if (idHoSoBD <= 0)
                throw new ArgumentOutOfRangeException(nameof(idHoSoBD), "Mã hồ sơ bản đồ không hợp lệ.");

            KiemTraDgn(duongDanNguon);

            ThongTinLuuDgn tt = await LayThongTinLuuDgnAsync(idHoSoBD, cancellationToken).ConfigureAwait(false);

            Guid guid = Guid.NewGuid();
            string tapSoAnToan = LamSachTenDuongDan(tt.TapBDSo, idHoSoBD.ToString(CultureInfo.InvariantCulture));
            string thangNam = (tt.NgayTao ?? DateTime.Now).ToString("yyyyMM", CultureInfo.InvariantCulture);
            string thuMucBanDo = thangNam + "_" + tapSoAnToan;

            string duoi = string.Equals(Path.GetExtension(duongDanNguon), ".pdf", StringComparison.OrdinalIgnoreCase)
                ? ".pdf"
                : ".dgn";
            string dinhDang = duoi == ".pdf" ? FormatPdf : FormatDgn;

            string tenGoc = Path.GetFileName(duongDanNguon);
            string tenGocCat = tenGoc.Length > 255 ? tenGoc.Substring(0, 255) : tenGoc;
            string tenLuu = LamSachTenFile(tenGoc, duoi, guid.ToString("D") + duoi);
            string tuongDoi = "/" + tt.ThuMucDonVi + "/HOSOBANDO/" + thuMucBanDo + "/" + tenLuu;
            string dich = DuongDanDayDu(tuongDoi);

            if (File.Exists(dich))
            {
                string tenKhongDuoi = Path.GetFileNameWithoutExtension(tenLuu);
                string dauThoiGian = DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
                int demTrung = 0;
                do
                {
                    string hauTo = demTrung == 0
                        ? "_" + dauThoiGian
                        : "_" + dauThoiGian + "_" + demTrung.ToString(CultureInfo.InvariantCulture);
                    tenLuu = LamSachTenFile(tenKhongDuoi + hauTo, duoi, guid.ToString("D") + duoi);
                    tuongDoi = "/" + tt.ThuMucDonVi + "/HOSOBANDO/" + thuMucBanDo + "/" + tenLuu;
                    dich = DuongDanDayDu(tuongDoi);
                    demTrung++;
                }
                while (File.Exists(dich));
            }

            string? thuMucDich = Path.GetDirectoryName(dich);
            if (!string.IsNullOrWhiteSpace(thuMucDich))
                Directory.CreateDirectory(thuMucDich);

            try
            {
                using (var nguon = new FileStream(duongDanNguon, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, BufferCopyBytes, useAsync: true))
                using (var luu = new FileStream(dich, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferCopyBytes, useAsync: true))
                {
                    await nguon.CopyToAsync(luu, BufferCopyBytes, cancellationToken).ConfigureAwait(false);
                }
            }
            catch
            {
                XoaFileTamAnToan(dich);
                throw;
            }

            return new FilePdfTamLuu
            {
                FileGuid = guid,
                TenLuu = tenLuu,
                TuongDoi = tuongDoi,
                DuongDanDich = dich,
                TenGoc = tenGocCat,
                Format = dinhDang
            };
        }

        private static async Task<bool> HoTroGiuFileCuBanDoAsync(SqlConnection conn, SqlTransaction tran, CancellationToken ct)
        {
            if (_hoTroGiuFileCuBD == true)
                return true;

            try
            {
                const string sql = "SELECT 1 FROM sys.parameters WHERE object_id = OBJECT_ID(N'dbo.sp_HoSoFileBD_Them') AND name = N'@giuFileCu'";
                using (var cmd = new SqlCommand(sql, conn, tran) { CommandTimeout = 15 })
                {
                    object? kq = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    bool co = kq != null && kq != DBNull.Value;
                    if (co) _hoTroGiuFileCuBD = true;
                    return co;
                }
            }
            catch
            {
                return false;
            }
        }

        internal static async Task<FileDinhKem> LuuFileBanDoTrongGiaoDichAsync(
            SqlConnection conn,
            SqlTransaction tran,
            int idChiTietHSBD,
            FilePdfTamLuu fileTam,
            int idUser,
            CancellationToken ct = default,
            bool giuFileCu = false)
        {
            string format = string.IsNullOrWhiteSpace(fileTam.Format) ? FormatDgn : fileTam.Format;
            bool truyenGiuFileCu = giuFileCu && await HoTroGiuFileCuBanDoAsync(conn, tran, ct).ConfigureAwait(false);
            int idFileBD;
            using (var cmd = new SqlCommand(TenSp.ThemFileBD, conn, tran)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@fileGuid", SqlDbType.UniqueIdentifier).Value = fileTam.FileGuid;
                cmd.Parameters.Add("@idChiTietHSBD", SqlDbType.Int).Value = idChiTietHSBD;
                cmd.Parameters.Add("@format", SqlDbType.VarChar, 50).Value = format;
                cmd.Parameters.Add("@location", SqlDbType.NVarChar, 500).Value = fileTam.TuongDoi;
                cmd.Parameters.Add("@ten", SqlDbType.NVarChar, 255).Value = fileTam.TenLuu;
                cmd.Parameters.Add("@tenGoc", SqlDbType.NVarChar, 255).Value = fileTam.TenGoc;
                cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = idUser;
                if (truyenGiuFileCu)
                    cmd.Parameters.Add("@giuFileCu", SqlDbType.Bit).Value = true;

                object? kq = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                idFileBD = Convert.ToInt32(kq, CultureInfo.InvariantCulture);
            }

            await GhiNhatKyTrongGiaoDichAsync(
                conn, tran,
                "Tệp bản đồ", "Đính kèm", "TBLHoSoFileBD",
                idFileBD.ToString(CultureInfo.InvariantCulture),
                $"Đính kèm file '{fileTam.TenGoc}' cho tờ bản đồ #{idChiTietHSBD}",
                idUser).ConfigureAwait(false);

            return new FileDinhKem
            {
                IdFile = idFileBD,
                Location = fileTam.TuongDoi,
                TenGoc = fileTam.TenGoc
            };
        }

        internal static async Task XoaFileBanDoTrongGiaoDichAsync(
            SqlConnection conn,
            SqlTransaction tran,
            int idFileBD,
            int? idUserXoa,
            CancellationToken ct = default)
        {
            using (var cmd = new SqlCommand(TenSp.XoaFileBD, conn, tran)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@idFileBD", SqlDbType.Int).Value = idFileBD;
                cmd.Parameters.Add("@idUserXoa", SqlDbType.Int).Value = Db(idUserXoa);
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            await GhiNhatKyTrongGiaoDichAsync(
                conn, tran,
                "Tệp bản đồ DGN", "Gỡ tệp", "TBLHoSoFileBD",
                idFileBD.ToString(CultureInfo.InvariantCulture),
                $"Gỡ file DGN #{idFileBD}",
                idUserXoa).ConfigureAwait(false);
        }

        public async Task<FileDinhKem> ThemDgnAsync(
            int idChiTietHSBD,
            int idHoSoBD,
            string duongDanNguon,
            int? idUser,
            CancellationToken ct = default)
        {
            int userThuc = LayIdUserBatBuoc(LayIdUserThaoTac(idUser));
            FilePdfTamLuu fileTam = await SaoChepDgnTamAsync(idHoSoBD, duongDanNguon, ct).ConfigureAwait(false);
            try
            {
                return await ChayGiaoDichAsync(async (conn, tran) =>
                    await LuuFileBanDoTrongGiaoDichAsync(conn, tran, idChiTietHSBD, fileTam, userThuc, ct).ConfigureAwait(false)
                ).ConfigureAwait(false);
            }
            catch
            {
                XoaFileTamAnToan(fileTam.DuongDanDich);
                throw;
            }
        }

        public async Task<List<FileDinhKem>> ThemNhieuFileBanDoAsync(
            int idChiTietHSBD,
            int idHoSoBD,
            IReadOnlyList<string> dsDuongDan,
            int? idUser,
            CancellationToken ct = default)
        {
            if (idChiTietHSBD <= 0)
                throw new ArgumentOutOfRangeException(nameof(idChiTietHSBD), "Mã tờ bản đồ không hợp lệ.");
            if (idHoSoBD <= 0)
                throw new ArgumentOutOfRangeException(nameof(idHoSoBD), "Mã hồ sơ bản đồ không hợp lệ.");
            if (dsDuongDan == null || dsDuongDan.Count == 0)
                return new List<FileDinhKem>();

            int userThuc = LayIdUserBatBuoc(LayIdUserThaoTac(idUser));
            var dsTam = new List<FilePdfTamLuu>(dsDuongDan.Count);
            try
            {
                foreach (string duongDan in dsDuongDan)
                {
                    if (string.IsNullOrWhiteSpace(duongDan)) continue;
                    FilePdfTamLuu tam = await SaoChepDgnTamAsync(idHoSoBD, duongDan, ct).ConfigureAwait(false);
                    dsTam.Add(tam);
                }

                if (dsTam.Count == 0)
                    return new List<FileDinhKem>();

                return await ChayGiaoDichAsync(async (conn, tran) =>
                {
                    var ketQua = new List<FileDinhKem>(dsTam.Count);
                    foreach (FilePdfTamLuu tam in dsTam)
                    {
                        FileDinhKem daLuu = await LuuFileBanDoTrongGiaoDichAsync(
                            conn, tran, idChiTietHSBD, tam, userThuc, ct, giuFileCu: true).ConfigureAwait(false);
                        ketQua.Add(daLuu);
                    }
                    return ketQua;
                }, ct).ConfigureAwait(false);
            }
            catch
            {
                foreach (FilePdfTamLuu tam in dsTam)
                    XoaFileTamAnToan(tam.DuongDanDich);
                throw;
            }
        }

        public async Task<Dictionary<int, List<FileDinhKem>>> LayDanhSachFileBanDoTheoHoSoAsync(
            int idHoSoBD,
            CancellationToken ct = default)
        {
            var ketQua = new Dictionary<int, List<FileDinhKem>>();
            if (idHoSoBD <= 0) return ketQua;

            try
            {
                using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
                using (var cmd = new SqlCommand(TenSp.LayFileBDTheoHoSo, conn)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@idHS", SqlDbType.Int).Value = idHoSoBD;
                    using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            int idFile = Convert.ToInt32(rd.GetValue(0), CultureInfo.InvariantCulture);
                            int idChiTiet = Convert.ToInt32(rd.GetValue(1), CultureInfo.InvariantCulture);
                            string loc = rd.IsDBNull(2) ? string.Empty : rd.GetString(2);
                            string tenGoc = rd.IsDBNull(3) ? string.Empty : rd.GetString(3);

                            if (!ketQua.TryGetValue(idChiTiet, out var list))
                            {
                                list = new List<FileDinhKem>();
                                ketQua[idChiTiet] = list;
                            }

                            list.Add(new FileDinhKem
                            {
                                IdFile = idFile,
                                Location = loc,
                                TenGoc = tenGoc
                            });
                        }
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == 2812)
            {
            }

            return ketQua;
        }

        public Task XoaFileBanDoAsync(int idFileBD, int? idUserXoa = null)
        {
            int? userThuc = LayIdUserThaoTac(idUserXoa);
            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                await XoaFileBanDoTrongGiaoDichAsync(conn, tran, idFileBD, userThuc).ConfigureAwait(false);
                return true;
            });
        }
    }
}
