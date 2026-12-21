using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace UI
{
    public class HoSoChiTietItem
    {
        public int Stt { get; set; }
        public int Id { get; set; }
        public int IdHoSo { get; set; }
        public string SoKyHieu { get; set; } = string.Empty;
        public string TenVanBan { get; set; } = string.Empty;
        public DateTime? NgayVanBan { get; set; }
        public string CoQuanBanHanh { get; set; } = string.Empty;
        public string TacGia { get; set; } = string.Empty;
        public string TrichYeu { get; set; } = string.Empty;
        public int? SoTrangVB { get; set; }
        public string LoaiBan { get; set; } = string.Empty;
        public string TinhTrangTL { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;

        public int? IdFile { get; set; }
        public string FileLocation { get; set; } = string.Empty;
        public string TenFileGoc { get; set; } = string.Empty;
        public List<FileDinhKem> DanhSachFile { get; } = new List<FileDinhKem>();

        public bool CoFile => DanhSachFile.Count > 0 || (IdFile.HasValue && !string.IsNullOrWhiteSpace(FileLocation));

        public string TenFileHienThi
        {
            get
            {
                if (DanhSachFile.Count > 1)
                    return DanhSachFile[0].TenHienThi + " (+" + (DanhSachFile.Count - 1) + ")";
                if (DanhSachFile.Count == 1)
                    return DanhSachFile[0].TenHienThi;
                if (IdFile.HasValue && !string.IsNullOrWhiteSpace(FileLocation))
                    return string.IsNullOrWhiteSpace(TenFileGoc)
                        ? System.IO.Path.GetFileName(FileLocation)
                        : TenFileGoc;
                return "Chưa có file";
            }
        }

        public string ChuThichDanhSachFile => DanhSachFile.Count > 1
            ? string.Join("\n", DanhSachFile.Select(f => f.TenHienThi))
            : TenFileHienThi;

        public void GanDanhSachFile(IEnumerable<FileDinhKem>? files)
        {
            DanhSachFile.Clear();
            if (files != null)
            {
                foreach (var f in files)
                {
                    if (f != null && f.IdFile > 0 && !string.IsNullOrWhiteSpace(f.Location))
                        DanhSachFile.Add(f);
                }
            }
            DongBoThongTinFileChinh();
        }

        public void ThemNhieuFileVaoDanhSach(IEnumerable<FileDinhKem>? files)
        {
            if (files == null) return;
            foreach (var f in files)
            {
                if (f != null && f.IdFile > 0 && !string.IsNullOrWhiteSpace(f.Location)
                    && !DanhSachFile.Any(t => t.IdFile == f.IdFile))
                {
                    DanhSachFile.Add(f);
                }
            }
            DongBoThongTinFileChinh();
        }

        public void XoaFileKhoiDanhSach(IEnumerable<int>? ids)
        {
            if (ids == null) return;
            var tapXoa = new HashSet<int>(ids);
            DanhSachFile.RemoveAll(f => tapXoa.Contains(f.IdFile));
            DongBoThongTinFileChinh();
        }

        public void CapNhatFileDinhKem(FileDinhKem? file)
        {
            DanhSachFile.Clear();
            if (file != null && file.IdFile > 0 && !string.IsNullOrWhiteSpace(file.Location))
                DanhSachFile.Add(file);
            DongBoThongTinFileChinh();
        }

        private void DongBoThongTinFileChinh()
        {
            if (DanhSachFile.Count == 0)
            {
                IdFile = null;
                FileLocation = string.Empty;
                TenFileGoc = string.Empty;
                return;
            }

            FileDinhKem dau = DanhSachFile[0];
            IdFile = dau.IdFile;
            FileLocation = dau.Location ?? string.Empty;
            TenFileGoc = dau.TenGoc ?? string.Empty;
        }
    }

    public class HoSoTomTat
    {
        public int IdHoSo { get; set; }
        public string MaHoSo { get; set; } = string.Empty;
        public string SoHoSo { get; set; } = string.Empty;
        public string TenHoSo { get; set; } = string.Empty;
    }

    public class HoSoChiTietService : DichVuCoSo
    {
        private readonly string _connectionString;

        public HoSoChiTietService()
            : this(DbConnectionProvider.ConnectionString)
        {
        }

        public HoSoChiTietService(string connectionString)
        {
            _connectionString = connectionString;
        }

        public static readonly string[] LoaiBanTen = { "Bản chính", "Bản sao", "Bản photo" };

        private static object MaLoaiBan(string ten)
        {
            if (string.IsNullOrWhiteSpace(ten)) return null;
            int i = Array.FindIndex(LoaiBanTen, t => string.Equals(t, ten.Trim(), StringComparison.OrdinalIgnoreCase));
            return i < 0 ? null : (object)(byte)(i + 1);
        }

        private static string TenLoaiBan(int? ma)
        {
            if (!ma.HasValue) return null;
            if (ma.Value >= 1 && ma.Value <= LoaiBanTen.Length) return LoaiBanTen[ma.Value - 1];
            return ma.Value.ToString();
        }

        private static string TenHienThi(string soKyHieu, string trichYeu)
        {
            if (!string.IsNullOrWhiteSpace(soKyHieu)) return soKyHieu;
            if (string.IsNullOrWhiteSpace(trichYeu)) return null;
            return trichYeu.Length <= 80 ? trichYeu : trichYeu.Substring(0, 80) + "...";
        }

        private static readonly object _cacheTinhTrangLock = new object();
        private static List<string>? _cacheTinhTrang;
        private static DateTime _cacheTinhTrangUtc = DateTime.MinValue;
        private static readonly TimeSpan CacheTinhTrangTtl = TimeSpan.FromMinutes(5);

        public async Task<List<string>> TinhTrangTaiLieuAsync(CancellationToken ct = default)
        {
            lock (_cacheTinhTrangLock)
            {
                if (_cacheTinhTrang != null && (DateTime.UtcNow - _cacheTinhTrangUtc) < CacheTinhTrangTtl)
                    return new List<string>(_cacheTinhTrang);
            }

            const string sql = "sp_TinhTrangTaiLieu_LayDanhSach";
            var ds = await DocDanhMucAsync(sql, ct).ConfigureAwait(false);
            var kq = ds.Select(x => x.Ten).ToList();

            lock (_cacheTinhTrangLock)
            {
                _cacheTinhTrang = kq;
                _cacheTinhTrangUtc = DateTime.UtcNow;
            }

            return new List<string>(kq);
        }

        public async Task<int?> IdHoSoTheoMaAsync(string maHoSo, CancellationToken ct = default)
        {
            object kq = await LayGiaTriAsync("sp_HoSoChiTietService_IdHoSoTheoMa", cmd => cmd.Parameters.Add("@ma", SqlDbType.VarChar, 50).Value = maHoSo, ct: ct).ConfigureAwait(false);

            if (kq == null || kq == DBNull.Value) return null;
            return Convert.ToInt32(kq);
        }

        public async Task<HoSoTomTat> ThongTinHoSoAsync(int idHoSo, CancellationToken ct = default)
        {
            var ds = await DocDanhSachAsync("sp_tHoSoBanDoChiTiet_ThongTinHoSo", cmd => cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = idHoSo, rd => new HoSoTomTat
            {
                IdHoSo = Convert.ToInt32(rd.GetValue(0)),
                MaHoSo = Chu(rd, 1),
                SoHoSo = Chu(rd, 2),
                TenHoSo = Chu(rd, 3)

            }, ct: ct).ConfigureAwait(false);
            return ds.FirstOrDefault();
        }

        public sealed class KetQuaPhanTrangChiTiet
        {
            public int TongVanBan { get; set; }
            public int TongCoFile { get; set; }
            public List<HoSoChiTietItem> DanhSach { get; } = new List<HoSoChiTietItem>();
        }

        public async Task<KetQuaPhanTrangChiTiet> DanhSachPhanTrangAsync(int idHoSo, int pageNumber, int pageSize, CancellationToken ct = default)
        {
            var kq = new KetQuaPhanTrangChiTiet();
            using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
            using (var cmd = new SqlCommand("sp_HoSoChiTiet_LayDanhSachPhanTrang", conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = idHoSo;
                cmd.Parameters.Add("@pageNumber", SqlDbType.Int).Value = pageNumber;
                cmd.Parameters.Add("@pageSize", SqlDbType.Int).Value = pageSize;

                using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    if (await rd.ReadAsync(ct).ConfigureAwait(false))
                    {
                        kq.TongVanBan = SoNguyen(rd, 0) ?? 0;
                        kq.TongCoFile = SoNguyen(rd, 1) ?? 0;
                    }

                    if (await rd.NextResultAsync(ct).ConfigureAwait(false))
                    {
                        int stt = (pageNumber - 1) * pageSize;
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            kq.DanhSach.Add(new HoSoChiTietItem
                            {
                                Stt = ++stt,
                                Id = Convert.ToInt32(rd.GetValue(0)),
                                IdHoSo = Convert.ToInt32(rd.GetValue(1)),
                                SoKyHieu = Chu(rd, 2),
                                TenVanBan = TenHienThi(Chu(rd, 2), Chu(rd, 6)),
                                NgayVanBan = Ngay(rd, 3),
                                CoQuanBanHanh = Chu(rd, 4),
                                TacGia = Chu(rd, 5),
                                TrichYeu = Chu(rd, 6),
                                SoTrangVB = SoNguyen(rd, 7),
                                LoaiBan = Chu(rd, 8),
                                TinhTrangTL = Chu(rd, 9),
                                GhiChu = Chu(rd, 10),
                                IdFile = rd.FieldCount > 11 ? SoNguyen(rd, 11) : null,
                                FileLocation = rd.FieldCount > 12 ? (Chu(rd, 12) ?? string.Empty) : string.Empty,
                                TenFileGoc = rd.FieldCount > 13 ? (Chu(rd, 13) ?? string.Empty) : string.Empty
                            });
                        }
                    }
                }
            }
            return kq;
        }

        public async Task<List<HoSoChiTietItem>> DanhSachAsync(int idHoSo, CancellationToken ct = default)
        {
            const string sql = "sp_tHoSoBanDoChiTiet_DanhSachHS";
            var fileService = new HoSoFileService();

            var tDs = DocDanhSachAsync(sql,
                cmd => cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = idHoSo,
                rd => new HoSoChiTietItem
                {
                    Id = Convert.ToInt32(rd.GetValue(0)),
                    IdHoSo = Convert.ToInt32(rd.GetValue(1)),
                    SoKyHieu = Chu(rd, 2),
                    TenVanBan = TenHienThi(Chu(rd, 2), Chu(rd, 6)),
                    NgayVanBan = Ngay(rd, 3),
                    CoQuanBanHanh = Chu(rd, 4),
                    TacGia = Chu(rd, 5),
                    TrichYeu = Chu(rd, 6),
                    SoTrangVB = SoNguyen(rd, 7),
                    LoaiBan = Chu(rd, 8),
                    TinhTrangTL = Chu(rd, 9),
                    GhiChu = Chu(rd, 10),
                    IdFile = rd.FieldCount > 11 ? SoNguyen(rd, 11) : null,
                    FileLocation = rd.FieldCount > 12 ? (Chu(rd, 12) ?? string.Empty) : string.Empty,
                    TenFileGoc = rd.FieldCount > 13 ? (Chu(rd, 13) ?? string.Empty) : string.Empty
                }, ct: ct);

            var tFiles = fileService.LayDanhSachFileTheoHoSoAsync(idHoSo, ct);
            await Task.WhenAll(tDs, tFiles).ConfigureAwait(false);

            List<HoSoChiTietItem> ds = tDs.Result;
            Dictionary<int, List<FileDinhKem>> mapFile = tFiles.Result;

            int stt = 0;
            foreach (var x in ds)
            {
                x.Stt = ++stt;
                if (mapFile.TryGetValue(x.Id, out var dsFile) && dsFile.Count > 0)
                {
                    x.GanDanhSachFile(dsFile);
                }
                else if (x.IdFile.HasValue && !string.IsNullOrWhiteSpace(x.FileLocation))
                {
                    x.CapNhatFileDinhKem(new FileDinhKem
                    {
                        IdFile = x.IdFile.Value,
                        Location = x.FileLocation,
                        TenGoc = x.TenFileGoc
                    });
                }
            }
            return ds;
        }

        private static void GanThamSo(SqlCommand cmd, HoSoChiTietItem x)
        {
            cmd.Parameters.Add("@soKyHieu", SqlDbType.NVarChar, 100).Value = Db(x.SoKyHieu);
            cmd.Parameters.Add("@ngayVB", SqlDbType.Date).Value = Db(x.NgayVanBan);
            cmd.Parameters.Add("@coQuan", SqlDbType.NVarChar, 250).Value = Db(x.CoQuanBanHanh);
            cmd.Parameters.Add("@tacGia", SqlDbType.NVarChar, 250).Value = Db(x.TacGia);
            cmd.Parameters.Add("@trichYeu", SqlDbType.NVarChar, 1000).Value = Db(x.TrichYeu);
            cmd.Parameters.Add("@soTrang", SqlDbType.Int).Value = Db(x.SoTrangVB.HasValue ? (object)x.SoTrangVB.Value : null);
            cmd.Parameters.Add("@loaiBan", SqlDbType.NVarChar, 20).Value = Db(NhapLieu.NullNeuRong(x.LoaiBan));
            cmd.Parameters.Add("@tinhTrang", SqlDbType.NVarChar, 50).Value = Db(x.TinhTrangTL);
            cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = Db(x.GhiChu);
        }

        public Task<int> ThemAsync(HoSoChiTietItem x, int idUser)
        {
            return ThemAsync(x, (int?)idUser);
        }

        public async Task<int> ThemAsync(HoSoChiTietItem x, int? idUser)
        {
            var (idChiTiet, _) = await ThemKemFileAsync(x, null, null, idUser).ConfigureAwait(false);
            return idChiTiet;
        }

        public async Task<(int IdChiTiet, FileDinhKem? File)> ThemKemFileAsync(
            HoSoChiTietItem x,
            string? duongDanPdf,
            AutoSign.KetQuaDemTrangMotFile? ketQuaKhoGiay,
            int? idUser,
            CancellationToken ct = default)
        {
            const string sql = "sp_tHoSoBanDoChiTiet_ThemMuclucHS";
            int? idUserThuc = LayIdUserThaoTac(idUser);
            bool coPdf = !string.IsNullOrWhiteSpace(duongDanPdf);
            int userFile = coPdf ? LayIdUserBatBuoc(idUserThuc) : 0;

            HoSoFileService.FilePdfTamLuu? fileTam = null;
            if (coPdf)
                fileTam = await HoSoFileService.SaoChepPdfTamAsync(x.IdHoSo, duongDanPdf!, ct).ConfigureAwait(false);

            try
            {
                return await ChayGiaoDichAsync(async (conn, tran) =>
                {
                    int idChiTiet;
                    using (var cmd = new SqlCommand(sql, conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = x.IdHoSo;
                        cmd.Parameters.Add("@user", SqlDbType.Int).Value = Db(idUserThuc);
                        GanThamSo(cmd, x);
                        object? kq = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                        if (kq == null || kq == DBNull.Value)
                            throw new InvalidOperationException("Không nhận được mã văn bản vừa thêm từ CSDL.");
                        idChiTiet = Convert.ToInt32(kq);
                    }

                    FileDinhKem? fileDaLuu = null;
                    if (fileTam != null)
                    {
                        fileDaLuu = await HoSoFileService.GhiBanGhiFileTrongGiaoDichAsync(
                            conn, tran, idChiTiet, x.IdHoSo, fileTam, userFile, ketQuaKhoGiay, ct).ConfigureAwait(false);
                    }

                    await GhiNhatKyTrongGiaoDichAsync(
                        conn, tran,
                        "Văn bản hồ sơ",
                        "Thêm mới",
                        "TBLHoSoChiTiet",
                        idChiTiet.ToString(),
                        $"Thêm văn bản '{x.TenVanBan}' vào HS #{x.IdHoSo}",
                        idUserThuc).ConfigureAwait(false);

                    return (idChiTiet, fileDaLuu);
                }, ct).ConfigureAwait(false);
            }
            catch
            {
                if (fileTam != null)
                    HoSoFileService.XoaFileTamAnToan(fileTam.DuongDanDich);
                throw;
            }
        }

        public async Task<(int IdChiTiet, List<FileDinhKem> Files)> ThemKemNhieuFileAsync(
            HoSoChiTietItem x,
            IReadOnlyList<(string DuongDan, AutoSign.KetQuaDemTrangMotFile? KhoGiay)>? dsPdf,
            int? idUser,
            CancellationToken ct = default)
        {
            const string sql = "sp_tHoSoBanDoChiTiet_ThemMuclucHS";
            int? idUserThuc = LayIdUserThaoTac(idUser);
            bool coPdf = dsPdf != null && dsPdf.Count > 0;
            int userFile = coPdf ? LayIdUserBatBuoc(idUserThuc) : 0;

            var dsTam = new List<(HoSoFileService.FilePdfTamLuu Tam, AutoSign.KetQuaDemTrangMotFile? KhoGiay)>();
            try
            {
                if (coPdf)
                {
                    foreach (var item in dsPdf!)
                    {
                        if (string.IsNullOrWhiteSpace(item.DuongDan)) continue;
                        var tam = await HoSoFileService.SaoChepPdfTamAsync(x.IdHoSo, item.DuongDan, ct).ConfigureAwait(false);
                        dsTam.Add((tam, item.KhoGiay));
                    }
                }

                return await ChayGiaoDichAsync(async (conn, tran) =>
                {
                    int idChiTiet;
                    using (var cmd = new SqlCommand(sql, conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = x.IdHoSo;
                        cmd.Parameters.Add("@user", SqlDbType.Int).Value = Db(idUserThuc);
                        GanThamSo(cmd, x);
                        object? kq = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                        if (kq == null || kq == DBNull.Value)
                            throw new InvalidOperationException("Không nhận được mã văn bản vừa thêm từ CSDL.");
                        idChiTiet = Convert.ToInt32(kq);
                    }

                    var dsDaLuu = new List<FileDinhKem>(dsTam.Count);
                    foreach (var item in dsTam)
                    {
                        FileDinhKem daLuu = await HoSoFileService.GhiBanGhiFileTrongGiaoDichAsync(
                            conn, tran, idChiTiet, x.IdHoSo, item.Tam, userFile, item.KhoGiay, ct, giuFileCu: true).ConfigureAwait(false);
                        dsDaLuu.Add(daLuu);
                    }

                    await GhiNhatKyTrongGiaoDichAsync(
                        conn, tran,
                        "Văn bản hồ sơ",
                        "Thêm mới",
                        "TBLHoSoChiTiet",
                        idChiTiet.ToString(),
                        $"Thêm văn bản '{x.TenVanBan}' vào HS #{x.IdHoSo}",
                        idUserThuc).ConfigureAwait(false);

                    return (idChiTiet, dsDaLuu);
                }, ct).ConfigureAwait(false);
            }
            catch
            {
                foreach (var item in dsTam)
                    HoSoFileService.XoaFileTamAnToan(item.Tam.DuongDanDich);
                throw;
            }
        }

        public async Task<List<FileDinhKem>> CapNhatKemNhieuFileAsync(
            HoSoChiTietItem x,
            IReadOnlyList<(string DuongDan, AutoSign.KetQuaDemTrangMotFile? KhoGiay)>? dsPdfMoi,
            IReadOnlyList<int>? dsIdFileCanGo,
            int? idUser,
            CancellationToken ct = default)
        {
            const string sql = "sp_tHoSoBanDoChiTiet_SqlCapNhatAsync";
            int? idUserThuc = LayIdUserThaoTac(idUser);
            bool coPdfMoi = dsPdfMoi != null && dsPdfMoi.Count > 0;
            bool coGoPdf = dsIdFileCanGo != null && dsIdFileCanGo.Count > 0;
            int userFile = (coPdfMoi || coGoPdf) ? LayIdUserBatBuoc(idUserThuc) : 0;

            var dsTam = new List<(HoSoFileService.FilePdfTamLuu Tam, AutoSign.KetQuaDemTrangMotFile? KhoGiay)>();
            try
            {
                if (coPdfMoi)
                {
                    foreach (var item in dsPdfMoi!)
                    {
                        if (string.IsNullOrWhiteSpace(item.DuongDan)) continue;
                        var tam = await HoSoFileService.SaoChepPdfTamAsync(x.IdHoSo, item.DuongDan, ct, x.Id).ConfigureAwait(false);
                        dsTam.Add((tam, item.KhoGiay));
                    }
                }

                return await ChayGiaoDichAsync(async (conn, tran) =>
                {
                    using (var cmd = new SqlCommand(sql, conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@id", SqlDbType.Int).Value = x.Id;
                        cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = x.IdHoSo;
                        GanThamSo(cmd, x);
                        int n = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                        if (n == 0)
                            throw new InvalidOperationException("Không tìm thấy văn bản cần cập nhật (có thể đã bị xoá).");
                    }

                    if (coGoPdf)
                    {
                        foreach (int idFile in dsIdFileCanGo!)
                        {
                            if (idFile <= 0) continue;
                            await HoSoFileService.XoaTrongGiaoDichAsync(conn, tran, idFile, userFile, ct).ConfigureAwait(false);
                        }
                    }

                    var dsDaLuu = new List<FileDinhKem>(dsTam.Count);
                    foreach (var item in dsTam)
                    {
                        FileDinhKem daLuu = await HoSoFileService.GhiBanGhiFileTrongGiaoDichAsync(
                            conn, tran, x.Id, x.IdHoSo, item.Tam, userFile, item.KhoGiay, ct, giuFileCu: true).ConfigureAwait(false);
                        dsDaLuu.Add(daLuu);
                    }

                    await GhiNhatKyTrongGiaoDichAsync(
                        conn, tran,
                        "Văn bản hồ sơ",
                        "Cập nhật",
                        "TBLHoSoChiTiet",
                        x.Id.ToString(),
                        $"Cập nhật văn bản '{x.TenVanBan}' thuộc HS #{x.IdHoSo}",
                        idUserThuc).ConfigureAwait(false);

                    return dsDaLuu;
                }, ct).ConfigureAwait(false);
            }
            catch
            {
                foreach (var item in dsTam)
                    HoSoFileService.XoaFileTamAnToan(item.Tam.DuongDanDich);
                throw;
            }
        }

        public Task CapNhatAsync(HoSoChiTietItem x)
        {
            return CapNhatKemFileAsync(x, null, null, null, null);
        }

        public async Task<FileDinhKem?> CapNhatKemFileAsync(
            HoSoChiTietItem x,
            string? duongDanPdfMoi,
            AutoSign.KetQuaDemTrangMotFile? ketQuaKhoGiay,
            int? idFileCanGo,
            int? idUser,
            CancellationToken ct = default)
        {
            const string sql = "sp_tHoSoBanDoChiTiet_SqlCapNhatAsync";
            int? idUserThuc = LayIdUserThaoTac(idUser);
            bool coPdfMoi = !string.IsNullOrWhiteSpace(duongDanPdfMoi);
            bool coGoPdf = !coPdfMoi && idFileCanGo.HasValue && idFileCanGo.Value > 0;
            int userFile = (coPdfMoi || coGoPdf) ? LayIdUserBatBuoc(idUserThuc) : 0;

            HoSoFileService.FilePdfTamLuu? fileTam = null;
            if (coPdfMoi)
                fileTam = await HoSoFileService.SaoChepPdfTamAsync(x.IdHoSo, duongDanPdfMoi!, ct, x.Id).ConfigureAwait(false);

            try
            {
                return await ChayGiaoDichAsync(async (conn, tran) =>
                {
                    using (var cmd = new SqlCommand(sql, conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@id", SqlDbType.Int).Value = x.Id;
                        cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = x.IdHoSo;
                        GanThamSo(cmd, x);
                        int n = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                        if (n == 0)
                            throw new InvalidOperationException("Không tìm thấy văn bản cần cập nhật (có thể đã bị xoá).");
                    }

                    FileDinhKem? fileDaLuu = null;
                    if (fileTam != null)
                    {
                        fileDaLuu = await HoSoFileService.GhiBanGhiFileTrongGiaoDichAsync(
                            conn, tran, x.Id, x.IdHoSo, fileTam, userFile, ketQuaKhoGiay, ct).ConfigureAwait(false);
                    }
                    else if (coGoPdf)
                    {
                        await HoSoFileService.XoaTrongGiaoDichAsync(
                            conn, tran, idFileCanGo!.Value, userFile, ct).ConfigureAwait(false);
                    }

                    await GhiNhatKyTrongGiaoDichAsync(
                        conn, tran,
                        "Văn bản hồ sơ",
                        "Cập nhật",
                        "TBLHoSoChiTiet",
                        x.Id.ToString(),
                        $"Cập nhật văn bản '{x.TenVanBan}' thuộc HS #{x.IdHoSo}",
                        idUserThuc).ConfigureAwait(false);

                    return fileDaLuu;
                }, ct).ConfigureAwait(false);
            }
            catch
            {
                if (fileTam != null)
                    HoSoFileService.XoaFileTamAnToan(fileTam.DuongDanDich);
                throw;
            }
        }

        public Task XoaAsync(int idChiTiet, int idHoSo, int? idUser = null)
        {
            const string sql = "sp_HoSoChiTietService_Xoa";
            int? idUserThuc = LayIdUserThaoTac(idUser);

            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                try
                {
                    using (var cmd = new SqlCommand(sql, conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@id", SqlDbType.Int).Value = idChiTiet;
                        cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = idHoSo;
                        if (idUserThuc.HasValue)
                            cmd.Parameters.Add("@user", SqlDbType.Int).Value = idUserThuc.Value;
                        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                    }
                }
                catch (SqlException ex) when (idUserThuc.HasValue && ex.Number == 8144)
                {
                    using (var cmd = new SqlCommand(sql, conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@id", SqlDbType.Int).Value = idChiTiet;
                        cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = idHoSo;
                        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                    }
                }

                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran,
                    "Văn bản hồ sơ",
                    "Xóa",
                    "TBLHoSoChiTiet",
                    idChiTiet.ToString(),
                    $"Xoá văn bản #{idChiTiet} thuộc HS #{idHoSo}",
                    idUserThuc).ConfigureAwait(false);

                return true;
            });
        }
    }
}