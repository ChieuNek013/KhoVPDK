using iText.Kernel.Pdf;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

using Path = System.IO.Path;
using Rectangle = iText.Kernel.Geom.Rectangle;

namespace AutoSign
{
    public class KetQuaFolderModel
    {
        public string TenFolderCon { get; set; } = string.Empty;
        public int SoTrangA4 { get; set; }
        public int SoTrangA3 { get; set; }
        public int SoTrangA2 { get; set; }
        public int SoTrangA1 { get; set; }
        public int SoTrangA0 { get; set; }
    }

    public class KetQuaDemTrangMotFile
    {
        public int TongSoTrang { get; set; }
        public int SoTrangA4 { get; set; }
        public int SoTrangA3 { get; set; }
        public int SoTrangA2 { get; set; }
        public int SoTrangA1 { get; set; }
        public int SoTrangA0 { get; set; }
        public string ChiTietTrang { get; set; } = string.Empty;
        public string Loi { get; set; } = string.Empty;
        public bool ThanhCong => string.IsNullOrEmpty(Loi);
    }

    public static class DemTrangPdfHelper
    {
        private const int BufferCopyBytes = 81920;

        public static KetQuaDemTrangMotFile DemMotFilePdf(string duongDanFilePdf)
        {
            var kq = new KetQuaDemTrangMotFile();

            if (string.IsNullOrWhiteSpace(duongDanFilePdf) || !File.Exists(duongDanFilePdf))
            {
                kq.Loi = "Không tìm thấy file PDF cần đếm trang.";
                return kq;
            }

            bool canCopyTam = LaDuongDanMang(duongDanFilePdf);
            string? localTempFile = null;
            string duongDanDoc = duongDanFilePdf;

            try
            {
                if (canCopyTam)
                {
                    string tempDir = Path.Combine(Path.GetTempPath(), "VPDK_DemTrangPdf");
                    localTempFile = Path.Combine(tempDir, Guid.NewGuid().ToString("N") + ".pdf");
                    Directory.CreateDirectory(tempDir);
                    SaoChepVeTamAnToan(duongDanFilePdf, localTempFile);
                    duongDanDoc = localTempFile;
                }

                try
                {
                    DocBangIText(duongDanDoc, kq);
                }
                catch (Exception exIText)
                {
                    if (!ThuDocDuPhongKhongCanAdapter(duongDanDoc, kq))
                        kq.Loi = exIText.Message;
                }
            }
            catch (Exception ex)
            {
                kq.Loi = ex.Message;
            }
            finally
            {
                if (!string.IsNullOrEmpty(localTempFile))
                {
                    try
                    {
                        if (File.Exists(localTempFile))
                            File.Delete(localTempFile);
                    }
                    catch
                    {
                    }
                }
            }

            return kq;
        }

        private static bool LaDuongDanMang(string path)
        {
            if (path.StartsWith(@"\\", StringComparison.Ordinal))
                return true;

            try
            {
                string? root = Path.GetPathRoot(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(root))
                    return new DriveInfo(root).DriveType == DriveType.Network;
            }
            catch
            {
                return true;
            }

            return false;
        }

        public static bool DemTrangMotFileChiTiet(
            string pdfFilePath,
            out int a4,
            out int a3,
            out int a2,
            out int a1,
            out int a0,
            out string chiTietTrang,
            out string errorMsg)
        {
            KetQuaDemTrangMotFile kq = DemMotFilePdf(pdfFilePath);
            a4 = kq.SoTrangA4;
            a3 = kq.SoTrangA3;
            a2 = kq.SoTrangA2;
            a1 = kq.SoTrangA1;
            a0 = kq.SoTrangA0;
            chiTietTrang = kq.ChiTietTrang;
            errorMsg = kq.Loi;
            return kq.ThanhCong;
        }

