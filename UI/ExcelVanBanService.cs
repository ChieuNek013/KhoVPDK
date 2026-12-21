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
    public sealed class DongExcelVanBan
    {
        public int DongExcel { get; set; }
        public int SttHienThi { get; set; }
        public string SoKyHieu { get; set; } = string.Empty;
        public DateTime? NgayVanBan { get; set; }
        public string NgayVanBanHienThi { get; set; } = string.Empty;
        public string TenVanBan { get; set; } = string.Empty;
        public string TrichYeu { get; set; } = string.Empty;
        public string TacGia { get; set; } = string.Empty;
        public string ToSoGoc { get; set; } = string.Empty;
        public int? SoTrangVB { get; set; }
        public string GhiChu { get; set; } = string.Empty;
        public bool HopLe { get; set; }
        public string TrangThai { get; set; } = string.Empty;
    }

    public sealed class KetQuaKiemTraExcel
    {
        public string DuongDanFile { get; set; } = string.Empty;
        public string TenSheet { get; set; } = string.Empty;
        public bool DungMau { get; set; }
        public string ThongBao { get; set; } = string.Empty;
        public int DongTieuDe { get; set; }
        public List<string> CotThieu { get; } = new List<string>();
        public List<DongExcelVanBan> DanhSach { get; } = new List<DongExcelVanBan>();
        public int TongDong => DanhSach.Count;
        public int SoDongHopLe => DanhSach.Count(x => x.HopLe);
        public int SoDongLoi => DanhSach.Count(x => !x.HopLe);
    }

    public sealed class ExcelVanBanService : DichVuCoSo
    {
        private const string SpThemMucLuc = "sp_tHoSoBanDoChiTiet_ThemMuclucHS";

        private static readonly string[] DinhDangNgay =
        {
            "d/M/yyyy", "dd/MM/yyyy", "d/MM/yyyy", "dd/M/yyyy",
            "d-M-yyyy", "dd-MM-yyyy", "yyyy-MM-dd", "yyyy/MM/dd"
        };

        private static readonly Regex RegexKhoangTrang = new Regex(@"^\s*(\d+)\s*[-–—]\s*(\d+)\s*$", RegexOptions.Compiled);
        private static readonly Regex RegexSoDon = new Regex(@"^\s*(\d+)\s*$", RegexOptions.Compiled);

        public static string? ChonFileExcel(string tieuDe = "Chọn file Excel mục lục văn bản")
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

        public static bool KiemTraTenFileTrungSoHoSo(string? duongDan, string? soHoSo)
        {
            if (string.IsNullOrWhiteSpace(duongDan) || string.IsNullOrWhiteSpace(soHoSo))
                return false;

            string tenFile = Path.GetFileNameWithoutExtension(duongDan).Trim();
            string soChuan = soHoSo.Trim();
            return string.Equals(tenFile, soChuan, StringComparison.OrdinalIgnoreCase);
        }

        public static string? ChonNoiLuuExcel(string? tenFileMacDinh = null)
        {
            string tenSach = LamSachTenFileXuat(tenFileMacDinh);
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Lưu file Excel mục lục hồ sơ",
                Filter = "Tệp Excel (*.xlsx)|*.xlsx",
                DefaultExt = ".xlsx",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = tenSach
            };

            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        public static void XuatMucLucExcel(
            string duongDanLuu,
            IEnumerable<HoSoChiTietItem> danhSach,
            string? nguoiTao = null,
            DateTime? ngayXuat = null)
        {
            if (string.IsNullOrWhiteSpace(duongDanLuu))
                throw new ArgumentException("Chưa chọn đường dẫn lưu file Excel.", nameof(duongDanLuu));

            List<HoSoChiTietItem> items = (danhSach ?? Enumerable.Empty<HoSoChiTietItem>())
                .Where(x => x != null)
                .ToList();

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

                ws.Column(1).Width = 6.5;
                ws.Column(2).Width = 32.5;
                ws.Column(3).Width = 22.5;
                ws.Column(4).Width = 36;
                ws.Column(5).Width = 36;
                ws.Column(6).Width = 9.5;
                ws.Column(7).Width = 14;

                IXLRange rTieuDe = ws.Range(1, 1, 1, 7).Merge();
                rTieuDe.FirstCell().Value = "MỤC LỤC HỒ SƠ";
                rTieuDe.Style.Font.FontName = "Times New Roman";
                rTieuDe.Style.Font.FontSize = 16;
                rTieuDe.Style.Font.Bold = true;
                rTieuDe.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                rTieuDe.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                rTieuDe.Style.Alignment.WrapText = true;
                ws.Row(1).Height = 24;

                IXLRange rNgay = ws.Range(2, 1, 2, 7).Merge();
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
                    "Số TT",
                    "Số, ký hiệu văn bản",
                    "Ngày tháng năm văn bản",
                    "Tên loại và trích yếu nội dung văn bản",
                    "Tác giả văn bản",
                    "Tờ số/\r\nTrang số",
                    "Ghi chú"
                };

                for (int c = 0; c < tieuDeCot.Length; c++)
                {
                    IXLCell cell = ws.Cell(3, c + 1);
                    cell.Value = tieuDeCot[c];
                }
                IXLRange rHeader = ws.Range(3, 1, 3, 7);
                rHeader.Style.Font.FontName = "Times New Roman";
                rHeader.Style.Font.FontSize = 12;
                rHeader.Style.Font.Bold = true;
                rHeader.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                rHeader.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                rHeader.Style.Alignment.WrapText = true;
                rHeader.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                rHeader.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                ws.Row(3).Height = 34;

                int row = 4;
                int toBatDau = 1;
                for (int i = 0; i < items.Count; i++)
                {
                    HoSoChiTietItem x = items[i];
                    string soKyHieu = (x.SoKyHieu ?? string.Empty).Trim();
                    string ngayText = x.NgayVanBan.HasValue
                        ? x.NgayVanBan.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                        : string.Empty;
                    string trichYeu = string.IsNullOrWhiteSpace(x.TrichYeu)
                        ? (x.TenVanBan ?? string.Empty).Trim()
                        : x.TrichYeu.Trim();
                    string tacGia = (x.TacGia ?? string.Empty).Trim();
                    string ghiChu = (x.GhiChu ?? string.Empty).Trim();

                    string toSoText = string.Empty;
                    if (x.SoTrangVB.HasValue && x.SoTrangVB.Value > 0)
                    {
                        int soTrang = x.SoTrangVB.Value;
                        int toKetThuc = toBatDau + soTrang - 1;
                        toSoText = soTrang == 1
                            ? toBatDau.ToString("00", CultureInfo.InvariantCulture)
                            : toBatDau.ToString("00", CultureInfo.InvariantCulture) + "-" + toKetThuc.ToString("00", CultureInfo.InvariantCulture);
                        toBatDau = toKetThuc + 1;
                    }

                    ws.Cell(row, 1).Value = i + 1;

                    IXLCell cSkh = ws.Cell(row, 2);
                    cSkh.Style.NumberFormat.Format = "@";
                    cSkh.Value = soKyHieu;

                    IXLCell cNgay = ws.Cell(row, 3);
                    cNgay.Style.NumberFormat.Format = "@";
                    cNgay.Value = ngayText;

                    IXLCell cTrichYeu = ws.Cell(row, 4);
                    cTrichYeu.Value = trichYeu;

                    IXLCell cTacGia = ws.Cell(row, 5);
                    cTacGia.Value = tacGia;

                    IXLCell cToSo = ws.Cell(row, 6);
                    cToSo.Style.NumberFormat.Format = "@";
                    cToSo.Value = toSoText;

                    IXLCell cGhiChu = ws.Cell(row, 7);
                    cGhiChu.Value = ghiChu;

                    IXLRange rDong = ws.Range(row, 1, row, 7);
                    rDong.Style.Font.FontName = "Times New Roman";
                    rDong.Style.Font.FontSize = 13;
                    rDong.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    rDong.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    rDong.Style.Alignment.WrapText = true;
                    rDong.Style.Border.OutsideBorder = XLBorderStyleValues.Dotted;
                    rDong.Style.Border.InsideBorder = XLBorderStyleValues.Dotted;

                    cTrichYeu.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    cTacGia.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    cGhiChu.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

                    int soDong = Math.Max(1, UocLuongSoDong(trichYeu, 34));
                    soDong = Math.Max(soDong, UocLuongSoDong(tacGia, 34));
                    soDong = Math.Max(soDong, UocLuongSoDong(soKyHieu, 28));
                    soDong = Math.Max(soDong, UocLuongSoDong(ghiChu, 12));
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
                ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
                ws.PageSetup.FitToPages(1, 0);
                ws.PageSetup.CenterHorizontally = true;
                ws.PageSetup.SetRowsToRepeatAtTop(3, 3);

                wb.SaveAs(duongDanLuu);
            }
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
            string macDinh = "MucLucHoSo_" + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".xlsx";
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

        public static KetQuaKiemTraExcel KiemTraVaDocFile(string duongDan)
        {
            var kq = new KetQuaKiemTraExcel { DuongDanFile = duongDan ?? string.Empty };

            if (string.IsNullOrWhiteSpace(duongDan) || !File.Exists(duongDan))
            {
                kq.DungMau = false;
                kq.ThongBao = "Không tìm thấy file Excel đã chọn.";
                return kq;
            }

            string ext = Path.GetExtension(duongDan);
            if (!string.Equals(ext, ".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                kq.DungMau = false;
                kq.ThongBao = "Chỉ hỗ trợ định dạng Excel .xlsx.";
                return kq;
            }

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
                        if (map.Count == 6)
                        {
                            anhXaCot = map;
                            dongHeader = r;
                            break;
                        }
                    }

                    if (anhXaCot == null)
                    {
                        var mapDung = anhXaTotNhat ?? new Dictionary<string, int>();
                        KiemTraCotThieu(mapDung, kq.CotThieu);
                        kq.DungMau = false;
                        kq.ThongBao = "File không đúng mẫu " ;
                        return kq;
                    }

                    kq.DungMau = true;
                    kq.DongTieuDe = dongHeader;

                    int colSoKyHieu = anhXaCot["SoKyHieu"];
                    int colNgay = anhXaCot["NgayVanBan"];
                    int colTrichYeu = anhXaCot["TrichYeu"];
                    int colTacGia = anhXaCot["TacGia"];
                    int colToSo = anhXaCot["ToSo"];
                    int colGhiChu = anhXaCot["GhiChu"];

                    int sttHienThi = 0;
                    for (int r = dongHeader + 1; r <= dongCuoi; r++)
                    {
                        string oDau = ChuanHoaTieuDe(DocChuoiO(ws.Cell(r, 1)));
                        if (oDau.StartsWith("tong danh sach", StringComparison.Ordinal))
                            break;

                        string soKyHieu = CatChuoi(DocChuoiO(ws.Cell(r, colSoKyHieu)), 100);
                        string trichYeu = CatChuoi(DocChuoiO(ws.Cell(r, colTrichYeu)), 1000);
                        string tacGia = CatChuoi(DocChuoiO(ws.Cell(r, colTacGia)), 250);
                        string toSoGoc = DocChuoiO(ws.Cell(r, colToSo));
                        string ghiChu = CatChuoi(DocChuoiO(ws.Cell(r, colGhiChu)), 500);
                        var ngayCell = ws.Cell(r, colNgay);
                        string ngayChuoi = DocChuoiO(ngayCell);

                        if (string.IsNullOrWhiteSpace(soKyHieu)
                            && string.IsNullOrWhiteSpace(ngayChuoi)
                            && string.IsNullOrWhiteSpace(trichYeu)
                            && string.IsNullOrWhiteSpace(tacGia)
                            && string.IsNullOrWhiteSpace(toSoGoc)
                            && string.IsNullOrWhiteSpace(ghiChu))
                        {
                            continue;
                        }

                        var loiDong = new List<string>();

                        DateTime? ngayVB = null;
                        string ngayHienThi = string.Empty;
                        if (!string.IsNullOrWhiteSpace(ngayChuoi) || !ngayCell.IsEmpty())
                        {
                            if (ThuDocNgay(ngayCell, ngayChuoi, out DateTime? ngayDoc))
                            {
                                ngayVB = ngayDoc;
                                ngayHienThi = ngayVB.HasValue
                                    ? ngayVB.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                                    : string.Empty;
                            }
                            else
                            {
                                ngayHienThi = ngayChuoi;
                                loiDong.Add("Ngày VB không hợp lệ");
                            }
                        }

                        if (string.IsNullOrWhiteSpace(trichYeu))
                        {
                            loiDong.Add("Thiếu tên loại và trích yếu");
                        }

                        int? soTrang = null;
                        if (!string.IsNullOrWhiteSpace(toSoGoc))
                        {
                            if (ThuTinhSoTrang(toSoGoc, out int? soTinh))
                            {
                                soTrang = soTinh;
                            }
                            else
                            {
                                loiDong.Add("Tờ số/Trang số không hợp lệ");
                            }
                        }

                        string tenHienThi = !string.IsNullOrWhiteSpace(soKyHieu)
                            ? soKyHieu
                            : (trichYeu.Length <= 80 ? trichYeu : trichYeu.Substring(0, 80) + "...");

                        kq.DanhSach.Add(new DongExcelVanBan
                        {
                            DongExcel = r,
                            SttHienThi = ++sttHienThi,
                            SoKyHieu = soKyHieu,
                            NgayVanBan = ngayVB,
                            NgayVanBanHienThi = ngayHienThi,
                            TenVanBan = tenHienThi,
                            TrichYeu = trichYeu,
                            TacGia = tacGia,
                            ToSoGoc = toSoGoc,
                            SoTrangVB = soTrang,
                            GhiChu = ghiChu,
                            HopLe = loiDong.Count == 0,
                            TrangThai = loiDong.Count == 0 ? "Hợp lệ" : string.Join("; ", loiDong)
                        });
                    }

                    if (kq.TongDong == 0)
                    {
                        kq.ThongBao = "Đúng mẫu cột nhưng chưa có dòng dữ liệu nào bên dưới dòng tiêu đề.";
                    }
                    else if (kq.SoDongLoi == 0)
                    {
                        kq.ThongBao = $"Đúng mẫu · {kq.SoDongHopLe}/{kq.TongDong} dòng hợp lệ (Sheet: {kq.TenSheet}).";
                    }
                    else
                    {
                        kq.ThongBao = $"Đúng mẫu · {kq.SoDongHopLe} dòng hợp lệ, {kq.SoDongLoi} dòng lỗi (Sheet: {kq.TenSheet}).";
                    }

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

        public async Task<List<HoSoChiTietItem>> NhapKhauAsync(
            int idHoSo,
            IEnumerable<DongExcelVanBan> danhSach,
            int? idUser,
            CancellationToken ct = default)
        {
            if (idHoSo <= 0)
                throw new ArgumentOutOfRangeException(nameof(idHoSo), "Mã hồ sơ không hợp lệ.");

            List<DongExcelVanBan> dongHopLe = (danhSach ?? Enumerable.Empty<DongExcelVanBan>())
                .Where(x => x != null && x.HopLe && !string.IsNullOrWhiteSpace(x.TrichYeu))
                .ToList();

            if (dongHopLe.Count == 0)
                throw new InvalidOperationException("Không có dòng hợp lệ nào để nhập khẩu.");

            int? idUserThuc = LayIdUserThaoTac(idUser);

            return await ChayGiaoDichAsync(async (conn, tran) =>
            {
                var daLuu = new List<HoSoChiTietItem>(dongHopLe.Count);

                foreach (var d in dongHopLe)
                {
                    ct.ThrowIfCancellationRequested();

                    int idChiTiet;
                    using (var cmd = new SqlCommand(SpThemMucLuc, conn, tran)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 30
                    })
                    {
                        cmd.Parameters.Add("@idHS", SqlDbType.BigInt).Value = idHoSo;
                        cmd.Parameters.Add("@user", SqlDbType.Int).Value = Db(idUserThuc);
                        cmd.Parameters.Add("@soKyHieu", SqlDbType.NVarChar, 100).Value = Db(NhapLieu.NullNeuRong(d.SoKyHieu));
                        cmd.Parameters.Add("@ngayVB", SqlDbType.Date).Value = Db(d.NgayVanBan);
                        cmd.Parameters.Add("@coQuan", SqlDbType.NVarChar, 250).Value = DBNull.Value;
                        cmd.Parameters.Add("@tacGia", SqlDbType.NVarChar, 250).Value = Db(NhapLieu.NullNeuRong(d.TacGia));
                        cmd.Parameters.Add("@trichYeu", SqlDbType.NVarChar, 1000).Value = Db(d.TrichYeu);
                        cmd.Parameters.Add("@soTrang", SqlDbType.Int).Value = Db(d.SoTrangVB.HasValue ? (object)d.SoTrangVB.Value : null);
                        cmd.Parameters.Add("@loaiBan", SqlDbType.NVarChar, 20).Value = DBNull.Value;
                        cmd.Parameters.Add("@tinhTrang", SqlDbType.NVarChar, 50).Value = DBNull.Value;
                        cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 500).Value = Db(NhapLieu.NullNeuRong(d.GhiChu));

                        object? kq = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                        if (kq == null || kq == DBNull.Value)
                            throw new InvalidOperationException($"Không nhận được mã văn bản khi nhập dòng Excel #{d.DongExcel}.");
                        idChiTiet = Convert.ToInt32(kq, CultureInfo.InvariantCulture);
                    }

                    daLuu.Add(new HoSoChiTietItem
                    {
                        Id = idChiTiet,
                        IdHoSo = idHoSo,
                        SoKyHieu = d.SoKyHieu,
                        TenVanBan = d.TenVanBan,
                        NgayVanBan = d.NgayVanBan,
                        CoQuanBanHanh = string.Empty,
                        TacGia = d.TacGia,
                        TrichYeu = d.TrichYeu,
                        SoTrangVB = d.SoTrangVB,
                        LoaiBan = string.Empty,
                        TinhTrangTL = string.Empty,
                        GhiChu = d.GhiChu
                    });
                }

                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran,
                    "Văn bản hồ sơ",
                    "Nhập khẩu Excel",
                    "TBLHoSoChiTiet",
                    idHoSo.ToString(CultureInfo.InvariantCulture),
                    $"Nhập khẩu {daLuu.Count} văn bản từ Excel vào HS #{idHoSo}",
                    idUserThuc).ConfigureAwait(false);

                return daLuu;
            }, ct).ConfigureAwait(false);
        }

        private static Dictionary<string, int> TimAnhXaCot(IXLWorksheet ws, int row, int cotDau, int cotCuoi)
        {
            var map = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int c = cotDau; c <= cotCuoi; c++)
            {
                string norm = ChuanHoaTieuDe(DocChuoiO(ws.Cell(row, c)));
                if (string.IsNullOrEmpty(norm)) continue;

                if (!map.ContainsKey("SoKyHieu") && norm.Contains("ky hieu"))
                    map["SoKyHieu"] = c;
                else if (!map.ContainsKey("NgayVanBan") && norm.Contains("ngay") && (norm.Contains("van ban") || norm.Contains("thang nam")))
                    map["NgayVanBan"] = c;
                else if (!map.ContainsKey("TrichYeu") && (norm.Contains("trich yeu") || norm.Contains("ten loai")))
                    map["TrichYeu"] = c;
                else if (!map.ContainsKey("TacGia") && norm.Contains("tac gia"))
                    map["TacGia"] = c;
                else if (!map.ContainsKey("ToSo") && (norm.Contains("to so") || norm.Contains("trang so")))
                    map["ToSo"] = c;
                else if (!map.ContainsKey("GhiChu") && norm.Contains("ghi chu"))
                    map["GhiChu"] = c;
            }
            return map;
        }

        private static void KiemTraCotThieu(Dictionary<string, int> map, List<string> cotThieu)
        {
            if (!map.ContainsKey("SoKyHieu")) cotThieu.Add("Số, ký hiệu văn bản");
            if (!map.ContainsKey("NgayVanBan")) cotThieu.Add("Ngày tháng năm văn bản");
            if (!map.ContainsKey("TrichYeu")) cotThieu.Add("Tên loại và trích yếu nội dung văn bản");
            if (!map.ContainsKey("TacGia")) cotThieu.Add("Tác giả văn bản");
            if (!map.ContainsKey("ToSo")) cotThieu.Add("Tờ số/Trang số");
            if (!map.ContainsKey("GhiChu")) cotThieu.Add("Ghi chú");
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

        private static bool ThuTinhSoTrang(string toSoGoc, out int? soTrang)
        {
            soTrang = null;
            if (string.IsNullOrWhiteSpace(toSoGoc))
                return true;

            Match mKhoang = RegexKhoangTrang.Match(toSoGoc);
            if (mKhoang.Success)
            {
                if (int.TryParse(mKhoang.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int tu)
                    && int.TryParse(mKhoang.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int den)
                    && den >= tu && tu >= 0)
                {
                    soTrang = den - tu + 1;
                    return true;
                }
                return false;
            }

            Match mDon = RegexSoDon.Match(toSoGoc);
            if (mDon.Success)
            {
                if (int.TryParse(mDon.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int so) && so >= 0)
                {
                    soTrang = so == 0 ? 0 : 1;
                    return true;
                }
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

                if (char.IsLetterOrDigit(c))
                    sb.Append(c);
                else
                    sb.Append(' ');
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
