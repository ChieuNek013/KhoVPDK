#nullable disable

using System;
using System.Data;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.SqlClient;

namespace UI
{
    public partial class ChiTietBanDo : System.Windows.Controls.UserControl, IRecordTab
    {
        private static readonly CultureInfo ViVn = new CultureInfo("vi-VN");

        private int _idHoSoBD;
        private bool _loadedOnce;
        private BanDoDetail _detail;

        public bool HasChanges { get; private set; }

        public ChiTietBanDo()
        {
            InitializeComponent();
            btnEdit.Click += BtnEdit_Click;
        }

        public ChiTietBanDo(int idHoSoBD) : this()
        {
            _idHoSoBD = idHoSoBD;
            Loaded += ChiTietBanDo_Loaded;
        }

        private async void ChiTietBanDo_Loaded(object sender, RoutedEventArgs e)
        {
            if (_loadedOnce) return;
            _loadedOnce = true;
            await LoadAsync(_idHoSoBD);
        }

        #region Nạp dữ liệu

        public async Task LoadAsync(int idHoSoBD)
        {
            _idHoSoBD = idHoSoBD;
            loadingOverlay.Visibility = Visibility.Visible;
            try
            {
                BanDoDetail d = await FetchAsync(idHoSoBD);
                if (d == null)
                {
                    System.Windows.MessageBox.Show("Không tìm thấy hồ sơ bản đồ (có thể đã bị xóa).", "Thông báo",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                _detail = d;
                DataContext = d;
                txtNoiDung.Text = d.NoiDung;
                txtGhiChu.Text = d.GhiChu;
                ApplyStatusBadge(d);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show("Không tải được chi tiết hồ sơ bản đồ:\n" + ex.Message, "Lỗi",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                loadingOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private static async Task<BanDoDetail> FetchAsync(int idHoSoBD)
        {
            const string sql = "sp_HoSoBanDo_LayChiTiet";

            using (var conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync();
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@Id", SqlDbType.Int).Value = idHoSoBD;
                    using (var r = await cmd.ExecuteReaderAsync())
                    {
                        if (!await r.ReadAsync()) return null;

                        var d = new BanDoDetail();
                        d.MaHoSo = Or(Chu(r, "MaHoSo"));
                        d.TenHoSo = Or(Chu(r, "TieuDeNoiDungBD"));
                        d.SoHoSo = Or(Chu(r, "TapBDSo"));
                        d.LoaiHoSo = Or(Chu(r, "TenLoaiHS"));
                        d.NhomHoSo = Or(Chu(r, "TenLinhVuc"));

                        int? tongTo = So(r, "TongToBanDo");
                        if (!tongTo.HasValue || tongTo.Value == 0) tongTo = So(r, "SoToChiTiet");
                        d.SoQuyetDinhGiay = tongTo.HasValue ? tongTo.Value.ToString("N0", ViVn) : "—";

                        d.TinhTrang = Or(Chu(r, "TenTinhTrangHS"));
                        d.ThoiHanBaoQuan = Or(Chu(r, "TenThoiHan"));
                        d.TinhChatTaiLieu = Or(Chu(r, "TenPhamViCC"));
                        d.NgayBatDau = Ngay(r, "NgayDoVe");
                        d.NgayKetThuc = Ngay(r, "NgayTaiLieu");

                        d.Kho = Or(Chu(r, "TenKho"));
                        d.Ke = Or(Chu(r, "TenKe"));
                        d.Ngan = Or(Chu(r, "TenNgan"));
                        d.Hop = Or(Chu(r, "SoDia"));
                        d.HasLocation = So(r, "ID_Ngan").HasValue;

                        d.XaCu = Or(Chu(r, "TenXaCu"));
                        d.HuyenCu = Or(Chu(r, "TenHuyenCu"));
                        d.TinhCu = Or(Chu(r, "TenTinhCu"));
                        d.XaMoi = Or(Chu(r, "TenXaMoi"));
                        d.TinhMoi = Or(Chu(r, "TenTinhMoi"));

                        d.NoiDung = Chu(r, "TieuDeNoiDungBD") ?? string.Empty;
                        d.GhiChu = Chu(r, "GhiChu") ?? string.Empty;
                        return d;
                    }
                }
            }
        }

        private static string Chu(SqlDataReader r, string cot)
        {
            int i = r.GetOrdinal(cot);
            return r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i));
        }

        private static int? So(SqlDataReader r, string cot)
        {
            int i = r.GetOrdinal(cot);
            return r.IsDBNull(i) ? (int?)null : Convert.ToInt32(r.GetValue(i));
        }

        private static string Ngay(SqlDataReader r, string cot)
        {
            int i = r.GetOrdinal(cot);
            return r.IsDBNull(i) ? "—" : Convert.ToDateTime(r.GetValue(i)).ToString("dd/MM/yyyy");
        }

        private static string Or(string s) => string.IsNullOrWhiteSpace(s) ? "—" : s.Trim();

        #endregion

        #region Trạng thái (badge)

        private void ApplyStatusBadge(BanDoDetail d)
        {
            string text, bg, border, fg, dot;
            if (!d.HasLocation)
            {
                text = "CHƯA CÓ VỊ TRÍ LƯU TRỮ"; bg = "#F1F5F9"; border = "#CBD5E1"; fg = "#475569"; dot = "#64748B";
            }
            else
            {
                text = "ĐANG TRONG KHO"; bg = "#DCFCE7"; border = "#86EFAC"; fg = "#166534"; dot = "#15803D";
            }

            badgeText.Text = text;
            badgeText.Foreground = Brush(fg);
            badgeBorder.Background = Brush(bg);
            badgeBorder.BorderBrush = Brush(border);
            badgeDot.Fill = Brush(dot);
        }

        private static System.Windows.Media.Brush Brush(string hex)
            => (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(hex);

        #endregion

        #region Chỉnh sửa

        private async void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (_detail == null) return;

            var w = new ChinhSuaHSBanDo(_idHoSoBD) { Owner = Window.GetWindow(this) };
            if (w.ShowDialog() == true)
            {
                HasChanges = true;
                await LoadAsync(_idHoSoBD);
            }
        }

        #endregion

        #region Models (DataContext của màn hình)

        public sealed class BanDoDetail
        {
            public string MaHoSo { get; set; } = string.Empty;
            public string TenHoSo { get; set; } = string.Empty;
            public string SoHoSo { get; set; } = string.Empty;
            public string LoaiHoSo { get; set; } = string.Empty;
            public string NhomHoSo { get; set; } = string.Empty;
            public string SoQuyetDinhGiay { get; set; } = string.Empty;

            public string TinhTrang { get; set; } = string.Empty;
            public string ThoiHanBaoQuan { get; set; } = string.Empty;
            public string TinhChatTaiLieu { get; set; } = string.Empty;
            public string NgayBatDau { get; set; } = string.Empty;
            public string NgayKetThuc { get; set; } = string.Empty;

            public string Kho { get; set; } = string.Empty;
            public string Ke { get; set; } = string.Empty;
            public string Ngan { get; set; } = string.Empty;
            public string Hop { get; set; } = string.Empty;
            public bool HasLocation { get; set; }

            public string TinhCu { get; set; } = string.Empty;
            public string HuyenCu { get; set; } = string.Empty;
            public string XaCu { get; set; } = string.Empty;
            public string TinhMoi { get; set; } = string.Empty;
            public string XaMoi { get; set; } = string.Empty;

            public string NoiDung { get; set; } = string.Empty;
            public string GhiChu { get; set; } = string.Empty;
        }

        #endregion
    }
}