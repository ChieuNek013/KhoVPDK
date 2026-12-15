using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ExcelDataReader;

namespace UI
{
    public class ExcelImportResult
    {
        public List<MucLucItem> Items { get; } = new List<MucLucItem>();
        public string SheetName { get; set; }
        public bool DungCotMacDinh { get; set; }
    }

    public static class ExcelMucLucImporter
    {
        public static readonly string[] LoaiBanOptions = { "Bản chính + Bản sao", "Bản chính", "Bản sao","Khác","khác" };

        private static readonly string[] DateFormats =
        {
            "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy",
            "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd", "dd/MM/yy", "d/M/yy"
        };

        private enum Cot { STT, SoKyHieu, NgayThang, TacGiaVB, LoaiBan, ToSo, NoiDung, GhiChu }

        static ExcelMucLucImporter()
        {
#if NETCOREAPP
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
#endif
        }

        public static ExcelImportResult Read(string path)
        {
            string sheetName;
            List<object[]> rows = ReadFirstSheet(path, out sheetName);
            var result = new ExcelImportResult { SheetName = sheetName };

            int headerRow = -1;
            Dictionary<Cot, int> map = null;
            int scan = Math.Min(rows.Count, 15);
            for (int r = 0; r < scan; r++)
            {
                Dictionary<Cot, int> m = MapHeader(rows[r]);
                if (m.Count >= 2) { headerRow = r; map = m; break; }
            }

            if (map == null)
            {
                result.DungCotMacDinh = true;
                map = new Dictionary<Cot, int>
                {
                    { Cot.STT, 0 }, { Cot.SoKyHieu, 1 }, { Cot.NgayThang, 2 }, { Cot.TacGiaVB, 3 }, { Cot.LoaiBan, 4 },
                    { Cot.ToSo, 5 }, { Cot.NoiDung, 6 }, { Cot.GhiChu, 7 }
                };
                double tmp;
                bool dongDauLaSo = rows.Count > 0 &&
                    double.TryParse(Text(rows[0], map, Cot.STT), NumberStyles.Any, CultureInfo.InvariantCulture, out tmp);
                headerRow = dongDauLaSo ? -1 : 0;
            }

            for (int r = headerRow + 1; r < rows.Count; r++)
            {
                object[] row = rows[r];

                string soKyHieu = Text(row, map, Cot.SoKyHieu);
                string tacGiaVB = Text(row, map, Cot.TacGiaVB);
                string toSo = Text(row, map, Cot.ToSo);
                string noiDung = Text(row, map, Cot.NoiDung);
                string ghiChu = Text(row, map, Cot.GhiChu);
                string loaiRaw = Text(row, map, Cot.LoaiBan);

                bool ngayInvalid;
                DateTime? ngay = ParseDate(Cell(row, map, Cot.NgayThang), out ngayInvalid);

                if (soKyHieu.Length == 0 && toSo.Length == 0 && noiDung.Length == 0 && tacGiaVB.Length == 0 &&
                    ghiChu.Length == 0 && loaiRaw.Length == 0 && !ngay.HasValue && !ngayInvalid)
                    continue;

                string loaiBan = NormalizeLoaiBan(loaiRaw);

                var item = new MucLucItem
                {
                    SoKyHieu = soKyHieu,
                    NgayThang = ngay,
                    LoaiBan = loaiBan,
                    ToSo = toSo,
                    NoiDung = noiDung,
                    GhiChu = ghiChu,
                    TacGiaVB = tacGiaVB,
                    NgayRaw = ngayInvalid ? Text(row, map, Cot.NgayThang) : null,
                    LoaiBanRaw = (loaiBan.Length == 0 && loaiRaw.Length > 0) ? loaiRaw : null
                };
                item.Loi = item.Validate();
                result.Items.Add(item);
            }

            return result;
        }

        private static List<object[]> ReadFirstSheet(string path, out string sheetName)
        {
            var rows = new List<object[]>();
            using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = ExcelReaderFactory.CreateReader(stream))
            {
                sheetName = reader.Name;
                while (reader.Read())
                {
                    var row = new object[reader.FieldCount];
                    for (int i = 0; i < reader.FieldCount; i++) row[i] = reader.GetValue(i);
                    rows.Add(row);
                }
            }
            return rows;
        }

        private static Dictionary<Cot, int> MapHeader(object[] row)
        {
            var map = new Dictionary<Cot, int>();
            for (int i = 0; i < row.Length; i++)
            {
                string key = Normalize(CellToString(row[i]));
                if (key.Length == 0) continue;

                Cot? cot = null;
                if (key == "stt" || key == "sott") cot = Cot.STT;
                else if (key.Contains("kyhieu")) cot = Cot.SoKyHieu;
                else if (key.StartsWith("ngay")) cot = Cot.NgayThang;
                else if (key.Contains("tacgia") || key.Contains("tác giả")) cot = Cot.TacGiaVB;
                else if (key.Contains("loaiban") || key == "loai") cot = Cot.LoaiBan;
                else if (key == "toso") cot = Cot.ToSo;
                else if (key.Contains("noidung") || key.Contains("trichyeu")) cot = Cot.NoiDung;
                else if (key.Contains("ghichu")) cot = Cot.GhiChu;

                if (cot.HasValue && !map.ContainsKey(cot.Value)) map[cot.Value] = i;
            }
            return map;
        }

        private static object Cell(object[] row, Dictionary<Cot, int> map, Cot cot)
        {
            int idx;
            if (!map.TryGetValue(cot, out idx) || idx < 0 || idx >= row.Length) return null;
            return row[idx];
        }

        private static string Text(object[] row, Dictionary<Cot, int> map, Cot cot)
        {
            return CellToString(Cell(row, map, cot));
        }

        private static string CellToString(object v)
        {
            if (v == null) return "";
            string s = v as string;
            if (s != null) return s.Trim();
            if (v is DateTime) return ((DateTime)v).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            if (v is double)
            {
                double d = (double)v;
                if (d == Math.Floor(d) && Math.Abs(d) < 1e15)
                    return ((long)d).ToString(CultureInfo.InvariantCulture);
                return d.ToString(CultureInfo.InvariantCulture);
            }
            return Convert.ToString(v, CultureInfo.InvariantCulture).Trim();
        }

        private static DateTime? ParseDate(object v, out bool invalid)
        {
            invalid = false;
            if (v == null) return null;
            if (v is DateTime) return ((DateTime)v).Date;
            if (v is double) { invalid = true; return null; }

            string s = Convert.ToString(v, CultureInfo.InvariantCulture).Trim();
            if (s.Length == 0) return null;

            DateTime dt;
            if (DateTime.TryParseExact(s, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                return dt.Date;

            invalid = true;
            return null;
        }

        private static string NormalizeLoaiBan(string s)
        {
            string k = Normalize(s);
            if (k.Length == 0) return "";
            bool chinh = k.Contains("chinh");
            bool sao = k.Contains("sao");
            if (chinh && sao) return LoaiBanOptions[0];
            if (chinh) return LoaiBanOptions[1];
            if (sao) return LoaiBanOptions[2];
            return LoaiBanOptions[3];
        }

        private static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string d = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in d)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                if (c == 'đ' || c == 'Đ') { sb.Append('d'); continue; }
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }
    }
}