        public static bool DemTrangMotFileQuaLAN(
            string serverFilePath,
            out int a4,
            out int a3,
            out int a0,
            out string chiTietTrang,
            out string errorMsg)
        {
            KetQuaDemTrangMotFile kq = DemMotFilePdf(serverFilePath);
            a4 = kq.SoTrangA4;
            a3 = kq.SoTrangA3;
            a0 = kq.SoTrangA2 + kq.SoTrangA1 + kq.SoTrangA0;
            chiTietTrang = kq.ChiTietTrang;
            errorMsg = kq.Loi;
            return kq.ThanhCong;
        }

        private static void SaoChepVeTamAnToan(string nguon, string dichTam)
        {
            using (var src = new FileStream(nguon, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, BufferCopyBytes))
            using (var dst = new FileStream(dichTam, FileMode.Create, FileAccess.Write, FileShare.None, BufferCopyBytes))
            {
                src.CopyTo(dst, BufferCopyBytes);
            }
        }

        private static void DocBangIText(string localTempFile, KetQuaDemTrangMotFile kq)
        {
            var logPages = new List<string>();

            using (var fs = new FileStream(localTempFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, BufferCopyBytes))
            using (var reader = new PdfReader(fs))
            {
                reader.SetUnethicalReading(true);
                using (var pdfDoc = new PdfDocument(reader))
                {
                    int totalPages = pdfDoc.GetNumberOfPages();
                    kq.TongSoTrang = totalPages;

                    for (int i = 1; i <= totalPages; i++)
                    {
                        PdfPage page = pdfDoc.GetPage(i);

                        Rectangle box = page.GetPageSizeWithRotation();

                        float userUnit = 1f;
                        PdfNumber? userUnitObj = page.GetPdfObject().GetAsNumber(PdfName.UserUnit);
                        if (userUnitObj != null && userUnitObj.FloatValue() > 0f)
                            userUnit = userUnitObj.FloatValue();

                        float visualWidthMm = Math.Abs(box.GetWidth()) * userUnit * 25.4f / 72f;
                        float visualHeightMm = Math.Abs(box.GetHeight()) * userUnit * 25.4f / 72f;

                        GhiNhanMotTrang(kq, i, totalPages, visualWidthMm, visualHeightMm, logPages);
                    }
                }
            }

            kq.ChiTietTrang = string.Join(Environment.NewLine, logPages);
        }

        private static void GhiNhanMotTrang(
            KetQuaDemTrangMotFile kq,
            int soThuTuTrang,
            int tongSoTrang,
            float visualWidthMm,
            float visualHeightMm,
            List<string> logPages)
        {
            string loaiKho = PhanLoaiKhoGiayChuan(visualWidthMm, visualHeightMm);
            switch (loaiKho)
            {
                case "A4": kq.SoTrangA4++; break;
                case "A3": kq.SoTrangA3++; break;
                case "A2": kq.SoTrangA2++; break;
                case "A1": kq.SoTrangA1++; break;
                default: kq.SoTrangA0++; break;
            }

            logPages.Add($"Trang {soThuTuTrang}/{tongSoTrang}: {Math.Round(visualWidthMm)} x {Math.Round(visualHeightMm)} mm -> {loaiKho}");
        }

        public static string PhanLoaiKhoGiayChuan(float visualWidthMm, float visualHeightMm)
        {
            float canhNgan = Math.Min(visualWidthMm, visualHeightMm);
            float canhDai = Math.Max(visualWidthMm, visualHeightMm);

            if (canhNgan <= 245f && canhDai <= 345f)
                return "A4";

            if (canhNgan >= 260f && canhNgan <= 345f && canhDai >= 370f && canhDai <= 475f)
                return "A3";

            if (canhNgan >= 375f && canhNgan <= 475f && canhDai >= 530f && canhDai <= 660f)
                return "A2";

            if (canhNgan >= 530f && canhNgan <= 665f && canhDai >= 750f && canhDai <= 930f)
                return "A1";

            return "A0";
        }

        private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

        private static readonly Regex RxPageDict = new Regex(
            @"<<(?<body>(?:(?!<<|>>).|<<(?:(?!<<|>>).)*>>)*)>>",
            RegexOptions.Compiled | RegexOptions.Singleline,
            RegexTimeout);

        private static readonly Regex RxTypePage = new Regex(
            @"/Type\s*/Page(?![A-Za-z])",
            RegexOptions.Compiled,
            RegexTimeout);

