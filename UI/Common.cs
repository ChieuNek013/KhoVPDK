using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Data.SqlClient;

namespace UI
{
    public static class CauHinh
    {
        public static readonly CultureInfo ViVN = new CultureInfo("vi-VN");
        public const string TienToMaHoSo = "VPDK.75";

        public const int DoDaiToiDaTenHoSo = 250;

        private static string _thuMucFileScan;

        public static string ThuMucFileScan
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_thuMucFileScan))
                    return _thuMucFileScan;

                string env = Environment.GetEnvironmentVariable("VPDK_THUMUC_FILESCAN");
                if (!string.IsNullOrWhiteSpace(env))
                    return env.Trim();

                try
                {
                    string cfg = System.IO.Path.Combine(AppContext.BaseDirectory, "thumuc_scan.txt");
                    if (System.IO.File.Exists(cfg))
                    {
                        string path = System.IO.File.ReadAllText(cfg).Trim();
                        if (!string.IsNullOrWhiteSpace(path))
                            return path;
                    }
                }
                catch
                {
                }

                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "VPDK_KhoLuuTru",
                    "FileScan");
            }
            set => _thuMucFileScan = value?.Trim();
        }
    }

    public class DanhMucItem
    {
        public int Id { get; set; }
        public string Ten { get; set; }
        public int? IdCha { get; set; }
    }

    public abstract class DichVuCoSo
    {
        protected static object Db(object v) { return v ?? DBNull.Value; }

        protected static string Chu(IDataRecord r, int i)
        {
            return r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i));
        }

        protected static int? SoNguyen(IDataRecord r, int i)
        {
            return r.IsDBNull(i) ? (int?)null : Convert.ToInt32(r.GetValue(i));
        }

        protected static DateTime? Ngay(IDataRecord r, int i)
        {
            return r.IsDBNull(i) ? (DateTime?)null : Convert.ToDateTime(r.GetValue(i));
        }

        private static void DatLoaiLenh(SqlCommand cmd, string sql)
        {
            if (sql.StartsWith("sp_", StringComparison.OrdinalIgnoreCase))
                cmd.CommandType = CommandType.StoredProcedure;
        }

        public static bool LaLoiHuy(Exception ex, CancellationToken ct = default)
        {
            if (ex == null) return false;
            if (ex is OperationCanceledException) return true;

            if (ex is AggregateException agg)
            {
                var flat = agg.Flatten();
                if (flat.InnerExceptions.Count > 0 && flat.InnerExceptions.All(e => LaLoiHuy(e, ct)))
                    return true;
            }

            if (ex is SqlException sqlEx)
            {
                if (ct.IsCancellationRequested) return true;
                if (sqlEx.Number == 0
                    && !string.IsNullOrEmpty(sqlEx.Message)
                    && sqlEx.Message.IndexOf("Operation cancelled by user", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            if (ct.IsCancellationRequested && ex is ObjectDisposedException)
                return true;

            return ex.InnerException != null && LaLoiHuy(ex.InnerException, ct);
        }

        protected async Task<SqlConnection> MoKetNoiAsync(CancellationToken ct = default)
        {
            const int soLanThuToiDa = 2;
            for (int lan = 0; ; lan++)
            {
                ct.ThrowIfCancellationRequested();
                var conn = DbConnectionProvider.GetConnection();
                try
                {
                    await conn.OpenAsync(ct).ConfigureAwait(false);
                    return conn;
                }
                catch (SqlException ex) when (lan < soLanThuToiDa && CoTheThuLai(ex) && !ct.IsCancellationRequested)
                {
                    conn.Dispose();
                    await Task.Delay(250 * (lan + 1), ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (LaLoiHuy(ex, ct))
                {
                    conn.Dispose();
                    throw new OperationCanceledException("Truy vấn đã bị hủy.", ex, ct);
                }
                catch
                {
                    conn.Dispose();
                    throw;
                }
            }
        }

        protected async Task<object> LayGiaTriAsync(string sql, Action<SqlCommand> thamSo = null, int timeout = 30, CancellationToken ct = default)
        {
            try
            {
                using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
                using (var cmd = new SqlCommand(sql, conn) { CommandTimeout = timeout })
                {
                    DatLoaiLenh(cmd, sql);
                    if (thamSo != null) thamSo(cmd);
                    return await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (LaLoiHuy(ex, ct))
            {
                throw new OperationCanceledException("Truy vấn đã bị hủy.", ex, ct);
            }
        }

        protected async Task<int> ThucThiAsync(string sql, Action<SqlCommand> thamSo = null, int timeout = 15, CancellationToken ct = default)
        {
            try
            {
                using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
                using (var cmd = new SqlCommand(sql, conn) { CommandTimeout = timeout })
                {
                    DatLoaiLenh(cmd, sql);
                    if (thamSo != null) thamSo(cmd);
                    return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (LaLoiHuy(ex, ct))
            {
                throw new OperationCanceledException("Truy vấn đã bị hủy.", ex, ct);
            }
        }

        protected async Task<T> ChayGiaoDichAsync<T>(Func<SqlConnection, SqlTransaction, Task<T>> viec, CancellationToken ct = default)
        {
            using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
            using (var tran = conn.BeginTransaction())
            {
                try
                {
                    T kq = await viec(conn, tran).ConfigureAwait(false);
                    await tran.CommitAsync(ct).ConfigureAwait(false);
                    return kq;
                }
                catch
                {
                    try { await tran.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
                    throw;
                }
            }
        }

        protected static bool CoTheThuLai(SqlException e)
        {
            int n = e.Number;
            return n == 1205 || n == -2 || n == 2627 || n == 2601 || n == 40613 || n == 4060
                || n == 10928 || n == 10929 || n == 40197 || n == 40501;
        }

        protected Task<List<DanhMucItem>> DocDanhMucAsync(string sql, params SqlParameter[] ps)
            => DocDanhMucAsync(sql, CancellationToken.None, ps);

        protected Task<List<DanhMucItem>> DocDanhMucAsync(string sql, CancellationToken ct, params SqlParameter[] ps)
        {
            return DocDanhSachAsync(sql,
                cmd => { if (ps != null && ps.Length > 0) cmd.Parameters.AddRange(ps); },
                rd => new DanhMucItem
                {
                    Id = Convert.ToInt32(rd.GetValue(0)),
                    Ten = Chu(rd, 1) ?? "",
                    IdCha = rd.FieldCount > 2 ? SoNguyen(rd, 2) : null
                },
                ct: ct);
        }

        protected static int? LayIdUserThaoTac(int? idUserTruyenVao = null)
        {
            return idUserTruyenVao ?? PhienDangNhap.IdUser;
        }

        protected static int LayIdUserBatBuoc(int? idUserTruyenVao = null)
        {
            int? idUser = LayIdUserThaoTac(idUserTruyenVao);
            if (!idUser.HasValue || idUser.Value <= 0)
                throw new InvalidOperationException("Chưa xác định được người dùng đang đăng nhập. Vui lòng đăng nhập lại.");
            return idUser.Value;
        }

        protected static async Task GhiNhatKyTrongGiaoDichAsync(
            SqlConnection conn, SqlTransaction tran,
            string chucNang, string hanhDong,
            string doiTuong = null, string maDoiTuong = null, string noiDung = null,
            int? idUser = null)
        {
            using (var cmd = TaoLenhNhatKy(conn, tran, chucNang, hanhDong, doiTuong, maDoiTuong, noiDung, idUser))
            {
                await cmd.ExecuteNonQueryAsync();
            }
        }

        protected async Task GhiNhatKyThaoTacAsync(
            string chucNang, string hanhDong,
            string doiTuong = null, string maDoiTuong = null, string noiDung = null,
            int? idUser = null)
        {
            using (var conn = await MoKetNoiAsync())
            using (var cmd = TaoLenhNhatKy(conn, null, chucNang, hanhDong, doiTuong, maDoiTuong, noiDung, idUser))
            {
                await cmd.ExecuteNonQueryAsync();
            }
        }

        private static SqlCommand TaoLenhNhatKy(
            SqlConnection conn, SqlTransaction tran,
            string chucNang, string hanhDong,
            string doiTuong, string maDoiTuong, string noiDung,
            int? idUser)
        {
            var phien = PhienDangNhap.HienTai;
            int? idUserThuc = idUser ?? phien?.IdUser;
            string userName = phien?.UserName;
            string idDonVi = phien?.IdDonVi;

            var cmd = new SqlCommand("sp_NhatKyHeThong_Ghi", conn, tran)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 15
            };
            cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = Db(idUserThuc);
            cmd.Parameters.Add("@userName", SqlDbType.VarChar, 50).Value = Db(userName);
            cmd.Parameters.Add("@idDonVi", SqlDbType.VarChar, 5).Value = Db(idDonVi);
            cmd.Parameters.Add("@tenMay", SqlDbType.NVarChar, 100).Value = Db(Environment.MachineName);
            cmd.Parameters.Add("@chucNang", SqlDbType.NVarChar, 100).Value = chucNang;
            cmd.Parameters.Add("@hanhDong", SqlDbType.NVarChar, 50).Value = hanhDong;
            cmd.Parameters.Add("@doiTuong", SqlDbType.NVarChar, 100).Value = Db(doiTuong);
            string noiDungAnToan = noiDung;
            if (!string.IsNullOrEmpty(noiDungAnToan) && noiDungAnToan.Length > 1000)
                noiDungAnToan = noiDungAnToan.Substring(0, 997) + "...";

            cmd.Parameters.Add("@maDoiTuong", SqlDbType.NVarChar, 100).Value = Db(maDoiTuong);
            cmd.Parameters.Add("@noiDung", SqlDbType.NVarChar, 1000).Value = Db(noiDungAnToan);
            return cmd;
        }

        protected static void ThemThayDoiChuoi(List<string> ds, string tenTruong, string cu, string moi)
        {
            string a = (cu ?? string.Empty).Trim();
            string b = (moi ?? string.Empty).Trim();
            if (!string.Equals(a, b, StringComparison.Ordinal))
                ds.Add($"{tenTruong}: [{a}] -> [{b}]");
        }

        protected static void ThemThayDoiSo(List<string> ds, string tenTruong, int? cu, int? moi)
        {
            if (cu != moi)
            {
                string a = cu.HasValue ? cu.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;
                string b = moi.HasValue ? moi.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;
                ds.Add($"{tenTruong}: [{a}] -> [{b}]");
            }
        }

        protected static void ThemThayDoiNgay(List<string> ds, string tenTruong, DateTime? cu, DateTime? moi)
        {
            DateTime? a = cu.HasValue ? cu.Value.Date : (DateTime?)null;
            DateTime? b = moi.HasValue ? moi.Value.Date : (DateTime?)null;
            if (a != b)
            {
                string sa = a.HasValue ? a.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : string.Empty;
                string sb = b.HasValue ? b.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : string.Empty;
                ds.Add($"{tenTruong}: [{sa}] -> [{sb}]");
            }
        }

        protected static string GhepNoiDungThayDoi(string tieuDe, List<string> thayDoi, int gioiHan = 1000)
        {
            string chiTiet = (thayDoi != null && thayDoi.Count > 0)
                ? string.Join("; ", thayDoi)
                : "Không thay đổi trường dữ liệu";
            string ketQua = $"{tieuDe} | {chiTiet}";
            if (ketQua.Length > gioiHan)
                ketQua = ketQua.Substring(0, gioiHan - 3) + "...";
            return ketQua;
        }

        public async Task<int?> NguoiDungMacDinhAsync()
        {
            if (PhienDangNhap.IdUser.HasValue)
                return PhienDangNhap.IdUser.Value;

            object kq = await LayGiaTriAsync(
                "sp_NguoiDung_LayMacDinhCoXoaNull");

            if (kq == null || kq == DBNull.Value) return null;
            return Convert.ToInt32(kq);
        }

        protected async Task<List<T>> DocDanhSachAsync<T>(string sql, Action<SqlCommand> thamSo,
            Func<IDataRecord, T> anhXa, int timeout = 30, CancellationToken ct = default)
        {
            try
            {
                var ds = new List<T>();
                using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
                using (var cmd = new SqlCommand(sql, conn) { CommandTimeout = timeout })
                {
                    DatLoaiLenh(cmd, sql);
                    if (thamSo != null) thamSo(cmd);
                    using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        while (await rd.ReadAsync(ct).ConfigureAwait(false)) ds.Add(anhXa(rd));
                    }
                }
                return ds;
            }
            catch (Exception ex) when (LaLoiHuy(ex, ct))
            {
                throw new OperationCanceledException("Truy vấn đã bị hủy.", ex, ct);
            }
        }
    }

    public static class CuaSoHelper
    {
        private const int GwlStyle = -16;
        private const int WsMinimizeBox = 0x00020000;

        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
        private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        private static bool LaCuaSoHopLeLamChu(Window w, Window boQua)
        {
            if (w == null || ReferenceEquals(w, boQua)) return false;
            try
            {
                if (!w.IsLoaded || !w.IsVisible) return false;
                var helper = new WindowInteropHelper(w);
                return helper.Handle != IntPtr.Zero;
            }
            catch
            {
                return false;
            }
        }

        public static Window TimCuaSoChu(DependencyObject nguon = null, Window boQua = null)
        {
            if (nguon is Window wTrucTiep && LaCuaSoHopLeLamChu(wTrucTiep, boQua))
                return wTrucTiep;

            if (nguon != null)
            {
                Window wNguon = Window.GetWindow(nguon);
                if (LaCuaSoHopLeLamChu(wNguon, boQua))
                    return wNguon;
            }

            var app = System.Windows.Application.Current;
            if (app == null) return null;

            Window active = null;
            Window visible = null;

            foreach (Window w in app.Windows)
            {
                if (!LaCuaSoHopLeLamChu(w, boQua)) continue;
                visible = w;
                if (w.IsActive) active = w;
            }

            if (active != null) return active;
            if (visible != null) return visible;

            Window main = app.MainWindow;
            return LaCuaSoHopLeLamChu(main, boQua) ? main : null;
        }

        public static void VoHieuHoaNutThuNho(Window win)
        {
            if (win == null) return;

            EventHandler onSourceInit = null;
            onSourceInit = (s, e) =>
            {
                win.SourceInitialized -= onSourceInit;
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(win).Handle;
                    if (hwnd == IntPtr.Zero) return;

                    if (IntPtr.Size == 8)
                    {
                        long style = GetWindowLongPtr64(hwnd, GwlStyle).ToInt64();
                        SetWindowLongPtr64(hwnd, GwlStyle, new IntPtr(style & ~WsMinimizeBox));
                    }
                    else
                    {
                        int style = GetWindowLong32(hwnd, GwlStyle);
                        SetWindowLong32(hwnd, GwlStyle, style & ~WsMinimizeBox);
                    }
                }
                catch
                {
                }
            };
            win.SourceInitialized += onSourceInit;

            win.StateChanged += (s, e) =>
            {
                if (win.WindowState == WindowState.Minimized)
                {
                    win.WindowState = WindowState.Normal;
                    try { win.Activate(); } catch { }
                }
            };
        }

        public static void ChuanHoaKichThuocVaViTri(Window win)
        {
            if (win == null) return;

            Rect area = SystemParameters.WorkArea;
            double maxW = Math.Max(320, area.Width - 32);
            double maxH = Math.Max(220, area.Height - 32);

            if (!double.IsNaN(win.MinWidth) && win.MinWidth > maxW)
                win.MinWidth = maxW;
            if (!double.IsNaN(win.MinHeight) && win.MinHeight > maxH)
                win.MinHeight = maxH;
            if (!double.IsNaN(win.Width) && win.Width > maxW)
                win.Width = maxW;
            if (!double.IsNaN(win.Height) && win.Height > maxH)
                win.Height = maxH;

            RoutedEventHandler onLoaded = null;
            onLoaded = (s, e) =>
            {
                win.Loaded -= onLoaded;
                try
                {
                    Rect wa = SystemParameters.WorkArea;
                    double w = win.ActualWidth > 0 ? win.ActualWidth : (double.IsNaN(win.Width) ? 460 : win.Width);
                    double h = win.ActualHeight > 0 ? win.ActualHeight : (double.IsNaN(win.Height) ? 240 : win.Height);

                    if (w > wa.Width - 20) win.Width = Math.Max(320, wa.Width - 20);
                    if (h > wa.Height - 20 && win.SizeToContent == SizeToContent.Manual)
                        win.Height = Math.Max(220, wa.Height - 20);

                    if (win.Left + w > wa.Right) win.Left = Math.Max(wa.Left, wa.Right - w);
                    if (win.Top + h > wa.Bottom) win.Top = Math.Max(wa.Top, wa.Bottom - h);
                    if (win.Left < wa.Left) win.Left = wa.Left;
                    if (win.Top < wa.Top) win.Top = wa.Top;

                    win.Activate();
                }
                catch
                {
                }
            };
            win.Loaded += onLoaded;
        }

        public static bool? MoHopThoai(Window dlg, DependencyObject nguon = null, bool chanThuNho = true)
        {
            if (dlg == null) throw new ArgumentNullException(nameof(dlg));

            Window owner = TimCuaSoChu(nguon ?? dlg.Owner, boQua: dlg);
            if (owner != null)
            {
                dlg.Owner = owner;
                dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                dlg.Owner = null;
                dlg.ShowInTaskbar = true;
                dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            ChuanHoaKichThuocVaViTri(dlg);
            if (chanThuNho && owner != null)
                VoHieuHoaNutThuNho(dlg);

            EventHandler onClosed = null;
            onClosed = (s, e) =>
            {
                dlg.Closed -= onClosed;
                if (owner != null && LaCuaSoHopLeLamChu(owner, dlg))
                {
                    try
                    {
                        if (owner.WindowState == WindowState.Minimized)
                            owner.WindowState = WindowState.Normal;
                        owner.Activate();
                    }
                    catch
                    {
                    }
                }
            };
            dlg.Closed += onClosed;

            return dlg.ShowDialog();
        }
    }

    public static class ThongBao
    {
        private static MessageBoxResult Hien(string noiDung, string tieuDe, MessageBoxButton nut,
            MessageBoxImage bieuTuong, Window chu, MessageBoxResult macDinh = MessageBoxResult.None,
            string chiTiet = null)
        {
            var app = System.Windows.Application.Current;
            if (app?.Dispatcher != null && !app.Dispatcher.CheckAccess())
            {
                return app.Dispatcher.Invoke(() => Hien(noiDung, tieuDe, nut, bieuTuong, chu, macDinh, chiTiet));
            }

            Window owner = CuaSoHelper.TimCuaSoChu(chu);
            try
            {
                if (app != null)
                {
                    var dlg = new ThongBaoWindow(noiDung, tieuDe, nut, bieuTuong, macDinh, chiTiet);
                    CuaSoHelper.MoHopThoai(dlg, owner, chanThuNho: true);
                    return dlg.KetQua;
                }
            }
            catch
            {
            }

            string dayDu = string.IsNullOrWhiteSpace(chiTiet)
                ? (noiDung ?? string.Empty)
                : (noiDung + "\n\n" + chiTiet);
            if (owner == null) return System.Windows.MessageBox.Show(dayDu, tieuDe, nut, bieuTuong, macDinh);
            return System.Windows.MessageBox.Show(owner, dayDu, tieuDe, nut, bieuTuong, macDinh);
        }

        public static void ThongTin(string noiDung, string tieuDe = "Thông báo", Window chu = null)
        {
            Hien(noiDung, tieuDe, MessageBoxButton.OK, MessageBoxImage.Information, chu);
        }

        public static void CanhBao(string noiDung, string tieuDe = "Thông báo", Window chu = null)
        {
            Hien(noiDung, tieuDe, MessageBoxButton.OK, MessageBoxImage.Warning, chu);
        }

        public static void BaoThieu(string noiDung, System.Windows.Controls.Control oCanFocus)
        {
            Window chu = oCanFocus != null ? Window.GetWindow(oCanFocus) : null;
            CanhBao(noiDung, "Thiếu hoặc sai thông tin", chu);
            if (oCanFocus != null) oCanFocus.Focus();
        }

        public static void BaoLoi(string tieuDe, Exception ex, Window chu = null)
        {
            AppLogger.LogError(tieuDe, ex);
            string thongDiep = ex != null && !string.IsNullOrWhiteSpace(ex.Message)
                ? tieuDe + "\n\n" + ex.Message
                : tieuDe;
            string chiTiet = ex != null ? ex.ToString() : null;
            Hien(thongDiep, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error, chu, MessageBoxResult.OK, chiTiet);
        }

        public static void BaoLoi(string noiDung, string tieuDe = "Lỗi", Window chu = null)
        {
            Hien(noiDung, tieuDe, MessageBoxButton.OK, MessageBoxImage.Error, chu, MessageBoxResult.OK);
        }

        public static bool XacNhan(string noiDung, string tieuDe = "Xác nhận",
            MessageBoxImage bieuTuong = MessageBoxImage.Question, Window chu = null,
            MessageBoxResult macDinh = MessageBoxResult.None)
        {
            return Hien(noiDung, tieuDe, MessageBoxButton.YesNo, bieuTuong, chu, macDinh) == MessageBoxResult.Yes;
        }
    }

    public static class NhapLieu
    {
        private static readonly Regex MauDienTich = new Regex(@"^(\d+|\d{1,3}(\.\d{3})+)(,\d{1,2})?$");

        public static string NullNeuRong(string s)
        {
            s = (s ?? "").Trim();
            return s.Length == 0 ? null : s;
        }

        public static int? SoNguyenHoacNull(string s)
        {
            int v;
            return int.TryParse((s ?? "").Trim(), out v) ? (int?)v : null;
        }

        public static int? SoNguyenHoacNull(object v)
        {
            return v == null || v == DBNull.Value ? (int?)null : Convert.ToInt32(v);
        }

        public static void ChiNhapSo(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(char.IsDigit);
        }

        public static void ChiNhapSoThuc(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(c => char.IsDigit(c) || c == '.' || c == ',');
        }

        public static bool DocSoNguyenKhongAm(System.Windows.Controls.TextBox txt, string ten, out int? kq)
        {
            kq = null;
            string s = txt.Text.Trim();
            if (s.Length == 0) return true;

            int v;
            if (!int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out v))
            {
                ThongBao.BaoThieu(ten + " phải là số nguyên không âm.", txt);
                return false;
            }
            kq = v;
            return true;
        }

        public static string ChuanHoaMotDong(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return string.Empty;
            string cleaned = s.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            while (cleaned.IndexOf("  ", StringComparison.Ordinal) >= 0)
                cleaned = cleaned.Replace("  ", " ");
            return cleaned;
        }

        public static bool DocSoNguyenDuong(System.Windows.Controls.TextBox txt, string ten, out int kq)
        {
            if (!int.TryParse(txt.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out kq) || kq <= 0)
            {
                ThongBao.BaoThieu(ten + " phải là số nguyên dương.", txt);
                return false;
            }
            return true;
        }

        public static bool DocDienTich(System.Windows.Controls.TextBox txt, out decimal? kq)
        {
            kq = null;
            string s = txt.Text.Trim();
            if (s.Length == 0) return true;

            if (!MauDienTich.IsMatch(s))
            {
                ThongBao.BaoThieu("Diện tích nhập dạng 1.250,5 (dấu , là phần thập phân, tối đa 2 chữ số lẻ).", txt);
                return false;
            }
            kq = decimal.Parse(s.Replace(".", "").Replace(',', '.'),
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            return true;
        }
    }

    public static class GiaoDien
    {
        public static void Nap(System.Windows.Controls.ComboBox cbo, IEnumerable ds,
            string hienThi = "Ten", string giaTri = "Id")
        {
            cbo.DisplayMemberPath = hienThi;
            cbo.SelectedValuePath = giaTri;
            cbo.ItemsSource = ds;
        }

        public static void NapChuoi(System.Windows.Controls.ComboBox cbo, IEnumerable<string> ds)
        {
            cbo.DisplayMemberPath = null;
            cbo.SelectedValuePath = null;
            cbo.ItemsSource = ds;
        }
    }

    public static class ChonNhieuDongHelper
    {
        public static void XuLyCheckBoxClick<T>(
            DataGrid grid,
            object sender,
            ref int viTriMoc,
            Action<T, bool> datChon,
            Action sauKhiDoi = null) where T : class
        {
            if (grid == null || !(sender is System.Windows.Controls.CheckBox cb) || !(cb.DataContext is T item))
                return;

            var ds = LayDanhSachHienThi<T>(grid);
            int idx = ds.IndexOf(item);
            if (idx < 0) return;

            bool trangThai = cb.IsChecked == true;
            bool giuShift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
            if (giuShift && viTriMoc >= 0 && viTriMoc < ds.Count)
            {
                int tu = Math.Min(viTriMoc, idx);
                int den = Math.Max(viTriMoc, idx);
                for (int i = tu; i <= den; i++)
                    datChon(ds[i], trangThai);
            }
            else
            {
                datChon(ds[idx], trangThai);
            }

            viTriMoc = idx;
            sauKhiDoi?.Invoke();
        }

        public static void XuLyShiftClickDong<T>(
            DataGrid grid,
            MouseButtonEventArgs e,
            ref int viTriMoc,
            Func<T, bool> layChon,
            Action<T, bool> datChon,
            Action sauKhiDoi = null) where T : class
        {
            if (grid == null || (Keyboard.Modifiers & ModifierKeys.Shift) != ModifierKeys.Shift)
                return;

            DependencyObject d = e.OriginalSource as DependencyObject;
            while (d != null && !(d is DataGridRow))
            {
                if (d is System.Windows.Controls.Primitives.ButtonBase)
                    return;
                d = LayChaVisual(d);
            }

            if (!(d is DataGridRow row) || !(row.Item is T item))
                return;

            var ds = LayDanhSachHienThi<T>(grid);
            int idx = ds.IndexOf(item);
            if (idx < 0) return;

            bool trangThaiMoi = !layChon(item);
            if (viTriMoc >= 0 && viTriMoc < ds.Count && viTriMoc != idx)
            {
                int tu = Math.Min(viTriMoc, idx);
                int den = Math.Max(viTriMoc, idx);
                for (int i = tu; i <= den; i++)
                    datChon(ds[i], trangThaiMoi);
            }
            else
            {
                datChon(ds[idx], trangThaiMoi);
            }

            viTriMoc = idx;
            e.Handled = true;
            sauKhiDoi?.Invoke();
        }

        public static void CapNhatCheckBoxTatCa<T>(
            System.Windows.Controls.CheckBox chkTatCa,
            IEnumerable<T> danhSach,
            Func<T, bool> layChon)
        {
            CapNhatNhieuCheckBoxTatCa(danhSach, layChon, chkTatCa);
        }

        public static void CapNhatNhieuCheckBoxTatCa<T>(
            IEnumerable<T> danhSach,
            Func<T, bool> layChon,
            params System.Windows.Controls.CheckBox[] cacChkTatCa)
        {
            if (cacChkTatCa == null || cacChkTatCa.Length == 0) return;

            bool tatCaDaChon = false;
            if (danhSach != null)
            {
                int tong = 0;
                int daChon = 0;
                foreach (T item in danhSach)
                {
                    tong++;
                    if (layChon(item)) daChon++;
                }
                tatCaDaChon = tong > 0 && daChon == tong;
            }

            foreach (var cb in cacChkTatCa)
            {
                if (cb != null) cb.IsChecked = tatCaDaChon;
            }
        }

        private static List<T> LayDanhSachHienThi<T>(DataGrid grid) where T : class
        {
            var ds = new List<T>();
            foreach (object obj in grid.Items)
            {
                if (obj is T t) ds.Add(t);
            }
            return ds;
        }

        private static DependencyObject LayChaVisual(DependencyObject c)
        {
            if (c is ContentElement ce)
                return ContentOperations.GetParent(ce) ?? LogicalTreeHelper.GetParent(c);
            if (c is System.Windows.Media.Visual || c is System.Windows.Media.Media3D.Visual3D)
                return System.Windows.Media.VisualTreeHelper.GetParent(c);
            return LogicalTreeHelper.GetParent(c);
        }
    }

    public sealed class DvhcBoLoc
    {
        private List<DvhcItem> _moi = new List<DvhcItem>();
        private List<DvhcCuItem> _huyenCu = new List<DvhcCuItem>();
        private Dictionary<string, List<DvhcCuItem>> _xaCuTheoHuyen = new Dictionary<string, List<DvhcCuItem>>();
        private ILookup<string, AnhXaItem> _anhXaTheoXaCu;
        private Dictionary<string, DvhcItem> _dvhcTheoId = new Dictionary<string, DvhcItem>();

        public bool DaNap { get { return _anhXaTheoXaCu != null; } }

        public List<TinhItem> TinhCu { get; private set; } = new List<TinhItem>();
        public List<TinhItem> TinhMoi { get; private set; } = new List<TinhItem>();

        public List<DvhcItem> TatCaDvhc { get { return _moi; } }

        public void Nap(DvhcDuLieu dl)
        {
            if (dl == null) return;

            foreach (var x in dl.Cu)
            {
                x.Id = NhapLieu.ChuanHoaMotDong(x.Id);
                x.MaHuyen = NhapLieu.ChuanHoaMotDong(x.MaHuyen);
                x.Ten = NhapLieu.ChuanHoaMotDong(x.Ten);
            }
            foreach (var x in dl.Moi)
            {
                x.Id = NhapLieu.ChuanHoaMotDong(x.Id);
                x.MaHuyen = NhapLieu.ChuanHoaMotDong(x.MaHuyen);
                x.Ten = NhapLieu.ChuanHoaMotDong(x.Ten);
            }
            foreach (var x in dl.HuyenCu)
            {
                x.Id = NhapLieu.ChuanHoaMotDong(x.Id);
                x.MaHuyen = NhapLieu.ChuanHoaMotDong(x.MaHuyen);
                x.IdTinh = NhapLieu.ChuanHoaMotDong(x.IdTinh);
                x.Ten = NhapLieu.ChuanHoaMotDong(x.Ten);
            }
            foreach (var x in dl.TinhCu)
            {
                x.Id = NhapLieu.ChuanHoaMotDong(x.Id);
                x.Ten = NhapLieu.ChuanHoaMotDong(x.Ten);
            }
            foreach (var x in dl.TinhMoi)
            {
                x.Id = NhapLieu.ChuanHoaMotDong(x.Id);
                x.Ten = NhapLieu.ChuanHoaMotDong(x.Ten);
            }
            foreach (var x in dl.AnhXa)
            {
                x.IdDVHCCu = NhapLieu.ChuanHoaMotDong(x.IdDVHCCu);
                x.IdDVHC = NhapLieu.ChuanHoaMotDong(x.IdDVHC);
            }

            _moi = dl.Moi;
            _dvhcTheoId = dl.Moi.GroupBy(d => d.Id).ToDictionary(g => g.Key, g => g.First());
            _anhXaTheoXaCu = dl.AnhXa.ToLookup(a => a.IdDVHCCu);
            _huyenCu = dl.HuyenCu;
            TinhCu = dl.TinhCu;
            TinhMoi = dl.TinhMoi;

            _xaCuTheoHuyen = dl.Cu.Where(d => !string.IsNullOrWhiteSpace(d.MaHuyen))
                .GroupBy(d => ChuanMa(d.MaHuyen))
                .ToDictionary(g => g.Key, g =>
                    g.OrderBy(d => d.Ten, StringComparer.Create(CauHinh.ViVN, true)).ToList());
        }

        public List<DvhcCuItem> HuyenCu(string idTinhCu)
        {
            if (string.IsNullOrEmpty(idTinhCu)) return new List<DvhcCuItem>(_huyenCu);
            return _huyenCu.Where(h => string.Equals(h.IdTinh, idTinhCu, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        public List<DvhcCuItem> XaCu(string maHuyen)
        {
            List<DvhcCuItem> ds;
            return _xaCuTheoHuyen.TryGetValue(ChuanMa(maHuyen), out ds) ? ds : new List<DvhcCuItem>();
        }

        public List<DvhcItem> DvhcTuongUng(string idXaCu)
        {
            if (_anhXaTheoXaCu == null) return new List<DvhcItem>();
            return _anhXaTheoXaCu[idXaCu]
                .Select(a => a.IdDVHC).Distinct()
                .Select(id => { DvhcItem d; return _dvhcTheoId.TryGetValue(id, out d) ? d : null; })
                .Where(d => d != null)
                .ToList();
        }

        private static string ChuanMa(string ma)
        {
            if (string.IsNullOrWhiteSpace(ma)) return "";
            ma = ma.Trim();
            return ma.TrimStart('0').Length == 0 ? "0" : ma.TrimStart('0');
        }
    }

    public sealed class CuonTrangMuot
    {
        private readonly ScrollViewer _svChinh;

        private CuonTrangMuot(ScrollViewer svChinh)
        {
            _svChinh = svChinh;
        }

        public static CuonTrangMuot Gan(System.Windows.Controls.UserControl form, params DataGrid[] luoi)
        {
            var khung = form.Content as System.Windows.Controls.Panel;
            ScrollViewer sv = khung == null ? null : khung.Children.OfType<ScrollViewer>().FirstOrDefault();

            foreach (var g in luoi)
                g.SetValue(ScrollViewer.CanContentScrollProperty, false);

            var cuon = new CuonTrangMuot(sv);
            form.PreviewMouseWheel += cuon.OnPreviewMouseWheel;
            return cuon;
        }

        private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled || _svChinh == null) return;
            var d = e.OriginalSource as DependencyObject;
            if (d == null) return;

            ScrollViewer con = null;
            bool trongCombo = false;
            for (DependencyObject c = d; c != null; c = LayCha(c))
            {
                if (c.GetType().Name == "PopupRoot") return;
                if (c == _svChinh) break;
                if (c is System.Windows.Controls.ComboBox) trongCombo = true;
                else if (con == null && c is ScrollViewer) con = (ScrollViewer)c;
            }

            if (!trongCombo && con != null && (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift && con.ScrollableWidth > 0)
            {
                e.Handled = true;
                con.ScrollToHorizontalOffset(con.HorizontalOffset - e.Delta);
                return;
            }

            if (!trongCombo && con != null && CoTheCuon(con, e.Delta)) return;

            e.Handled = true;
            _svChinh.ScrollToVerticalOffset(_svChinh.VerticalOffset - e.Delta);
        }

        private static bool CoTheCuon(ScrollViewer sv, int delta)
        {
            if (sv.ScrollableHeight <= 0) return false;
            return delta > 0 ? sv.VerticalOffset > 0 : sv.VerticalOffset < sv.ScrollableHeight;
        }

        private static DependencyObject LayCha(DependencyObject c)
        {
            var ce = c as ContentElement;
            if (ce != null) return ContentOperations.GetParent(ce) ?? LogicalTreeHelper.GetParent(c);
            if (c is System.Windows.Media.Visual || c is System.Windows.Media.Media3D.Visual3D)
                return System.Windows.Media.VisualTreeHelper.GetParent(c);
            return LogicalTreeHelper.GetParent(c);
        }
    }

    public static class XlsxWriter
    {
        private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string Prolog = "<?xml version='1.0' encoding='UTF-8' standalone='yes'?>";

        private const string ContentTypes = Prolog +
            "<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'>" +
            "<Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/>" +
            "<Default Extension='xml' ContentType='application/xml'/>" +
            "<Override PartName='/xl/workbook.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'/>" +
            "<Override PartName='/xl/worksheets/sheet1.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/>" +
            "<Override PartName='/xl/styles.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml'/>" +
            "</Types>";

        private const string RootRels = Prolog +
            "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>" +
            "<Relationship Id='rId1' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument' Target='xl/workbook.xml'/>" +
            "</Relationships>";

        private const string WorkbookRels = Prolog +
            "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>" +
            "<Relationship Id='rId1' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet' Target='worksheets/sheet1.xml'/>" +
            "<Relationship Id='rId2' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles' Target='styles.xml'/>" +
            "</Relationships>";

        private const string Styles = Prolog +
            "<styleSheet xmlns='" + MainNs + "'>" +
            "<fonts count='2'><font><sz val='11'/><name val='Calibri'/></font><font><b/><sz val='11'/><name val='Calibri'/></font></fonts>" +
            "<fills count='3'><fill><patternFill patternType='none'/></fill><fill><patternFill patternType='gray125'/></fill>" +
            "<fill><patternFill patternType='solid'><fgColor rgb='FFDCEBFF'/><bgColor indexed='64'/></patternFill></fill></fills>" +
            "<borders count='1'><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
            "<cellStyleXfs count='1'><xf numFmtId='0' fontId='0' fillId='0' borderId='0'/></cellStyleXfs>" +
            "<cellXfs count='2'><xf numFmtId='0' fontId='0' fillId='0' borderId='0' xfId='0'/>" +
            "<xf numFmtId='0' fontId='1' fillId='2' borderId='0' xfId='0' applyFont='1' applyFill='1' applyAlignment='1'><alignment vertical='center'/></xf></cellXfs>" +
            "<cellStyles count='1'><cellStyle name='Normal' xfId='0' builtinId='0'/></cellStyles>" +
            "</styleSheet>";

        public static void Save(string path, string sheetName, IList<string> headers,
                                IList<string[]> rows, IList<double> widths)
        {
            using (var fs = new System.IO.FileStream(path, System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.None))
            using (var zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
            {
                AddText(zip, "[Content_Types].xml", ContentTypes);
                AddText(zip, "_rels/.rels", RootRels);
                AddText(zip, "xl/workbook.xml", Prolog +
                    "<workbook xmlns='" + MainNs + "' xmlns:r='" + RelNs + "'><sheets>" +
                    "<sheet name='" + Esc(SafeSheetName(sheetName)) + "' sheetId='1' r:id='rId1'/></sheets></workbook>");
                AddText(zip, "xl/_rels/workbook.xml.rels", WorkbookRels);
                AddText(zip, "xl/styles.xml", Styles);

                System.IO.Compression.ZipArchiveEntry entry = zip.CreateEntry("xl/worksheets/sheet1.xml", System.IO.Compression.CompressionLevel.Optimal);
                using (var w = new System.IO.StreamWriter(entry.Open(), new System.Text.UTF8Encoding(false)))
                {
                    WriteSheet(w, headers, rows, widths);
                }
            }
        }

        public static async Task<int> SaveStreamingAsync(
            string path,
            string sheetName,
            IList<string> headers,
            IList<double> widths,
            Func<Action<string[]>, CancellationToken, Task> writeRowsAsync,
            CancellationToken ct = default)
        {
            int rowCount = 0;
            try
            {
                using (var fs = new System.IO.FileStream(path, System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.None, 65536))
                using (var zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
                {
                    AddText(zip, "[Content_Types].xml", ContentTypes);
                    AddText(zip, "_rels/.rels", RootRels);
                    AddText(zip, "xl/workbook.xml", Prolog +
                        "<workbook xmlns='" + MainNs + "' xmlns:r='" + RelNs + "'><sheets>" +
                        "<sheet name='" + Esc(SafeSheetName(sheetName)) + "' sheetId='1' r:id='rId1'/></sheets></workbook>");
                    AddText(zip, "xl/_rels/workbook.xml.rels", WorkbookRels);
                    AddText(zip, "xl/styles.xml", Styles);

                    System.IO.Compression.ZipArchiveEntry entry = zip.CreateEntry("xl/worksheets/sheet1.xml", System.IO.Compression.CompressionLevel.Fastest);
                    using (var w = new System.IO.StreamWriter(entry.Open(), new System.Text.UTF8Encoding(false), 65536))
                    {
                        int cols = headers.Count;
                        WriteSheetHeader(w, headers, widths);
                        WriteRow(w, 1, headers, 1);

                        await writeRowsAsync(cells =>
                        {
                            ct.ThrowIfCancellationRequested();
                            rowCount++;
                            WriteRow(w, rowCount + 1, cells, 0);
                        }, ct).ConfigureAwait(false);

                        w.Write("</sheetData>");
                        w.Write("<autoFilter ref='A1:" + ColName(cols - 1) + (rowCount + 1) + "'/>");
                        w.Write("</worksheet>");
                        await w.FlushAsync().ConfigureAwait(false);
                    }
                }
                return rowCount;
            }
            catch
            {
                try { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); } catch { }
                throw;
            }
        }

        private static void WriteSheetHeader(System.IO.TextWriter w, IList<string> headers, IList<double> widths)
        {
            int cols = headers.Count;
            w.Write(Prolog);
            w.Write("<worksheet xmlns='" + MainNs + "'>");
            w.Write("<sheetViews><sheetView workbookViewId='0'>" +
                    "<pane ySplit='1' topLeftCell='A2' activePane='bottomLeft' state='frozen'/></sheetView></sheetViews>");

            w.Write("<cols>");
            for (int c = 0; c < cols; c++)
            {
                double width = c < widths.Count ? widths[c] : 15;
                w.Write("<col min='" + (c + 1) + "' max='" + (c + 1) + "' width='" +
                        width.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "' customWidth='1'/>");
            }
            w.Write("</cols>");
            w.Write("<sheetData>");
        }

        private static void WriteSheet(System.IO.TextWriter w, IList<string> headers, IList<string[]> rows, IList<double> widths)
        {
            int cols = headers.Count;

            w.Write(Prolog);
            w.Write("<worksheet xmlns='" + MainNs + "'>");
            w.Write("<sheetViews><sheetView workbookViewId='0'>" +
                    "<pane ySplit='1' topLeftCell='A2' activePane='bottomLeft' state='frozen'/></sheetView></sheetViews>");

            w.Write("<cols>");
            for (int c = 0; c < cols; c++)
            {
                double width = c < widths.Count ? widths[c] : 15;
                w.Write("<col min='" + (c + 1) + "' max='" + (c + 1) + "' width='" +
                        width.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "' customWidth='1'/>");
            }
            w.Write("</cols>");

            w.Write("<sheetData>");
            WriteRow(w, 1, headers, 1);
            for (int r = 0; r < rows.Count; r++)
            {
                WriteRow(w, r + 2, rows[r], 0);
            }
            w.Write("</sheetData>");

            w.Write("<autoFilter ref='A1:" + ColName(cols - 1) + (rows.Count + 1) + "'/>");
            w.Write("</worksheet>");
        }

        private static void WriteRow(System.IO.TextWriter w, int rowNumber, IList<string> cells, int style)
        {
            w.Write("<row r='" + rowNumber + "'>");
            for (int c = 0; c < cells.Count; c++)
            {
                string value = cells[c];
                if (string.IsNullOrEmpty(value)) continue;
                if (value.Length > 32000) value = value.Substring(0, 32000);

                w.Write("<c r='" + ColName(c) + rowNumber + "'" +
                        (style != 0 ? " s='" + style + "'" : string.Empty) +
                        " t='inlineStr'><is><t xml:space='preserve'>" + Esc(value) + "</t></is></c>");
            }
            w.Write("</row>");
        }

        private static void AddText(System.IO.Compression.ZipArchive zip, string name, string content)
        {
            System.IO.Compression.ZipArchiveEntry entry = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.Optimal);
            using (var w = new System.IO.StreamWriter(entry.Open(), new System.Text.UTF8Encoding(false)))
            {
                w.Write(content);
            }
        }

        private static string ColName(int index)
        {
            var sb = new System.Text.StringBuilder();
            for (int n = index + 1; n > 0; n = (n - 1) / 26)
            {
                sb.Insert(0, (char)('A' + (n - 1) % 26));
            }
            return sb.ToString();
        }

        private static string SafeSheetName(string name)
        {
            foreach (char c in new[] { ':', '\\', '/', '?', '*', '[', ']' })
            {
                name = name.Replace(c, ' ');
            }
            name = name.Trim();
            if (name.Length == 0) name = "Sheet1";
            return name.Length > 31 ? name.Substring(0, 31) : name;
        }

        private static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;

            var sb = new System.Text.StringBuilder(s.Length + 16);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '&') sb.Append("&amp;");
                else if (c == '<') sb.Append("&lt;");
                else if (c == '>') sb.Append("&gt;");
                else if (c == '\'') sb.Append("&apos;");
                else if (c == '"') sb.Append("&quot;");
                else if (c < 0x20 && c != '\t' && c != '\n' && c != '\r') continue;
                else if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                    {
                        sb.Append(c).Append(s[i + 1]);
                        i++;
                    }
                }
                else if (char.IsLowSurrogate(c)) continue;
                else if (c == '\uFFFE' || c == '\uFFFF') continue;
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }

    public static class PhanTrang
    {
        private const int SoTrangToiDa = 7;
        private const string DauRutGon = "...";

        public static List<string> LaySoTrang(int hienTai, int tong)
        {
            var kq = new List<string>();
            if (tong <= SoTrangToiDa)
            {
                for (int i = 1; i <= tong; i++) kq.Add(i.ToString());
                return kq;
            }

            kq.Add("1");
            if (hienTai > 3) kq.Add(DauRutGon);

            int dau = Math.Max(2, hienTai - 1);
            int cuoi = Math.Min(tong - 1, hienTai + 1);
            for (int i = dau; i <= cuoi; i++) kq.Add(i.ToString());

            if (hienTai < tong - 2) kq.Add(DauRutGon);
            kq.Add(tong.ToString());
            return kq;
        }

        public static void Ve(System.Windows.Controls.Panel khung, System.Windows.Controls.TextBlock tbTongTrang,
            System.Windows.Controls.TextBox txtSoTrang, int trang, int tongTrang, bool xoa, RoutedEventHandler khiBam)
        {
            khung.Children.Clear();

            if (xoa)
            {
                tbTongTrang.Text = "/ 0";
                txtSoTrang.Text = "0";
                return;
            }

            tbTongTrang.Text = "/ " + tongTrang;
            txtSoTrang.Text = trang.ToString();

            foreach (string so in LaySoTrang(trang, tongTrang))
            {
                if (so == DauRutGon)
                {
                    khung.Children.Add(new System.Windows.Controls.TextBlock
                    {
                        Text = DauRutGon,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(5, 0, 5, 0),
                        FontSize = 16
                    });
                    continue;
                }

                bool hienTai = int.Parse(so) == trang;
                var nut = new System.Windows.Controls.Button
                {
                    Content = so,
                    Width = 30,
                    Height = 30,
                    Margin = new Thickness(2, 0, 2, 0),
                    Background = hienTai ? System.Windows.Media.Brushes.LightSkyBlue : System.Windows.Media.Brushes.White,
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                nut.Click += khiBam;
                khung.Children.Add(nut);
            }
        }
    }

    public static class DieuHuongBanPhim
    {
        public static void Gan(
            FrameworkElement goc,
            bool chuyenBangEnter = true,
            UIElement oDauTien = null,
            System.Windows.Controls.Button nutLuu = null,
            bool boQuaDataGrid = true)
        {
            if (goc == null) return;

            bool tuChuot = false;

            goc.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((s, e) =>
            {
                tuChuot = true;
                goc.Dispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.Input,
                    new Action(() => tuChuot = false));
            }), true);

            goc.Loaded += (s, e) =>
            {
                ChuanHoaTabStop(goc, boQuaDataGrid);
                if (oDauTien != null && oDauTien.IsVisible && oDauTien.IsEnabled)
                {
                    goc.Dispatcher.BeginInvoke(
                        System.Windows.Threading.DispatcherPriority.Loaded,
                        new Action(() => DatFocus(oDauTien)));
                }
            };

            goc.AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((s, e) =>
            {
                if (!(e.NewFocus is FrameworkElement el)) return;

                var cboCha = TimCha<System.Windows.Controls.ComboBox>(el, goc);
                if (cboCha != null && cboCha.IsEditable && cboCha.IsTabStop)
                    cboCha.IsTabStop = false;

                var dpCha = TimCha<System.Windows.Controls.DatePicker>(el, goc);
                if (dpCha != null && dpCha.IsTabStop)
                    dpCha.IsTabStop = false;

                FrameworkElement mucCuon = (FrameworkElement)cboCha ?? (FrameworkElement)dpCha ?? el;
                mucCuon.BringIntoView(new Rect(0, -48, Math.Max(1, mucCuon.ActualWidth), Math.Max(1, mucCuon.ActualHeight) + 96));

                if (tuChuot) return;

                if (el is System.Windows.Controls.TextBox tb && !tb.IsReadOnly)
                {
                    tb.Dispatcher.BeginInvoke(
                        System.Windows.Threading.DispatcherPriority.Input,
                        new Action(() =>
                        {
                            if (tb.IsKeyboardFocused) tb.SelectAll();
                        }));
                }
                else if (el is System.Windows.Controls.PasswordBox pb)
                {
                    pb.Dispatcher.BeginInvoke(
                        System.Windows.Threading.DispatcherPriority.Input,
                        new Action(() =>
                        {
                            if (pb.IsKeyboardFocused) pb.SelectAll();
                        }));
                }
            }), true);

            goc.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
                {
                    if (nutLuu != null && nutLuu.IsVisible && nutLuu.IsEnabled)
                    {
                        e.Handled = true;
                        nutLuu.Focus();
                        nutLuu.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    }
                    return;
                }

                if (e.Key == Key.Tab)
                {
                    if (Keyboard.FocusedElement is DependencyObject cur)
                    {
                        var cbo = TimCha<System.Windows.Controls.ComboBox>(cur, goc);
                        if (cbo != null && cbo.IsDropDownOpen)
                        {
                            cbo.IsDropDownOpen = false;
                            e.Handled = true;
                            bool lui = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
                            ChuyenFocus(cbo, lui);
                            return;
                        }

                        var dp = TimCha<System.Windows.Controls.DatePicker>(cur, goc);
                        if (dp != null && dp.IsDropDownOpen)
                        {
                            dp.IsDropDownOpen = false;
                            e.Handled = true;
                            bool lui = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
                            ChuyenFocus(dp, lui);
                            return;
                        }
                    }
                    return;
                }

                if ((e.Key == Key.Space || e.Key == Key.Down) && Keyboard.Modifiers == ModifierKeys.None)
                {
                    if (Keyboard.FocusedElement is DependencyObject cur)
                    {
                        var cbo = TimCha<System.Windows.Controls.ComboBox>(cur, goc);
                        if (cbo != null && cbo.IsReadOnly && !cbo.IsDropDownOpen)
                        {
                            cbo.IsDropDownOpen = true;
                            e.Handled = true;
                            return;
                        }
                    }
                }

                if (e.Key != Key.Enter) return;

                if (Keyboard.Modifiers == ModifierKeys.Control)
                {
                    if (nutLuu != null && nutLuu.IsVisible && nutLuu.IsEnabled)
                    {
                        e.Handled = true;
                        nutLuu.Focus();
                        nutLuu.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    }
                    return;
                }

                if (!chuyenBangEnter || Keyboard.Modifiers != ModifierKeys.None) return;
                if (!(Keyboard.FocusedElement is DependencyObject dangFocus)) return;

                if (TimCha<System.Windows.Controls.Primitives.ButtonBase>(dangFocus, goc) != null)
                    return;

                var combo = TimCha<System.Windows.Controls.ComboBox>(dangFocus, goc);
                if (combo != null)
                {
                    if (combo.IsDropDownOpen) return;
                    e.Handled = true;
                    ChuyenFocus(combo, false);
                    return;
                }

                var datePicker = TimCha<System.Windows.Controls.DatePicker>(dangFocus, goc);
                if (datePicker != null)
                {
                    if (datePicker.IsDropDownOpen) return;
                    e.Handled = true;
                    ChuyenFocus(datePicker, false);
                    return;
                }

                if (dangFocus is System.Windows.Controls.TextBox textBox)
                {
                    if (textBox.AcceptsReturn) return;
                    e.Handled = true;
                    ChuyenFocus(textBox, false);
                    return;
                }

                if (dangFocus is System.Windows.Controls.PasswordBox passBox)
                {
                    e.Handled = true;
                    ChuyenFocus(passBox, false);
                }
            };
        }

        private static void DatFocus(UIElement target)
        {
            if (target is System.Windows.Controls.ComboBox cbo && cbo.IsEditable)
            {
                var inner = TimCon<System.Windows.Controls.TextBox>(cbo);
                if (inner != null) { inner.Focus(); return; }
            }
            else if (target is System.Windows.Controls.DatePicker dp)
            {
                var inner = TimCon<System.Windows.Controls.Primitives.DatePickerTextBox>(dp);
                if (inner != null) { inner.Focus(); return; }
            }
            target.Focus();
        }

        private static void ChuyenFocus(DependencyObject target, bool lui)
        {
            UIElement anchor = target as UIElement;
            if (target is System.Windows.Controls.ComboBox cbo && cbo.IsEditable)
            {
                var inner = TimCon<System.Windows.Controls.TextBox>(cbo);
                if (inner != null) anchor = inner;
            }
            else if (target is System.Windows.Controls.DatePicker dp)
            {
                var inner = TimCon<System.Windows.Controls.Primitives.DatePickerTextBox>(dp);
                if (inner != null) anchor = inner;
            }

            if (anchor == null) return;
            if (!anchor.IsKeyboardFocusWithin) anchor.Focus();
            anchor.MoveFocus(new TraversalRequest(lui ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next));
        }

        private static void ChuanHoaTabStop(DependencyObject goc, bool boQuaDataGrid)
        {
            DuyetCayVisual(goc, cur =>
            {
                if (cur is System.Windows.Controls.ComboBox cbo)
                {
                    if (cbo.IsEditable) cbo.IsTabStop = false;
                }
                else if (cur is System.Windows.Controls.DatePicker dp)
                {
                    dp.IsTabStop = false;
                }
                else if (cur is System.Windows.Controls.ScrollViewer sv)
                {
                    if (TimCha<System.Windows.Controls.TextBox>(sv, goc) == null)
                    {
                        sv.Focusable = false;
                        sv.IsTabStop = false;
                    }
                }
                else if (cur is System.Windows.Controls.TextBox tb)
                {
                    if (tb.IsReadOnly && TimCha<System.Windows.Controls.ComboBox>(tb, goc) == null)
                        tb.IsTabStop = false;
                }
                else if (boQuaDataGrid && cur is System.Windows.Controls.DataGrid dg)
                {
                    KeyboardNavigation.SetTabNavigation(dg, KeyboardNavigationMode.None);
                    dg.IsTabStop = false;
                }
            });
        }

        private static void DuyetCayVisual(DependencyObject root, Action<DependencyObject> xuLy)
        {
            if (root == null) return;
            int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
                xuLy(child);
                DuyetCayVisual(child, xuLy);
            }
        }

        private static T TimCha<T>(DependencyObject cur, DependencyObject gioiHan) where T : DependencyObject
        {
            while (cur != null)
            {
                if (cur is T kq) return kq;
                if (ReferenceEquals(cur, gioiHan)) break;
                cur = System.Windows.Media.VisualTreeHelper.GetParent(cur) ?? LogicalTreeHelper.GetParent(cur);
            }
            return null;
        }

        private static T TimCon<T>(DependencyObject root) where T : DependencyObject
        {
            if (root == null) return null;
            int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
                if (child is T kq) return kq;
                var sub = TimCon<T>(child);
                if (sub != null) return sub;
            }
            return null;
        }
    }
}