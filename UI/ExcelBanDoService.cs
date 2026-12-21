using ClosedXML.Excel;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace UI
{
    public sealed class DongExcelBanDo
    {
        public int DongExcel { get; set; }
        public int SttHienThi { get; set; }
        public string ToSoGoc { get; set; } = string.Empty;
        public int ToSo { get; set; }
        public int TongThua { get; set; }
        public string TongThuaHienThi { get; set; } = string.Empty;
        public DateTime? NgayDoVe { get; set; }
        public string NgayDoVeHienThi { get; set; } = string.Empty;
        public string IdTyLeGoc { get; set; } = string.Empty;
        public int IdTyLe { get; set; }
        public string TenTyLe { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;
        public bool HopLe { get; set; }
        public string TrangThai { get; set; } = string.Empty;
    }

    public sealed class KetQuaKiemTraExcelBanDo
    {
        public string DuongDanFile { get; set; } = string.Empty;
        public string TenSheet { get; set; } = string.Empty;
        public bool DungMau { get; set; }
        public string ThongBao { get; set; } = string.Empty;
        public int DongTieuDe { get; set; }
        public List<string> CotThieu { get; } = new List<string>();
        public List<DongExcelBanDo> DanhSach { get; } = new List<DongExcelBanDo>();
        public int TongDong => DanhSach.Count;
        public int SoDongHopLe => DanhSach.Count(x => x.HopLe);
        public int SoDongLoi => DanhSach.Count(x => !x.HopLe);
    }

    public sealed class ExcelBanDoService : DichVuCoSo
    {
        private const string SpThemToBanDo = "sp_HoSoBanDo_ThemDanhMuc";

        private static readonly string[] DinhDangNgay =
        {
            "d/M/yyyy", "dd/MM/yyyy", "d/MM/yyyy", "dd/M/yyyy",
            "d-M-yyyy", "dd-MM-yyyy", "yyyy-MM-dd", "yyyy/MM/dd"
        };

        private static readonly (int Id, string Ten)[] TyLeMacDinh =
        {
            (1, "500"),
            (2, "1000"),
            (3, "2000"),
            (4, "5000"),
            (5, "10000"),
            (6, "Chưa xác định")
        };

        public static string? ChonFileExcel(string tieuDe = "Chọn file Excel danh mục tờ bản đồ")
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = tieuDe,
                Filter = "Tệp Excel (*.xlsx)|*.xlsx",
                CheckFileExists = true,
                Multiselect = false
            };

            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        public static string? ChonNoiLuuExcel(string? tenFileMacDinh = null)
        {
            string tenSach = LamSachTenFileXuat(tenFileMacDinh);
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Lưu file Excel danh mục bản đồ",
                Filter = "Tệp Excel (*.xlsx)|*.xlsx",
                DefaultExt = ".xlsx",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = tenSach
            };

            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        public static void XuatDanhMucExcel(
            string duongDanLuu,
            IEnumerable<ToBanDoRow> danhSach,
            IEnumerable<DanhMucItem>? danhMucTyLe = null,
            string? nguoiTao = null,
            DateTime? ngayXuat = null)
        {
            if (string.IsNullOrWhiteSpace(duongDanLuu))
                throw new ArgumentException("Chưa chọn đường dẫn lưu file Excel.", nameof(duongDanLuu));

            List<ToBanDoRow> items = (danhSach ?? Enumerable.Empty<ToBanDoRow>())
                .Where(x => x != null)
                .ToList();

            var (idToTen, tenToId) = TaoBangAnhXaTyLe(danhMucTyLe);

            DateTime ngay = ngayXuat ?? DateTime.Now;
            string chuoiNgay = string.Format(
                CultureInfo.InvariantCulture,
                "Ngày {0:00} Tháng {1:00} Năm {2:0000}",
                ngay.Day, ngay.Month, ngay.Year);
            string tenNguoiTao = string.IsNullOrWhiteSpace(nguoiTao)
                ? PhienDangNhap.HoTenHienThi
                : nguoiTao.Trim();

            using (var wb = new XLWorkbook())
            {
                wb.Style.Font.FontName = "Times New Roman";
                wb.Style.Font.FontSize = 13;

                IXLWorksheet ws = wb.Worksheets.Add("HOSO_KHO");

                ws.Column(1).Width = 8;
                ws.Column(2).Width = 14;
                ws.Column(3).Width = 14;
                ws.Column(4).Width = 18;
                ws.Column(5).Width = 16;
                ws.Column(6).Width = 38;

                IXLRange rTieuDe = ws.Range(1, 1, 1, 6).Merge();
                rTieuDe.FirstCell().Value = "DANH MỤC BẢN ĐỒ";
                rTieuDe.Style.Font.FontName = "Times New Roman";
                rTieuDe.Style.Font.FontSize = 16;
                rTieuDe.Style.Font.Bold = true;
                rTieuDe.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                rTieuDe.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                rTieuDe.Style.Alignment.WrapText = true;
                ws.Row(1).Height = 24;

                IXLRange rNgay = ws.Range(2, 1, 2, 6).Merge();
                rNgay.FirstCell().Value = chuoiNgay;
                rNgay.Style.Font.FontName = "Times New Roman";
                rNgay.Style.Font.FontSize = 13;
                rNgay.Style.Font.Bold = true;
                rNgay.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                rNgay.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                rNgay.Style.Alignment.WrapText = true;
                rNgay.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
                ws.Row(2).Height = 20;

                string[] tieuDeCot =
                {
                    "STT",
                    "Tờ số",
                    "Tổng thửa",
                    "Ngày đo vẽ",
                    "Tỷ lệ",
                    "Ghi chú"
                };

                for (int c = 0; c < tieuDeCot.Length; c++)
                    ws.Cell(3, c + 1).Value = tieuDeCot[c];

                IXLRange rHeader = ws.Range(3, 1, 3, 6);
                rHeader.Style.Font.FontName = "Times New Roman";
                rHeader.Style.Font.FontSize = 13;
                rHeader.Style.Font.Bold = true;
                rHeader.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                rHeader.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                rHeader.Style.Alignment.WrapText = true;
                rHeader.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                rHeader.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                ws.Row(3).Height = 28;

                int row = 4;
                for (int i = 0; i < items.Count; i++)
                {
                    ToBanDoRow x = items[i];
                    string toSo = (x.ToSo ?? string.Empty).Trim();
                    string ngayText = x.NgayDoVe.HasValue
                        ? x.NgayDoVe.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                        : string.Empty;
                    string ghiChu = (x.GhiChu ?? string.Empty).Trim();

                    int? idTyLe = ChuyenTenTyLeSangId(x.TyLe, x.IdTyLe, idToTen, tenToId);

                    ws.Cell(row, 1).Value = i + 1;

                    IXLCell cToSo = ws.Cell(row, 2);
                    cToSo.Style.NumberFormat.Format = "@";
                    cToSo.Value = toSo;

                    ws.Cell(row, 3).Value = x.TongThua;

                    IXLCell cNgay = ws.Cell(row, 4);
                    cNgay.Style.NumberFormat.Format = "@";
                    cNgay.Value = ngayText;

                    IXLCell cTyLe = ws.Cell(row, 5);
                    if (idTyLe.HasValue)
                        cTyLe.Value = idTyLe.Value;
                    else
                        cTyLe.Value = string.Empty;

                    IXLCell cGhiChu = ws.Cell(row, 6);
                    cGhiChu.Value = ghiChu;

                    IXLRange rDong = ws.Range(row, 1, row, 6);
                    rDong.Style.Font.FontName = "Times New Roman";
                    rDong.Style.Font.FontSize = 13;
                    rDong.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    rDong.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    rDong.Style.Alignment.WrapText = true;
                    rDong.Style.Border.OutsideBorder = XLBorderStyleValues.Dotted;
                    rDong.Style.Border.InsideBorder = XLBorderStyleValues.Dotted;

                    cGhiChu.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

                    int soDong = Math.Max(1, UocLuongSoDong(ghiChu, 34));
                    ws.Row(row).Height = Math.Max(20, soDong * 17.5);

                    row++;
                }

                int rTong = row + 1;
                IXLRange rTongTrai = ws.Range(rTong, 1, rTong, 4).Merge();
                rTongTrai.FirstCell().Value = $"TỔNG DANH SÁCH: {items.Count} Hồ sơ";
                ApDungStyleChanTrang(rTongTrai);

                IXLRange rTongPhai = ws.Range(rTong, 5, rTong, 6).Merge();
                rTongPhai.FirstCell().Value = chuoiNgay;
                ApDungStyleChanTrang(rTongPhai);
                ws.Row(rTong).Height = 20;

                IXLRange rNguoiTao = ws.Range(rTong + 2, 5, rTong + 2, 6).Merge();
                rNguoiTao.FirstCell().Value = "Người tạo";
                ApDungStyleChanTrang(rNguoiTao);
                ws.Row(rTong + 2).Height = 20;

                IXLRange rTenNguoiTao = ws.Range(rTong + 7, 5, rTong + 7, 6).Merge();
                rTenNguoiTao.FirstCell().Value = tenNguoiTao;
                ApDungStyleChanTrang(rTenNguoiTao);
                ws.Row(rTong + 7).Height = 20;

                ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
                ws.PageSetup.PageOrientation = XLPageOrientation.Portrait;
                ws.PageSetup.FitToPages(1, 0);
                ws.PageSetup.CenterHorizontally = true;
                ws.PageSetup.SetRowsToRepeatAtTop(3, 3);

                wb.SaveAs(duongDanLuu);
            }
        }

        public static KetQuaKiemTraExcelBanDo KiemTraVaDocFile(
            string duongDan,
            IEnumerable<DanhMucItem>? danhMucTyLe = null)
        {
            var kq = new KetQuaKiemTraExcelBanDo { DuongDanFile = duongDan ?? string.Empty };

            if (string.IsNullOrWhiteSpace(duongDan) || !File.Exists(duongDan))
            {
                kq.DungMau = false;
                kq.ThongBao = "Không tìm thấy file Excel đã chọn.";
                return kq;
            }

            if (!string.Equals(Path.GetExtension(duongDan), ".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                kq.DungMau = false;
                kq.ThongBao = "Chỉ hỗ trợ định dạng Excel .xlsx.";
                return kq;
            }

            var (idToTen, _) = TaoBangAnhXaTyLe(danhMucTyLe);

            try
            {
                using (var fs = new FileStream(duongDan, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var wb = new XLWorkbook(fs))
                {
                    if (wb.Worksheets.Count == 0)
                    {
                        kq.DungMau = false;
                        kq.ThongBao = "File Excel không có sheet dữ liệu nào.";
                        return kq;
                    }

                    IXLWorksheet ws = wb.Worksheets.First();
                    kq.TenSheet = ws.Name;

                    var rangeUsed = ws.RangeUsed();
                    if (rangeUsed == null)
                    {
                        kq.DungMau = false;
                        kq.ThongBao = "Sheet '" + ws.Name + "' không có dữ liệu.";
                        return kq;
                    }

                    int dongDau = rangeUsed.FirstRow().RowNumber();
                    int dongCuoi = rangeUsed.LastRow().RowNumber();
                    int cotDau = rangeUsed.FirstColumn().ColumnNumber();
                    int cotCuoi = rangeUsed.LastColumn().ColumnNumber();

                    int dongHeader = -1;
                    Dictionary<string, int>? anhXaCot = null;
                    int toiDaQuet = Math.Min(dongCuoi, dongDau + 10);
                    int soCotKhopTotNhat = -1;
                    Dictionary<string, int>? anhXaTotNhat = null;

                    for (int r = dongDau; r <= toiDaQuet; r++)
                    {
                        var map = TimAnhXaCot(ws, r, cotDau, cotCuoi);
                        if (map.Count > soCotKhopTotNhat)
                        {
                            soCotKhopTotNhat = map.Count;
                            anhXaTotNhat = map;
                            dongHeader = r;
                        }
                        if (map.Count == 5)
                        {
                            anhXaCot = map;
                            dongHeader = r;
                            break;
                        }
                    }

                    if (anhXaCot == null)
                    {
                        KiemTraCotThieu(anhXaTotNhat ?? new Dictionary<string, int>(), kq.CotThieu);
                        kq.DungMau = false;
                        kq.ThongBao = "File không đúng mẫu. Thiếu cột: " + string.Join(", ", kq.CotThieu) + ".";
                        return kq;
                    }

                    kq.DungMau = true;
                    kq.DongTieuDe = dongHeader;

                    int colToSo = anhXaCot["ToSo"];
                    int colTongThua = anhXaCot["TongThua"];
                    int colNgay = anhXaCot["NgayDoVe"];
                    int colTyLe = anhXaCot["TyLe"];
                    int colGhiChu = anhXaCot["GhiChu"];

                    int sttHienThi = 0;
                    for (int r = dongHeader + 1; r <= dongCuoi; r++)
                    {
                        string oDau = ChuanHoaTieuDe(DocChuoiO(ws.Cell(r, 1)));
                        if (oDau.StartsWith("tong danh sach", StringComparison.Ordinal))
                            break;

                        string toSoText = DocChuoiO(ws.Cell(r, colToSo));
                        string tongThuaText = DocChuoiO(ws.Cell(r, colTongThua));
                        var ngayCell = ws.Cell(r, colNgay);
                        string ngayText = DocChuoiO(ngayCell);
                        string tyLeText = DocChuoiO(ws.Cell(r, colTyLe));
                        string ghiChu = CatChuoi(DocChuoiO(ws.Cell(r, colGhiChu)), 500);

                        if (string.IsNullOrWhiteSpace(toSoText)
                            && string.IsNullOrWhiteSpace(tongThuaText)
                            && string.IsNullOrWhiteSpace(ngayText)
                            && string.IsNullOrWhiteSpace(tyLeText)
                            && string.IsNullOrWhiteSpace(ghiChu))
                        {
                            continue;
                        }

                        var loiDong = new List<string>();

                        int toSo = 0;
                        if (string.IsNullOrWhiteSpace(toSoText)
                            || !int.TryParse(toSoText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out toSo)
                            || toSo <= 0)
                        {
                            loiDong.Add("Tờ số phải là số nguyên dương");
                        }

                        int tongThua = 0;
                        if (!string.IsNullOrWhiteSpace(tongThuaText))
                        {
                            string sachThua = tongThuaText.Replace(".", string.Empty).Replace(",", string.Empty).Trim();
                            if (!int.TryParse(sachThua, NumberStyles.Integer, CultureInfo.InvariantCulture, out tongThua) || tongThua < 0)
                                loiDong.Add("Tổng thửa không hợp lệ");
                        }

                        DateTime? ngayDoVe = null;
                        string ngayHienThi = string.Empty;
                        if (!string.IsNullOrWhiteSpace(ngayText) || !ngayCell.IsEmpty())
                        {
                            if (ThuDocNgay(ngayCell, ngayText, out DateTime? ngayDoc))
                            {
                                ngayDoVe = ngayDoc;
                                ngayHienThi = ngayDoVe.HasValue
                                    ? ngayDoVe.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                                    : string.Empty;
                            }
                            else
                            {
                                ngayHienThi = ngayText;
                                loiDong.Add("Ngày đo vẽ không hợp lệ");
                            }
                        }

                        int idTyLe = 0;
                        string tenTyLe = string.Empty;
                        if (string.IsNullOrWhiteSpace(tyLeText)
                            || !int.TryParse(tyLeText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out idTyLe)
                            || !idToTen.TryGetValue(idTyLe, out string? tenTim))
                        {
                            loiDong.Add("ID tỷ lệ không hợp lệ");
                        }
                        else
                        {
                            tenTyLe = tenTim;
                        }

                        kq.DanhSach.Add(new DongExcelBanDo
                        {
                            DongExcel = r,
                            SttHienThi = ++sttHienThi,
                            ToSoGoc = toSoText,
                            ToSo = toSo,
                            TongThua = tongThua,
                            TongThuaHienThi = tongThuaText,
                            NgayDoVe = ngayDoVe,
                            NgayDoVeHienThi = ngayHienThi,
                            IdTyLeGoc = tyLeText,
                            IdTyLe = idTyLe,
                            TenTyLe = tenTyLe,
                            GhiChu = ghiChu,
                            HopLe = loiDong.Count == 0,
                            TrangThai = loiDong.Count == 0 ? "Hợp lệ" : string.Join("; ", loiDong)
                        });
                    }

                    if (kq.TongDong == 0)
                        kq.ThongBao = "Đúng mẫu cột nhưng chưa có dòng dữ liệu nào bên dưới dòng tiêu đề.";
                    else if (kq.SoDongLoi == 0)
                        kq.ThongBao = $"Đúng mẫu · {kq.SoDongHopLe}/{kq.TongDong} dòng hợp lệ (Sheet: {kq.TenSheet}).";
                    else
                        kq.ThongBao = $"Đúng mẫu · {kq.SoDongHopLe} dòng hợp lệ, {kq.SoDongLoi} dòng lỗi (Sheet: {kq.TenSheet}).";

                    return kq;
                }
            }
            catch (Exception ex)
            {
                kq.DungMau = false;
                kq.ThongBao = "Không đọc được file Excel: " + ex.Message;
                return kq;
            }
        }

        public async Task<int> NhapKhauAsync(
            int idHoSoBD,
            IEnumerable<DongExcelBanDo> danhSach,
            int? idUser,
            CancellationToken ct = default)
        {
            if (idHoSoBD <= 0)
                throw new ArgumentOutOfRangeException(nameof(idHoSoBD), "Mã hồ sơ bản đồ không hợp lệ.");

            List<DongExcelBanDo> dongHopLe = (danhSach ?? Enumerable.Empty<DongExcelBanDo>())
                .Where(x => x != null && x.HopLe && x.ToSo > 0 && x.IdTyLe > 0)
                .ToList();

            if (dongHopLe.Count == 0)
                throw new InvalidOperationException("Không có dòng hợp lệ nào để nhập khẩu.");

            int? idUserThuc = LayIdUserThaoTac(idUser);

            return await ChayGiaoDichAsync(async (conn, tran) =>
            {
                int dem = 0;
                foreach (DongExcelBanDo d in dongHopLe)
                {
                    ct.ThrowIfCancellationRequested();

                    using (var cmd = new SqlCommand(SpThemToBanDo, conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@idHS", SqlDbType.Int).Value = idHoSoBD;
                        cmd.Parameters.Add("@toSo", SqlDbType.NVarChar, 50).Value = d.ToSo.ToString(CultureInfo.InvariantCulture);
                        cmd.Parameters.Add("@tongThua", SqlDbType.Int).Value = d.TongThua;
                        cmd.Parameters.Add("@ngayDV", SqlDbType.Date).Value = Db(d.NgayDoVe);
                        cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = Db(NhapLieu.NullNeuRong(d.GhiChu));
                        cmd.Parameters.Add("@tyLe", SqlDbType.TinyInt).Value = (byte)d.IdTyLe;
                        cmd.Parameters.Add("@tinhTrang", SqlDbType.Int).Value = DBNull.Value;
                        cmd.Parameters.Add("@user", SqlDbType.Int).Value = Db(idUserThuc);

                        await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                        dem++;
                    }
                }

                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran,
                    "Tờ bản đồ",
                    "Nhập khẩu Excel",
                    "TBLHoSoBanDoChiTiet",
                    idHoSoBD.ToString(CultureInfo.InvariantCulture),
                    $"Nhập khẩu {dem} tờ bản đồ từ Excel vào HS bản đồ #{idHoSoBD}",
                    idUserThuc).ConfigureAwait(false);

                return dem;
            }, ct).ConfigureAwait(false);
        }

        public static string? ChuyenIdTyLeSangTen(int idTyLe, IEnumerable<DanhMucItem>? danhMucTyLe = null)
        {
            var (idToTen, _) = TaoBangAnhXaTyLe(danhMucTyLe);
            return idToTen.TryGetValue(idTyLe, out string? ten) ? ten : null;
        }

        public static int? ChuyenTenTyLeSangId(
            string? tenTyLe,
            int idDuPhong = 0,
            IEnumerable<DanhMucItem>? danhMucTyLe = null)
        {
            var (idToTen, tenToId) = TaoBangAnhXaTyLe(danhMucTyLe);
            return ChuyenTenTyLeSangId(tenTyLe, idDuPhong, idToTen, tenToId);
        }

        private static int? ChuyenTenTyLeSangId(
            string? tenTyLe,
            int idDuPhong,
            Dictionary<int, string> idToTen,
            Dictionary<string, int> tenToId)
        {
            if (!string.IsNullOrWhiteSpace(tenTyLe))
            {
                string norm = ChuanHoaTieuDe(tenTyLe);
                if (tenToId.TryGetValue(norm, out int id))
                    return id;

                string chiSo = Regex.Replace(tenTyLe, @"[^\d]", string.Empty);
                if (!string.IsNullOrEmpty(chiSo))
                {
                    if (chiSo.StartsWith("1", StringComparison.Ordinal) && chiSo.Length > 3 && tenToId.TryGetValue(chiSo.Substring(1), out int idSau))
                        return idSau;
                    if (tenToId.TryGetValue(chiSo, out int idSo))
                        return idSo;
                }
            }

            if (idDuPhong > 0 && idToTen.ContainsKey(idDuPhong))
                return idDuPhong;

            return null;
        }

        private static (Dictionary<int, string> IdToTen, Dictionary<string, int> TenToId) TaoBangAnhXaTyLe(IEnumerable<DanhMucItem>? danhMucTyLe)
        {
            var idToTen = new Dictionary<int, string>();
            var tenToId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            bool coDuLieu = false;
            if (danhMucTyLe != null)
            {
                foreach (DanhMucItem item in danhMucTyLe)
                {
                    if (item == null || item.Id <= 0 || string.IsNullOrWhiteSpace(item.Ten)) continue;
                    string ten = item.Ten.Trim();
                    idToTen[item.Id] = ten;
                    tenToId[ChuanHoaTieuDe(ten)] = item.Id;
                    coDuLieu = true;
                }
            }

            if (!coDuLieu)
            {
                foreach (var (id, ten) in TyLeMacDinh)
                {
                    idToTen[id] = ten;
                    tenToId[ChuanHoaTieuDe(ten)] = id;
                }
            }

            return (idToTen, tenToId);
        }

        private static Dictionary<string, int> TimAnhXaCot(IXLWorksheet ws, int row, int cotDau, int cotCuoi)
        {
            var map = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int c = cotDau; c <= cotCuoi; c++)
            {
                string norm = ChuanHoaTieuDe(DocChuoiO(ws.Cell(row, c)));
                if (string.IsNullOrEmpty(norm)) continue;

                if (!map.ContainsKey("ToSo") && (norm == "to so" || norm.Contains("to so")))
                    map["ToSo"] = c;
                else if (!map.ContainsKey("TongThua") && norm.Contains("tong thua"))
                    map["TongThua"] = c;
                else if (!map.ContainsKey("NgayDoVe") && norm.Contains("ngay do ve"))
                    map["NgayDoVe"] = c;
                else if (!map.ContainsKey("TyLe") && norm.Contains("ty le"))
                    map["TyLe"] = c;
                else if (!map.ContainsKey("GhiChu") && norm.Contains("ghi chu"))
                    map["GhiChu"] = c;
            }
            return map;
        }

        private static void KiemTraCotThieu(Dictionary<string, int> map, List<string> cotThieu)
        {
            if (!map.ContainsKey("ToSo")) cotThieu.Add("Tờ số");
            if (!map.ContainsKey("TongThua")) cotThieu.Add("Tổng thửa");
            if (!map.ContainsKey("NgayDoVe")) cotThieu.Add("Ngày đo vẽ");
            if (!map.ContainsKey("TyLe")) cotThieu.Add("Tỷ lệ");
            if (!map.ContainsKey("GhiChu")) cotThieu.Add("Ghi chú");
        }

        private static void ApDungStyleChanTrang(IXLRange range)
        {
            range.Style.Font.FontName = "Times New Roman";
            range.Style.Font.FontSize = 13;
            range.Style.Font.Bold = true;
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            range.Style.Alignment.WrapText = true;
        }

        private static int UocLuongSoDong(string text, int kyTuMoiDong)
        {
            if (string.IsNullOrEmpty(text) || kyTuMoiDong <= 0)
                return 1;

            string[] doan = text.Replace("\r\n", "\n").Split('\n');
            int tong = 0;
            foreach (string d in doan)
            {
                int len = d.Trim().Length;
                tong += len == 0 ? 1 : (int)Math.Ceiling((double)len / kyTuMoiDong);
            }
            return Math.Max(1, tong);
        }

        private static string LamSachTenFileXuat(string? tenFile)
        {
            string macDinh = "DanhMucBanDo_" + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".xlsx";
            if (string.IsNullOrWhiteSpace(tenFile))
                return macDinh;

            char[] cam = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(tenFile.Length);
            foreach (char c in tenFile.Trim())
                sb.Append(Array.IndexOf(cam, c) >= 0 ? '_' : c);

            string kq = sb.ToString().Trim('_', '.');
            if (string.IsNullOrWhiteSpace(kq))
                return macDinh;

            if (!kq.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                kq += ".xlsx";

            return kq;
        }

        private static string DocChuoiO(IXLCell cell)
        {
            if (cell == null || cell.IsEmpty())
                return string.Empty;

            string raw;
            try
            {
                raw = cell.GetFormattedString();
                if (string.IsNullOrWhiteSpace(raw))
                    raw = cell.GetString();
            }
            catch
            {
                raw = cell.Value.ToString();
            }

            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            raw = raw.Replace("_x000D_", " ").Replace("\r", " ").Replace("\n", " ");
            return Regex.Replace(raw, @"\s+", " ").Trim();
        }

        private static bool ThuDocNgay(IXLCell cell, string text, out DateTime? ngay)
        {
            ngay = null;
            if (cell != null && cell.DataType == XLDataType.DateTime)
            {
                ngay = cell.GetDateTime().Date;
                return true;
            }

            if (cell != null && cell.DataType == XLDataType.Number)
            {
                double serial = cell.GetDouble();
                if (serial > 1 && serial < 100000)
                {
                    try
                    {
                        ngay = DateTime.FromOADate(serial).Date;
                        return true;
                    }
                    catch
                    {
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(text))
                return true;

            if (DateTime.TryParseExact(text.Trim(), DinhDangNgay, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d1))
            {
                ngay = d1.Date;
                return true;
            }

            if (DateTime.TryParse(text.Trim(), new CultureInfo("vi-VN"), DateTimeStyles.None, out DateTime d2))
            {
                ngay = d2.Date;
                return true;
            }

            return false;
        }

        private static string ChuanHoaTieuDe(string s)
        {
            if (string.IsNullOrWhiteSpace(s))
                return string.Empty;

            string norm = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(norm.Length);
            foreach (char ch in norm)
            {
                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark) continue;

                char c = ch;
                if (c == 'đ') c = 'd';
                else if (c == 'Đ') c = 'd';
                else c = char.ToLowerInvariant(c);

                sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
            }

            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        private static string CatChuoi(string s, int toiDa)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Length <= toiDa ? s : s.Substring(0, toiDa);
        }
    }
}