        private static readonly Regex RxCropBox = new Regex(
            @"/CropBox\s*\[\s*(?<x1>-?\d+(?:\.\d+)?)\s+(?<y1>-?\d+(?:\.\d+)?)\s+(?<x2>-?\d+(?:\.\d+)?)\s+(?<y2>-?\d+(?:\.\d+)?)\s*\]",
            RegexOptions.Compiled,
            RegexTimeout);

        private static readonly Regex RxMediaBox = new Regex(
            @"/MediaBox\s*\[\s*(?<x1>-?\d+(?:\.\d+)?)\s+(?<y1>-?\d+(?:\.\d+)?)\s+(?<x2>-?\d+(?:\.\d+)?)\s+(?<y2>-?\d+(?:\.\d+)?)\s*\]",
            RegexOptions.Compiled,
            RegexTimeout);

        private static readonly Regex RxUserUnit = new Regex(
            @"/UserUnit\s+(?<u>\d+(?:\.\d+)?)",
            RegexOptions.Compiled,
            RegexTimeout);

        private static bool ThuDocDuPhongKhongCanAdapter(string localTempFile, KetQuaDemTrangMotFile kq)
        {
            try
            {
                var fi = new FileInfo(localTempFile);
                if (!fi.Exists || fi.Length <= 0 || fi.Length > 100L * 1024 * 1024)
                    return false;

                string raw;
                using (var fs = new FileStream(localTempFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, BufferCopyBytes))
                using (var sr = new StreamReader(fs, Encoding.Latin1))
                {
                    raw = sr.ReadToEnd();
                }

                float defaultW = 0f, defaultH = 0f;
                Match mGlobalMedia = RxMediaBox.Match(raw);
                if (mGlobalMedia.Success)
                    DocKichThuocBox(mGlobalMedia, out defaultW, out defaultH);

                var logPages = new List<string>();
                int trang = 0;

                foreach (Match m in RxPageDict.Matches(raw))
                {
                    string body = m.Groups["body"].Value;
                    if (!RxTypePage.IsMatch(body))
                        continue;

                    float wPt = defaultW, hPt = defaultH;
                    Match mCrop = RxCropBox.Match(body);
                    if (mCrop.Success)
                    {
                        DocKichThuocBox(mCrop, out wPt, out hPt);
                    }
                    else
                    {
                        Match mMedia = RxMediaBox.Match(body);
                        if (mMedia.Success)
                            DocKichThuocBox(mMedia, out wPt, out hPt);
                    }

                    if (wPt <= 0f || hPt <= 0f)
                        continue;

                    float userUnit = 1f;
                    Match mUnit = RxUserUnit.Match(body);
                    if (mUnit.Success &&
                        float.TryParse(mUnit.Groups["u"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedUnit) &&
                        parsedUnit > 0f)
                    {
                        userUnit = parsedUnit;
                    }

                    trang++;
                    float wMm = wPt * userUnit * 25.4f / 72f;
                    float hMm = hPt * userUnit * 25.4f / 72f;
                    GhiNhanMotTrang(kq, trang, 0, wMm, hMm, logPages);
                }

                if (trang <= 0)
                    return false;

                kq.TongSoTrang = trang;
                kq.ChiTietTrang = string.Join(Environment.NewLine, logPages);
                kq.Loi = string.Empty;
                return true;
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }

        private static void DocKichThuocBox(Match boxMatch, out float widthPt, out float heightPt)
        {
            float x1 = float.Parse(boxMatch.Groups["x1"].Value, CultureInfo.InvariantCulture);
            float y1 = float.Parse(boxMatch.Groups["y1"].Value, CultureInfo.InvariantCulture);
            float x2 = float.Parse(boxMatch.Groups["x2"].Value, CultureInfo.InvariantCulture);
            float y2 = float.Parse(boxMatch.Groups["y2"].Value, CultureInfo.InvariantCulture);
            widthPt = Math.Abs(x2 - x1);
            heightPt = Math.Abs(y2 - y1);
        }
    }
}
