#nullable enable
using Microsoft.Data.SqlClient;
using System.Data;
using System.Globalization;
using System.Windows;

namespace UI
{
    public partial class ThongTinHoSo : System.Windows.Controls.UserControl, IRecordTab
    {
        private static readonly CultureInfo ViVn = new CultureInfo("vi-VN");

        private const string TenTinhCu = "";
        private const string TenTinhMoi = "";

        private int _idHoSo;
        private bool _loadedOnce;
        private HoSoDetail? _detail;

        public bool HasChanges { get; private set; }

        public ThongTinHoSo()
        {
            InitializeComponent();
        }

        public ThongTinHoSo(int idHoSo) : this()
        {
            _idHoSo = idHoSo;
            Loaded += RecordDetails_Loaded;
        }

        private async void RecordDetails_Loaded(object sender, RoutedEventArgs e)
        {
            if (_loadedOnce) return;
            _loadedOnce = true;
            await LoadAsync(_idHoSo);
        }

        #region Load

        public async Task LoadAsync(int idHoSo)
        {
            _idHoSo = idHoSo;
            loadingOverlay.Visibility = Visibility.Visible;
            try
            {
                HoSoDetail? d = await FetchAsync(idHoSo);
                if (d == null)
                {
                    System.Windows.MessageBox.Show("Không tìm thấy hồ sơ (có thể đã bị xóa).", "Thông báo",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                _detail = d;
                DataContext = d;
                txtNoiDung.Text = d.NoiDung;
                txtGhiChu.Text = d.GhiChu;

                dgThuaDat.ItemsSource = null;
                dgThuaDat.ItemsSource = d.ThuaDat;
                tbNoThua.Visibility = d.ThuaDat.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

                ApplyStatusBadge(d);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show("Không tải được chi tiết hồ sơ:\n" + ex.Message, "Lỗi",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                loadingOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private static async Task<HoSoDetail?> FetchAsync(int idHoSo)
        {
            using (var conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync();

                var d = new HoSoDetail();

                const string sqlMain = "sp_HoSo_LayChiTiet";

                using (var cmd = new SqlCommand(sqlMain, conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@Id", idHoSo);
                    using (var r = await cmd.ExecuteReaderAsync())
                    {
                        if (!await r.ReadAsync()) return null;

                        d.MaHoSo = Or(r.Str("MaHoSo"));
                        d.SoHoSo = Or(r.Str("SoHoSo"));
                        d.TenHoSo = Or(r.Str("TenHoSo"));
                        d.LoaiHoSo = Or(r.Str("TenLoaiHS"));
                        d.NhomHoSo = Or(r.Str("TenLinhVuc"));
                        d.SoQuyetDinhGiay = Or(r.Str("SoQDGiay"));

                        d.TinhTrang = Or(r.Str("TenTinhTrangHS"));
                        d.ThoiHanBaoQuan = Or(r.Str("TenThoiHan"));
                        d.TinhChatTaiLieu = Or(r.Str("TenPhamViCC"));
                        d.NgayBatDau = FormatDate(r.Date("NgayBatDau"));
                        d.NgayKetThuc = FormatDate(r.Date("NgayKetThuc"));
                        d.TongSoVanBan = FormatInt(r.Int("SoLuongVB"));
                        d.SoToGiay = FormatInt(r.Int("SoLuongTo"));
                        d.SoTrang = FormatInt(r.Int("SoLuongTrang"));

                        d.Kho = Or(r.Str("TenKho"));
                        d.Ke = Or(r.Str("TenKe"));
                        d.Ngan = Or(r.Str("TenNgan"));
                        d.Hop = Or(r.Str("TenHop"));
                        d.HasLocation = r.Int("ID_Hop").HasValue;

                        d.XaCu = Or(r.Str("TEN_KVHC"));
                        d.XaMoi = Or(r.Str("TenDVHC"));
                        d.HuyenCu = Or(r.Str("TenHuyenCu"));
                        d.TinhCu = Or(FirstNonEmpty(r.Str("TenTinhCu"), TenTinhCu));
                        d.TinhMoi = Or(FirstNonEmpty(r.Str("TenTinhMoi"), TenTinhMoi));

                        d.NoiDung = string.Empty;
                        d.GhiChu = r.Str("GhiChu");
                    }
                }

                const string sqlThua = "sp_HoSo_LayThuaDat";

                using (var cmd = new SqlCommand(sqlThua, conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@Id", idHoSo);
                    using (var r = await cmd.ExecuteReaderAsync())
                    {
                        while (await r.ReadAsync())
                        {
                            string dtRaw = r.Str("DienTich") ?? string.Empty;
                            string dtText;
                            if (decimal.TryParse(dtRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal dt))
                                dtText = dt.ToString("#,##0.##", ViVn) + " m²";
                            else
                                dtText = Or(dtRaw);
                            d.ThuaDat.Add(new ThuaDatInfo
                            {
                                STT = d.ThuaDat.Count + 1 + "",
                                SoTo = Or(r.Str("SoTo")),
                                SoThua = Or(r.Str("SoThua")),
                                DienTich = dtText,
                                LoaiDat = Or(r.Str("LoaiDat"))
                            });
                        }
                    }
                }

                try
                {
                    using (var cmd = new SqlCommand("sp_MuonTra_KiemTraDangMuon", conn))
                    {
                        cmd.CommandType = CommandType.StoredProcedure;
                        cmd.Parameters.AddWithValue("@Id", idHoSo);
                        d.IsBorrowed = (await cmd.ExecuteScalarAsync()) != null;
                    }
                }
                catch (SqlException)
                {
                    d.IsBorrowed = false;
                }

                return d;
            }
        }

        private static string FirstNonEmpty(string? a, string? b)
            => !string.IsNullOrWhiteSpace(a) ? a! : (b ?? string.Empty);

        private static string Or(string? s) => string.IsNullOrWhiteSpace(s) ? "—" : s.Trim();
        private static string FormatDate(DateTime? d) => d.HasValue ? d.Value.ToString("dd/MM/yyyy") : "—";
        private static string FormatInt(int? v) => v.HasValue ? v.Value.ToString("N0", ViVn) : "—";

        #endregion

        #region Trạng thái (badge)

        private void ApplyStatusBadge(HoSoDetail d)
        {
            string text, bg, border, fg, dot;

            if (d.IsBorrowed)
            {
                text = "ĐANG ĐƯỢC MƯỢN"; bg = "#FEF3C7"; border = "#FCD34D"; fg = "#92400E"; dot = "#D97706";
            }
            else if (!d.HasLocation)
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
            => (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(hex)!;

        #endregion

        #region Chỉnh sửa

        private async void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (_detail == null) return;

            var w = new ChinhSuaHSDatDai(_idHoSo) { Owner = Window.GetWindow(this) };
            if (w.ShowDialog() == true)
            {
                HasChanges = true;
                await LoadAsync(_idHoSo);
            }
        }

        #endregion

        #region Models (DataContext của màn hình)

        public sealed class HoSoDetail
        {
            public string MaHoSo { get; set; } = string.Empty;
            public string SoHoSo { get; set; } = string.Empty;
            public string TenHoSo { get; set; } = string.Empty;
            public string LoaiHoSo { get; set; } = string.Empty;
            public string NhomHoSo { get; set; } = string.Empty;
            public string SoQuyetDinhGiay { get; set; } = string.Empty;

            public string TinhTrang { get; set; } = string.Empty;
            public string ThoiHanBaoQuan { get; set; } = string.Empty;
            public string TinhChatTaiLieu { get; set; } = string.Empty;
            public string NgayBatDau { get; set; } = string.Empty;
            public string NgayKetThuc { get; set; } = string.Empty;
            public string TongSoVanBan { get; set; } = string.Empty;
            public string SoToGiay { get; set; } = string.Empty;
            public string SoTrang { get; set; } = string.Empty;

            public string Kho { get; set; } = string.Empty;
            public string Ke { get; set; } = string.Empty;
            public string Ngan { get; set; } = string.Empty;
            public string Hop { get; set; } = string.Empty;
            public bool HasLocation { get; set; }
            public bool IsBorrowed { get; set; }

            public string TinhCu { get; set; } = string.Empty;
            public string HuyenCu { get; set; } = string.Empty;
            public string XaCu { get; set; } = string.Empty;
            public string TinhMoi { get; set; } = string.Empty;
            public string XaMoi { get; set; } = string.Empty;

            public string NoiDung { get; set; } = string.Empty;
            public string GhiChu { get; set; } = string.Empty;

            public List<ThuaDatInfo> ThuaDat { get; } = new List<ThuaDatInfo>();
            public string SoThuaDat => ThuaDat.Count.ToString();
        }

        public sealed class ThuaDatInfo
        {
            public string STT { get; set; } = string.Empty;
            public string SoTo { get; set; } = string.Empty;
            public string SoThua { get; set; } = string.Empty;
            public string DienTich { get; set; } = string.Empty;
            public string LoaiDat { get; set; } = string.Empty;
        }

        #endregion
    }
}