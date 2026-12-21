using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace UI
{

    public class ToBanDoItem
    {
        public int ToSo { get; set; }
        public int TongThua { get; set; }
        public int IdTyLe { get; set; }
        public int? IdTinhTrang { get; set; }
        public DateTime? NgayDoVe { get; set; }
        public DateTime NgayCapNhat { get; set; }
        public string GhiChu { get; set; } = string.Empty;
    }

    public class ToBanDoRow
    {
        public int Stt { get; set; }
        public int Id { get; set; }
        public string ToSo { get; set; } = string.Empty;
        public int TongThua { get; set; }
        public int IdTyLe { get; set; }
        public string TyLe { get; set; } = string.Empty;
        public DateTime? NgayDoVe { get; set; }
        public int? IdTinhTrang { get; set; }
        public string TinhTrang { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;
        public int? IdFile { get; set; }
        public string FileLocation { get; set; } = string.Empty;
        public string TenFileGoc { get; set; } = string.Empty;
        public List<FileDinhKem> DanhSachFile { get; } = new List<FileDinhKem>();

        public bool CoFile => DanhSachFile.Count > 0 || !string.IsNullOrWhiteSpace(FileLocation);

        public string TenFileHienThi
        {
            get
            {
                if (DanhSachFile.Count > 1)
                    return DanhSachFile[0].TenHienThi + " (+" + (DanhSachFile.Count - 1) + ")";
                if (DanhSachFile.Count == 1)
                    return DanhSachFile[0].TenHienThi;
                if (!string.IsNullOrWhiteSpace(TenFileGoc)) return TenFileGoc;
                if (!string.IsNullOrWhiteSpace(FileLocation)) return Path.GetFileName(FileLocation);
                return string.Empty;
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

    public class ToBanDoTongHop
    {
        public int TongTo { get; set; }
        public int TongThua { get; set; }
        public int TyLe500 { get; set; }
        public int TyLe1000 { get; set; }
        public int TyLe2000 { get; set; }
        public int TyLe5000 { get; set; }
        public int TyLe10000 { get; set; }
    }

    public class DanhMucBanDoDuLieu
    {
        public List<ToBanDoRow> DanhSach { get; } = new List<ToBanDoRow>();
        public ToBanDoTongHop TongHop { get; set; } = new ToBanDoTongHop();
    }

    public class HoSoBanDoInput
    {
        public string MaHoSo { get; set; } = string.Empty;
        public string TieuDe { get; set; } = string.Empty;
        public int IdLoaiHS { get; set; }
        public int? IdNgan { get; set; }
        public string IdDVHCCu { get; set; } = string.Empty;
        public string IdDVHC { get; set; } = string.Empty;
        public int IdPhamViCC { get; set; }
        public int IdThoiHan { get; set; }
        public int? IdHoSoBDCu { get; set; }
        public int? IdDisk { get; set; }
        public string SoDia { get; set; } = string.Empty;
        public string TapBDSo { get; set; } = string.Empty;
        public DateTime? NgayTaiLieu { get; set; }
        public DateTime? NgayDoVe { get; set; }
        public string GhiChu { get; set; } = string.Empty;
        public int? IdUser { get; set; }

        public int TongToBanDo { get; set; }
        public List<ToBanDoItem> ToBanDo { get; } = new List<ToBanDoItem>();
    }

    public class HoSoBanDoSua : HoSoBanDoInput
    {
        public int IdHoSoBD { get; set; }
        public int? IdKho { get; set; }
        public int? IdKe { get; set; }
    }

    public class TrungMaHoSoException : Exception
    {
        public TrungMaHoSoException(string ma)
            : base("Mã hồ sơ \"" + ma + "\" đã tồn tại. Vui lòng nhập mã khác.") { }
    }

    public class HoSoBanDoService : DichVuCoSo
    {
        public const int TrangThaiMoi = 1;

        private readonly string _tienTo;

        public HoSoBanDoService(string tienTo = CauHinh.TienToMaHoSo)
        {
            _tienTo = tienTo;
        }

        public Task<List<DanhMucItem>> TyLeAsync()
        {
            return DocDanhMucAsync("sp_TyLe_LayDanhSach");
        }

        public Task<List<DanhMucItem>> TinhTrangAsync()
        {
            return DocDanhMucAsync("sp_TinhTrangHS_LayDanhMuc");
        }

        private const string SqlHeader = "sp_HoSoBanDo_Them";

        private const string SqlChiTiet = "sp_HoSoBanDo_ThemDanhMuc";

        public Task<int> LuuAsync(HoSoBanDoInput x)
        {
            return ChayGiaoDichAsync<int>(async (conn, tran) =>
            {
                int idMaHs;
                using (var cmd = new SqlCommand("sp_MaHoSo_TaoMaBanDo", conn, tran) { CommandTimeout = 15, CommandType = CommandType.StoredProcedure })
                {
                    cmd.Parameters.Add("@tienTo", SqlDbType.VarChar, 20).Value = _tienTo;
                    using (var rd = await cmd.ExecuteReaderAsync())
                    {
                        await rd.ReadAsync();
                        idMaHs = rd.GetInt32(0);
                        x.MaHoSo = rd.GetString(1);
                    }
                }

                int? idUser = LayIdUserThaoTac(x.IdUser);

                int idHS;
                using (var cmd = new SqlCommand(SqlHeader, conn, tran) { CommandTimeout = 15 })
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@idMaHs", SqlDbType.Int).Value = idMaHs;
                    cmd.Parameters.Add("@loaiHS", SqlDbType.Int).Value = x.IdLoaiHS;
                    cmd.Parameters.Add("@ngan", SqlDbType.Int).Value = Db(x.IdNgan);
                    cmd.Parameters.Add("@dvhcCu", SqlDbType.VarChar, 5).Value = Db(x.IdDVHCCu);
                    cmd.Parameters.Add("@dvhc", SqlDbType.VarChar, 5).Value = Db(x.IdDVHC);
                    cmd.Parameters.Add("@tieuDe", SqlDbType.NVarChar, CauHinh.DoDaiToiDaTenHoSo).Value = x.TieuDe;
                    cmd.Parameters.Add("@tongTo", SqlDbType.Int).Value = x.TongToBanDo;
                    cmd.Parameters.Add("@ngayTL", SqlDbType.Date).Value = Db(x.NgayTaiLieu);
                    cmd.Parameters.Add("@phamVi", SqlDbType.Int).Value = x.IdPhamViCC;
                    cmd.Parameters.Add("@tapBD", SqlDbType.NVarChar, 100).Value = Db(x.TapBDSo);
                    cmd.Parameters.Add("@disk", SqlDbType.Int).Value = Db(x.IdDisk);
                    cmd.Parameters.Add("@soDia", SqlDbType.NVarChar, 50).Value = Db(x.SoDia);
                    cmd.Parameters.Add("@ngayDV", SqlDbType.Date).Value = Db(x.NgayDoVe);
                    cmd.Parameters.Add("@thoiHan", SqlDbType.Int).Value = x.IdThoiHan;
                    cmd.Parameters.Add("@hsCu", SqlDbType.Int).Value = Db(x.IdHoSoBDCu);
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = Db(x.GhiChu);
                    cmd.Parameters.Add("@user", SqlDbType.Int).Value = Db(idUser);
                    cmd.Parameters.Add("@trangThai", SqlDbType.Int).Value = TrangThaiMoi;
                    await PhamViDonVi.GanThamSoDonViAnToanAsync(cmd, SqlHeader, "@IdDonVi", PhamViDonVi.IdDonViHienTai).ConfigureAwait(false);
                    idHS = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                if (x.ToBanDo != null)
                {
                    foreach (var t in x.ToBanDo)
                    {
                        using (var cmd = new SqlCommand(SqlChiTiet, conn, tran) { CommandTimeout = 15, CommandType = CommandType.StoredProcedure })
                        {
                            cmd.Parameters.Add("@idHS", SqlDbType.Int).Value = idHS;
                            GanThamSoTo(cmd, t);
                            cmd.Parameters.Add("@user", SqlDbType.Int).Value = Db(idUser);
                            await cmd.ExecuteNonQueryAsync();
                        }
                    }
                }

                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran,
                    "Hồ sơ bản đồ",
                    "Thêm mới",
                    "TBLHoSoBanDo",
                    x.MaHoSo,
                    $"Tạo hồ sơ bản đồ {x.TieuDe} ({x.TongToBanDo} tờ)",
                    idUser);

                return idHS;
            });
        }

        public async Task<DanhMucBanDoDuLieu> DanhMucAsync(int idHoSoBD)
        {
            var kq = new DanhMucBanDoDuLieu();
            using (var conn = await MoKetNoiAsync())
            using (var cmd = new SqlCommand("sp_HoSoBanDoChiTiet_LayDanhSach", conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@idHS", SqlDbType.Int).Value = idHoSoBD;
                using (var rd = await cmd.ExecuteReaderAsync())
                {
                    int stt = 0;
                    while (await rd.ReadAsync())
                    {
                        kq.DanhSach.Add(new ToBanDoRow
                        {
                            Stt = ++stt,
                            Id = Convert.ToInt32(rd.GetValue(0)),
                            ToSo = Chu(rd, 1),
                            TongThua = SoNguyen(rd, 2) ?? 0,
                            IdTyLe = SoNguyen(rd, 3) ?? 0,
                            TyLe = Chu(rd, 4),
                            NgayDoVe = Ngay(rd, 5),
                            IdTinhTrang = SoNguyen(rd, 6),
                            TinhTrang = Chu(rd, 7),
                            GhiChu = Chu(rd, 8),
                            IdFile = rd.FieldCount > 9 ? SoNguyen(rd, 9) : null,
                            FileLocation = rd.FieldCount > 10 ? (Chu(rd, 10) ?? string.Empty) : string.Empty,
                            TenFileGoc = rd.FieldCount > 11 ? (Chu(rd, 11) ?? string.Empty) : string.Empty
                        });
                    }
                }
            }

            var fileService = new HoSoFileService();
            Dictionary<int, List<FileDinhKem>> mapFile = await fileService.LayDanhSachFileBanDoTheoHoSoAsync(idHoSoBD).ConfigureAwait(false);
            foreach (var row in kq.DanhSach)
            {
                if (mapFile.TryGetValue(row.Id, out var dsFile) && dsFile.Count > 0)
                {
                    row.GanDanhSachFile(dsFile);
                }
                else if (row.IdFile.HasValue && !string.IsNullOrWhiteSpace(row.FileLocation))
                {
                    row.CapNhatFileDinhKem(new FileDinhKem
                    {
                        IdFile = row.IdFile.Value,
                        Location = row.FileLocation,
                        TenGoc = row.TenFileGoc
                    });
                }
            }

            kq.TongHop = TinhTongHop(kq.DanhSach);
            return kq;
        }

        private static ToBanDoTongHop TinhTongHop(List<ToBanDoRow> ds)
        {
            var t = new ToBanDoTongHop { TongTo = ds.Count };
            foreach (var r in ds)
            {
                t.TongThua += r.TongThua;
                switch (MaTyLe(r.TyLe))
                {
                    case "500": t.TyLe500++; break;
                    case "1000": t.TyLe1000++; break;
                    case "2000": t.TyLe2000++; break;
                    case "5000": t.TyLe5000++; break;
                    case "10000": t.TyLe10000++; break;
                }
            }
            return t;
        }

        private static string MaTyLe(string ten)
        {
            if (string.IsNullOrWhiteSpace(ten)) return "";
            string s = ten.Replace(".", "").Replace(",", "").Replace(" ", "");
            Match m = Regex.Match(s, @"(\d+)$");
            return m.Success ? m.Groups[1].Value : "";
        }

        public Task<int> ThemToAsync(int idHoSoBD, ToBanDoItem t, int? idUser)
        {
            int? idUserThuc = LayIdUserThaoTac(idUser);
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int idTo;
                using (var cmd = new SqlCommand(SqlChiTiet, conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@idHS", SqlDbType.Int).Value = idHoSoBD;
                    GanThamSoTo(cmd, t);
                    cmd.Parameters.Add("@user", SqlDbType.Int).Value = Db(idUserThuc);
                    object id = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
                    idTo = Convert.ToInt32(id);
                }

                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran,
                    "Tờ bản đồ", "Thêm mới", "TBLHoSoBanDoChiTiet",
                    idTo.ToString(), $"Thêm tờ số {t.ToSo} vào HS bản đồ #{idHoSoBD}", idUserThuc).ConfigureAwait(false);

                return idTo;
            });
        }

        public Task CapNhatToAsync(int idTo, ToBanDoItem t)
        {
            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                using (var cmd = new SqlCommand("sp_HoSoBanDoChiTiet_CapNhat", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@id", SqlDbType.Int).Value = idTo;
                    GanThamSoTo(cmd, t);
                    await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                }

                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran,
                    "Tờ bản đồ", "Cập nhật", "TBLHoSoBanDoChiTiet",
                    idTo.ToString(), $"Cập nhật tờ số {t.ToSo}").ConfigureAwait(false);

                return true;
            });
        }

        public async Task<(int IdTo, FileDinhKem? File)> ThemToKemFileAsync(
            int idHoSoBD,
            ToBanDoItem t,
            string? duongDanDgn,
            int? idUser,
            CancellationToken ct = default)
        {
            int? idUserThuc = LayIdUserThaoTac(idUser);
            bool coFile = !string.IsNullOrWhiteSpace(duongDanDgn);
            int userFile = coFile ? LayIdUserBatBuoc(idUserThuc) : 0;

            HoSoFileService.FilePdfTamLuu? fileTam = null;
            if (coFile)
                fileTam = await HoSoFileService.SaoChepDgnTamAsync(idHoSoBD, duongDanDgn!, ct).ConfigureAwait(false);

            try
            {
                return await ChayGiaoDichAsync(async (conn, tran) =>
                {
                    int idTo;
                    using (var cmd = new SqlCommand(SqlChiTiet, conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@idHS", SqlDbType.Int).Value = idHoSoBD;
                        GanThamSoTo(cmd, t);
                        cmd.Parameters.Add("@user", SqlDbType.Int).Value = Db(idUserThuc);
                        object id = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                        idTo = Convert.ToInt32(id);
                    }

                    FileDinhKem? fileDaLuu = null;
                    if (fileTam != null)
                        fileDaLuu = await HoSoFileService.LuuFileBanDoTrongGiaoDichAsync(conn, tran, idTo, fileTam, userFile, ct).ConfigureAwait(false);

                    await GhiNhatKyTrongGiaoDichAsync(
                        conn, tran,
                        "Tờ bản đồ", "Thêm mới", "TBLHoSoBanDoChiTiet",
                        idTo.ToString(), $"Thêm tờ số {t.ToSo} vào HS bản đồ #{idHoSoBD}", idUserThuc).ConfigureAwait(false);

                    return (idTo, fileDaLuu);
                }).ConfigureAwait(false);
            }
            catch
            {
                if (fileTam != null) HoSoFileService.XoaFileTamAnToan(fileTam.DuongDanDich);
                throw;
            }
        }

        public async Task<FileDinhKem?> CapNhatToKemFileAsync(
            int idTo,
            int idHoSoBD,
            ToBanDoItem t,
            string? duongDanDgn,
            int? idFileCanGo,
            int? idUser,
            CancellationToken ct = default)
        {
            int? idUserThuc = LayIdUserThaoTac(idUser);
            bool coFile = !string.IsNullOrWhiteSpace(duongDanDgn);
            int userFile = coFile ? LayIdUserBatBuoc(idUserThuc) : 0;

            HoSoFileService.FilePdfTamLuu? fileTam = null;
            if (coFile)
                fileTam = await HoSoFileService.SaoChepDgnTamAsync(idHoSoBD, duongDanDgn!, ct).ConfigureAwait(false);

            try
            {
                return await ChayGiaoDichAsync(async (conn, tran) =>
                {
                    using (var cmd = new SqlCommand("sp_HoSoBanDoChiTiet_CapNhat", conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@id", SqlDbType.Int).Value = idTo;
                        GanThamSoTo(cmd, t);
                        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                    }

                    FileDinhKem? fileDaLuu = null;
                    if (fileTam != null)
                        fileDaLuu = await HoSoFileService.LuuFileBanDoTrongGiaoDichAsync(conn, tran, idTo, fileTam, userFile, ct).ConfigureAwait(false);
                    else if (idFileCanGo.HasValue)
                        await HoSoFileService.XoaFileBanDoTrongGiaoDichAsync(conn, tran, idFileCanGo.Value, idUserThuc, ct).ConfigureAwait(false);

                    await GhiNhatKyTrongGiaoDichAsync(
                        conn, tran,
                        "Tờ bản đồ", "Cập nhật", "TBLHoSoBanDoChiTiet",
                        idTo.ToString(), $"Cập nhật tờ số {t.ToSo}", idUserThuc).ConfigureAwait(false);

                    return fileDaLuu;
                }).ConfigureAwait(false);
            }
            catch
            {
                if (fileTam != null) HoSoFileService.XoaFileTamAnToan(fileTam.DuongDanDich);
                throw;
            }
        }

        public async Task<(int IdTo, List<FileDinhKem> Files)> ThemToKemNhieuFileAsync(
            int idHoSoBD,
            ToBanDoItem t,
            IReadOnlyList<string>? dsDuongDan,
            int? idUser,
            CancellationToken ct = default)
        {
            int? idUserThuc = LayIdUserThaoTac(idUser);
            bool coFile = dsDuongDan != null && dsDuongDan.Count > 0;
            int userFile = coFile ? LayIdUserBatBuoc(idUserThuc) : 0;

            var dsTam = new List<HoSoFileService.FilePdfTamLuu>();
            try
            {
                if (coFile)
                {
                    foreach (string duongDan in dsDuongDan!)
                    {
                        if (string.IsNullOrWhiteSpace(duongDan)) continue;
                        var tam = await HoSoFileService.SaoChepDgnTamAsync(idHoSoBD, duongDan, ct).ConfigureAwait(false);
                        dsTam.Add(tam);
                    }
                }

                return await ChayGiaoDichAsync(async (conn, tran) =>
                {
                    int idTo;
                    using (var cmd = new SqlCommand(SqlChiTiet, conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@idHS", SqlDbType.Int).Value = idHoSoBD;
                        GanThamSoTo(cmd, t);
                        cmd.Parameters.Add("@user", SqlDbType.Int).Value = Db(idUserThuc);
                        object id = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                        idTo = Convert.ToInt32(id);
                    }

                    var dsDaLuu = new List<FileDinhKem>(dsTam.Count);
                    foreach (var tam in dsTam)
                    {
                        FileDinhKem daLuu = await HoSoFileService.LuuFileBanDoTrongGiaoDichAsync(
                            conn, tran, idTo, tam, userFile, ct, giuFileCu: true).ConfigureAwait(false);
                        dsDaLuu.Add(daLuu);
                    }

                    await GhiNhatKyTrongGiaoDichAsync(
                        conn, tran,
                        "Tờ bản đồ", "Thêm mới", "TBLHoSoBanDoChiTiet",
                        idTo.ToString(), $"Thêm tờ số {t.ToSo} vào HS bản đồ #{idHoSoBD}", idUserThuc).ConfigureAwait(false);

                    return (idTo, dsDaLuu);
                }, ct).ConfigureAwait(false);
            }
            catch
            {
                foreach (var tam in dsTam)
                    HoSoFileService.XoaFileTamAnToan(tam.DuongDanDich);
                throw;
            }
        }

        public async Task<List<FileDinhKem>> CapNhatToKemNhieuFileAsync(
            int idTo,
            int idHoSoBD,
            ToBanDoItem t,
            IReadOnlyList<string>? dsDuongDanMoi,
            IReadOnlyList<int>? dsIdFileCanGo,
            int? idUser,
            CancellationToken ct = default)
        {
            int? idUserThuc = LayIdUserThaoTac(idUser);
            bool coFile = dsDuongDanMoi != null && dsDuongDanMoi.Count > 0;
            bool coGoFile = dsIdFileCanGo != null && dsIdFileCanGo.Count > 0;
            int userFile = coFile ? LayIdUserBatBuoc(idUserThuc) : 0;

            var dsTam = new List<HoSoFileService.FilePdfTamLuu>();
            try
            {
                if (coFile)
                {
                    foreach (string duongDan in dsDuongDanMoi!)
                    {
                        if (string.IsNullOrWhiteSpace(duongDan)) continue;
                        var tam = await HoSoFileService.SaoChepDgnTamAsync(idHoSoBD, duongDan, ct).ConfigureAwait(false);
                        dsTam.Add(tam);
                    }
                }

                return await ChayGiaoDichAsync(async (conn, tran) =>
                {
                    using (var cmd = new SqlCommand("sp_HoSoBanDoChiTiet_CapNhat", conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@id", SqlDbType.Int).Value = idTo;
                        GanThamSoTo(cmd, t);
                        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                    }

                    if (coGoFile)
                    {
                        foreach (int idFile in dsIdFileCanGo!)
                        {
                            if (idFile <= 0) continue;
                            await HoSoFileService.XoaFileBanDoTrongGiaoDichAsync(conn, tran, idFile, idUserThuc, ct).ConfigureAwait(false);
                        }
                    }

                    var dsDaLuu = new List<FileDinhKem>(dsTam.Count);
                    foreach (var tam in dsTam)
                    {
                        FileDinhKem daLuu = await HoSoFileService.LuuFileBanDoTrongGiaoDichAsync(
                            conn, tran, idTo, tam, userFile, ct, giuFileCu: true).ConfigureAwait(false);
                        dsDaLuu.Add(daLuu);
                    }

                    await GhiNhatKyTrongGiaoDichAsync(
                        conn, tran,
                        "Tờ bản đồ", "Cập nhật", "TBLHoSoBanDoChiTiet",
                        idTo.ToString(), $"Cập nhật tờ số {t.ToSo}", idUserThuc).ConfigureAwait(false);

                    return dsDaLuu;
                }, ct).ConfigureAwait(false);
            }
            catch
            {
                foreach (var tam in dsTam)
                    HoSoFileService.XoaFileTamAnToan(tam.DuongDanDich);
                throw;
            }
        }

        public Task XoaToAsync(int idTo)
        {
            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                using (var cmd = new SqlCommand("sp_HoSoBanDoChiTiet_Xoa", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@id", SqlDbType.Int).Value = idTo;
                    await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                }

                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran,
                    "Tờ bản đồ", "Xóa", "TBLHoSoBanDoChiTiet",
                    idTo.ToString(), $"Xóa tờ bản đồ #{idTo}").ConfigureAwait(false);

                return true;
            });
        }

        public async Task<HoSoBanDoSua> LayAsync(int idHoSoBD)
        {
            using (var conn = await MoKetNoiAsync().ConfigureAwait(false))
            using (var cmd = new SqlCommand("sp_HoSoBanDo_LayTheoId", conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = idHoSoBD;
                await PhamViDonVi.GanThamSoDonViAnToanAsync(cmd, "sp_HoSoBanDo_LayTheoId").ConfigureAwait(false);
                using (var rd = await cmd.ExecuteReaderAsync().ConfigureAwait(false))
                {
                    if (await rd.ReadAsync().ConfigureAwait(false))
                    {
                        return new HoSoBanDoSua
                        {
                            IdHoSoBD = Convert.ToInt32(rd.GetValue(0)),
                            MaHoSo = Chu(rd, 1) ?? string.Empty,
                            TapBDSo = Chu(rd, 2) ?? string.Empty,
                            TieuDe = Chu(rd, 3) ?? string.Empty,
                            IdLoaiHS = SoNguyen(rd, 4) ?? 0,
                            IdDVHCCu = Chu(rd, 5) ?? string.Empty,
                            IdDVHC = Chu(rd, 6) ?? string.Empty,
                            IdPhamViCC = SoNguyen(rd, 7) ?? 0,
                            IdThoiHan = SoNguyen(rd, 8) ?? 0,
                            IdNgan = SoNguyen(rd, 9),
                            IdKe = SoNguyen(rd, 10),
                            IdKho = SoNguyen(rd, 11),
                            SoDia = Chu(rd, 12) ?? string.Empty,
                            NgayTaiLieu = Ngay(rd, 13),
                            NgayDoVe = Ngay(rd, 14),
                            GhiChu = Chu(rd, 15) ?? string.Empty
                        };
                    }
                }
            }
            return null;
        }

        public Task CapNhatAsync(HoSoBanDoSua x)
        {
            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                HoSoBanDoSua cu = await DocBanDoCuTrongGiaoDichAsync(conn, tran, x.IdHoSoBD).ConfigureAwait(false);

                using (var cmd = new SqlCommand("sp_HoSoBanDo_CapNhat", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@idHS", SqlDbType.Int).Value = x.IdHoSoBD;
                    cmd.Parameters.Add("@loaiHS", SqlDbType.Int).Value = x.IdLoaiHS;
                    cmd.Parameters.Add("@ngan", SqlDbType.Int).Value = Db(x.IdNgan);
                    cmd.Parameters.Add("@dvhcCu", SqlDbType.VarChar, 5).Value = Db(x.IdDVHCCu);
                    cmd.Parameters.Add("@dvhc", SqlDbType.VarChar, 5).Value = Db(x.IdDVHC);
                    cmd.Parameters.Add("@tieuDe", SqlDbType.NVarChar, CauHinh.DoDaiToiDaTenHoSo).Value = x.TieuDe;
                    cmd.Parameters.Add("@ngayTL", SqlDbType.Date).Value = Db(x.NgayTaiLieu);
                    cmd.Parameters.Add("@phamVi", SqlDbType.Int).Value = x.IdPhamViCC;
                    cmd.Parameters.Add("@tapBD", SqlDbType.NVarChar, 100).Value = Db(x.TapBDSo);
                    cmd.Parameters.Add("@soDia", SqlDbType.NVarChar, 50).Value = Db(x.SoDia);
                    cmd.Parameters.Add("@ngayDV", SqlDbType.Date).Value = Db(x.NgayDoVe);
                    cmd.Parameters.Add("@thoiHan", SqlDbType.Int).Value = x.IdThoiHan;
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = Db(x.GhiChu);
                    await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                }

                string noiDungNhatKy = TaoNoiDungThayDoiBanDo(cu, x);

                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran,
                    "Hồ sơ bản đồ", "Cập nhật", "TBLHoSoBanDo",
                    x.IdHoSoBD.ToString(), noiDungNhatKy).ConfigureAwait(false);

                return true;
            });
        }

        private static async Task<HoSoBanDoSua> DocBanDoCuTrongGiaoDichAsync(SqlConnection conn, SqlTransaction tran, int idHoSoBD)
        {
            using (var cmd = new SqlCommand("sp_HoSoBanDo_LayTheoId", conn, tran)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = idHoSoBD;
                using (var rd = await cmd.ExecuteReaderAsync().ConfigureAwait(false))
                {
                    if (!await rd.ReadAsync().ConfigureAwait(false))
                        return null;

                    return new HoSoBanDoSua
                    {
                        IdHoSoBD = Convert.ToInt32(rd.GetValue(0)),
                        MaHoSo = Chu(rd, 1) ?? string.Empty,
                        TapBDSo = Chu(rd, 2) ?? string.Empty,
                        TieuDe = Chu(rd, 3) ?? string.Empty,
                        IdLoaiHS = SoNguyen(rd, 4) ?? 0,
                        IdDVHCCu = Chu(rd, 5) ?? string.Empty,
                        IdDVHC = Chu(rd, 6) ?? string.Empty,
                        IdPhamViCC = SoNguyen(rd, 7) ?? 0,
                        IdThoiHan = SoNguyen(rd, 8) ?? 0,
                        IdNgan = SoNguyen(rd, 9),
                        IdKe = SoNguyen(rd, 10),
                        IdKho = SoNguyen(rd, 11),
                        SoDia = Chu(rd, 12) ?? string.Empty,
                        NgayTaiLieu = Ngay(rd, 13),
                        NgayDoVe = Ngay(rd, 14),
                        GhiChu = Chu(rd, 15) ?? string.Empty
                    };
                }
            }
        }

        private static string TaoNoiDungThayDoiBanDo(HoSoBanDoSua cu, HoSoBanDoSua moi)
        {
            string tieuDe = $"Cập nhật HS bản đồ #{moi.IdHoSoBD}";
            if (cu == null)
                return $"{tieuDe}: {moi.TieuDe}";

            var ds = new List<string>();
            ThemThayDoiChuoi(ds, "TapBDSo", cu.TapBDSo, moi.TapBDSo);
            ThemThayDoiChuoi(ds, "TieuDe", cu.TieuDe, moi.TieuDe);
            ThemThayDoiSo(ds, "LoaiHS", cu.IdLoaiHS, moi.IdLoaiHS);
            ThemThayDoiChuoi(ds, "DVHCCu", cu.IdDVHCCu, moi.IdDVHCCu);
            ThemThayDoiChuoi(ds, "DVHC", cu.IdDVHC, moi.IdDVHC);
            ThemThayDoiSo(ds, "PhamViCC", cu.IdPhamViCC, moi.IdPhamViCC);
            ThemThayDoiSo(ds, "ThoiHan", cu.IdThoiHan, moi.IdThoiHan);
            ThemThayDoiSo(ds, "Ngan", cu.IdNgan, moi.IdNgan);
            ThemThayDoiChuoi(ds, "SoDia", cu.SoDia, moi.SoDia);
            ThemThayDoiNgay(ds, "NgayTL", cu.NgayTaiLieu, moi.NgayTaiLieu);
            ThemThayDoiNgay(ds, "NgayDV", cu.NgayDoVe, moi.NgayDoVe);
            ThemThayDoiChuoi(ds, "GhiChu", cu.GhiChu, moi.GhiChu);

            return GhepNoiDungThayDoi(tieuDe, ds);
        }

        private static void GanThamSoTo(SqlCommand cmd, ToBanDoItem t)
        {
            cmd.Parameters.Add("@toSo", SqlDbType.NVarChar, 50).Value = t.ToSo.ToString();
            cmd.Parameters.Add("@tongThua", SqlDbType.Int).Value = t.TongThua;
            cmd.Parameters.Add("@ngayDV", SqlDbType.Date).Value = Db(t.NgayDoVe);
            cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = Db(t.GhiChu);
            cmd.Parameters.Add("@tyLe", SqlDbType.TinyInt).Value = (byte)t.IdTyLe;
            cmd.Parameters.Add("@tinhTrang", SqlDbType.Int).Value = Db(t.IdTinhTrang);
        }
    }
}