using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Data.SqlClient;

namespace UI
{
    public partial class TraCuuMuonTra : System.Windows.Controls.UserControl, INotifyPropertyChanged
    {
        #region Trường dữ liệu và thuộc tính

        private List<HoSo> _dong = new List<HoSo>();
        private readonly Dictionary<string, HoSo> _daChon = new Dictionary<string, HoSo>();
        private System.Windows.Controls.CheckBox? _chkTatCa;
        private int _viTriMocChon = -1;
        private int _trang = 1;
        private int _kichThuocTrang = 50;
        private int _tongTrang = 1;
        private int _tongSo = 0;
        private bool _daNap = false;

        private bool _dangNapCombo = false;
        private BoLoc _boLoc = new BoLoc();

        private int _selectedCount;
        public int SelectedCount
        {
            get => _selectedCount;
            set { _selectedCount = value; OnPropertyChanged(); }
        }

        public event EventHandler<List<HoSo>>? RequestLapPhieuMuon;

        private static readonly HashSet<string> CotNhomPhai = new HashSet<string>
        {
            "Kho", "Ngăn", "Kệ", "Ghi chú", "Thao tác"
        };

        private static readonly HashSet<string> CotToiGian = new HashSet<string>
        {
            "STT", "Mã hồ sơ", "Số hồ sơ", "Tên hồ sơ", "Kho", "Ngăn", "Kệ", "Thao tác"
        };

        private readonly Dictionary<string, System.Windows.Controls.CheckBox> _chkCotTheoTen = new Dictionary<string, System.Windows.Controls.CheckBox>();
        private bool _dangDongBoChonCot;
        #endregion

        #region INotifyPropertyChanged
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        #endregion

        public TraCuuMuonTra()
        {
            InitializeComponent();
            this.DataContext = this;
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: false, boQuaDataGrid: false);
            this.Loaded += TraCuuMuonTra_Loaded;
            cboNhomHoSo.SelectionChanged += CboNhomHoSo_SelectionChanged;
        }

        private async void TraCuuMuonTra_Loaded(object sender, RoutedEventArgs e)
        {
            if (_daNap) return;
            _daNap = true;
            KhoiTaoMenuChonCot();
            ApDungXuongDong();
            _dong = new List<HoSo>();
            if (tbTotalPages != null) tbTotalPages.Text = "/ 0";
            if (txtPageNumber != null) txtPageNumber.Text = "0";
            if (PageButtonsPanel != null) PageButtonsPanel.Children.Clear();

            _dangNapCombo = true;
            try
            {
                await Task.WhenAll(
                    NapDanhSachComboAsync(cboLoaiHoSo, "sp_LoaiHS_LayTenChuaXoa", "Lỗi tải Loại hồ sơ"),
                    NapDanhSachComboAsync(cboNhomHoSo, "sp_LinhVuc_LayTenChuaXoa", "Lỗi tải Nhóm hồ sơ"),
                    NapDanhSachComboAsync(cboTinhTrang, "sp_TinhTrangHS_LayTenTheoID", "Lỗi tải tình trạng hồ sơ"));
            }
            finally
            {
                _dangNapCombo = false;
            }
        }

        #region Nạp danh mục
        private async Task NapDanhSachComboAsync(System.Windows.Controls.ComboBox cbo, string tenSp, string tieuDeLoi)
        {
            try
            {
                List<string> ds = await Db.GetNamesAsync(tenSp);
                cbo.Items.Clear();
                foreach (string ten in ds) cbo.Items.Add(ten);
            }
            catch (Exception ex) { ThongBao.BaoLoi(tieuDeLoi, ex); }
        }

        private async void CboNhomHoSo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNapCombo) return;
            try
            {
                await NapLaiLoaiHoSoAsync(cboNhomHoSo.SelectedItem?.ToString() ?? string.Empty);
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Lỗi khi tải Loại hồ sơ", ex);
            }
        }

        private async void CboLoaiHoSo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNapCombo) return;

            string loai = cboLoaiHoSo.SelectedItem?.ToString() ?? string.Empty;
            if (loai.Length == 0) return;
            if (cboNhomHoSo.SelectedItem != null) return;

            try
            {
                List<string> ds = await Db.GetNamesAsync("sp_LinhVuc_LayTheoLoaiHS", Db.P("@Loai", loai));
                if (ds.Count == 0) return;

                _dangNapCombo = true;
                try { cboNhomHoSo.SelectedItem = ds[0]; }
                finally { _dangNapCombo = false; }
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Lỗi khi tải Nhóm hồ sơ", ex);
            }
        }

        private async Task NapLaiLoaiHoSoAsync(string nhom)
        {
            List<string> ds;
            if (nhom.Length == 0)
                ds = await Db.GetNamesAsync("sp_LoaiHS_LayTenChuaXoa");
            else
                ds = await Db.GetNamesAsync("sp_LoaiHS_LayTheoTenLinhVuc", Db.P("@Nhom", nhom));

            _dangNapCombo = true;
            try
            {
                cboLoaiHoSo.Items.Clear();
                foreach (string ten in ds) cboLoaiHoSo.Items.Add(ten);
                cboLoaiHoSo.SelectedIndex = -1;
            }
            finally
            {
                _dangNapCombo = false;
            }
        }
        #endregion

        #region Sự kiện giao diện
        private async void CboPageSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_daNap) return;
            if (!(cboPageSize.SelectedItem is ComboBoxItem item)) return;
            if (!int.TryParse(item.Content?.ToString(), out int size) || size == _kichThuocTrang) return;

            _kichThuocTrang = size;
            if (_tongSo == 0) return;

            _tongTrang = Math.Max(1, (int)Math.Ceiling((double)_tongSo / _kichThuocTrang));
            _trang = 1;
            await NapTrangAsync();
        }

        private async void BtnSearch_Click(object sender, RoutedEventArgs e) => await TimKiemAsync();

        private async void TxtTimKiemNhanh_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter) await TimKiemAsync();
        }

        private async void BtnClearFilter_Click(object sender, RoutedEventArgs e)
        {
            txtMaHoSo.Text = ""; txtSoHoSo.Text = ""; txtTenHoSo.Text = "";

            _dangNapCombo = true;
            try
            {
                cboLoaiHoSo.SelectedIndex = -1; cboNhomHoSo.SelectedIndex = -1; cboTinhChatTaiLieu.SelectedIndex = -1; cboTinhTrang.SelectedIndex = -1;
            }
            finally
            {
                _dangNapCombo = false;
            }

            _dong.Clear(); dgPerson.ItemsSource = null; _daChon.Clear(); SelectedCount = 0;
            _viTriMocChon = -1;
            _tongSo = 0; _tongTrang = 1; _trang = 1;
            CapNhatChonTatCa();
            CapNhatPhanTrang(true);
            tbStatus.Text = string.Empty;

            try { await NapLaiLoaiHoSoAsync(string.Empty); }
            catch (Exception ex) { ThongBao.BaoLoi("Lỗi khi tải Loại hồ sơ", ex); }
        }

        private void BtnXem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button btn && btn.Tag != null)
            {
                string maHoSo = btn.Tag.ToString() ?? string.Empty;
                ThongBao.ThongTin($"Xem chi tiết hồ sơ: {maHoSo}", "Thông báo", System.Windows.Window.GetWindow(this));
            }
        }

        private void BtnLapPhieuMuon_Click(object sender, RoutedEventArgs e)
        {
            List<HoSo> selected = _daChon.Values.OrderBy(x => x.Stt).ToList();
            if (selected.Count == 0)
            {
                ThongBao.CanhBao("Vui lòng tick chọn ít nhất 1 hồ sơ trong danh sách!", "Thông báo", System.Windows.Window.GetWindow(this));
                return;
            }
            RequestLapPhieuMuon?.Invoke(this, selected);
        }

        private void ChkAll_Loaded(object sender, RoutedEventArgs e)
        {
            _chkTatCa = sender as System.Windows.Controls.CheckBox;
            CapNhatChonTatCa();
        }

        private void ChkAll_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is System.Windows.Controls.CheckBox cb)) return;
            _chkTatCa = cb;
            bool value = cb.IsChecked == true;
            foreach (HoSo r in _dong) r.IsSelected = value;
            _viTriMocChon = -1;
            DongBoDanhSachDaChon();
        }

        private void CheckBox_Click(object sender, RoutedEventArgs e)
        {
            ChonNhieuDongHelper.XuLyCheckBoxClick<HoSo>(
                dgPerson, sender, ref _viTriMocChon,
                (r, v) => r.IsSelected = v,
                DongBoDanhSachDaChon);
        }

        private void DgPerson_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            DependencyObject? d = e.OriginalSource as DependencyObject;
            while (d != null && !(d is DataGridRow))
            {
                if (d is System.Windows.Controls.Primitives.ScrollBar) return;
                if (d is System.Windows.Controls.Primitives.DataGridColumnHeader) return;
                d = LayCha(d);
            }

            if (d == null) return;

            ChonNhieuDongHelper.XuLyShiftClickDong<HoSo>(
                dgPerson, e, ref _viTriMocChon,
                r => r.IsSelected,
                (r, v) => r.IsSelected = v,
                DongBoDanhSachDaChon);
        }

        private static DependencyObject? LayCha(DependencyObject d)
        {
            if (d is Visual || d is System.Windows.Media.Media3D.Visual3D)
                return VisualTreeHelper.GetParent(d);
            return LogicalTreeHelper.GetParent(d);
        }

        #region Tùy chỉnh hiển thị cột & Xuống dòng

        private void KhoiTaoMenuChonCot()
        {
            if (dgPerson == null || pnlCotHoSo == null || pnlCotKho == null) return;
            if (_chkCotTheoTen.Count > 0) return;

            var chkStyle = TryFindResource("CustomFlatCheckBox") as Style;

            foreach (DataGridColumn col in dgPerson.Columns)
            {
                string? header = col.Header as string;
                if (string.IsNullOrWhiteSpace(header)) continue;

                var chk = new System.Windows.Controls.CheckBox
                {
                    Content = header,
                    IsChecked = col.Visibility == Visibility.Visible,
                    Margin = new Thickness(0, 0, 0, 5),
                    FontSize = 12.5,
                    Tag = col
                };
                if (chkStyle != null) chk.Style = chkStyle;

                chk.Checked += ChkCot_Changed;
                chk.Unchecked += ChkCot_Changed;

                bool nhomPhai = CotNhomPhai.Contains(header);
                (nhomPhai ? pnlCotKho : pnlCotHoSo).Children.Add(chk);
                _chkCotTheoTen[header] = chk;
            }

            CapNhatDemCotChon();
        }

        private void DongBoTrangThaiMenuChonCot()
        {
            if (_chkCotTheoTen.Count == 0) return;

            _dangDongBoChonCot = true;
            try
            {
                foreach (var kv in _chkCotTheoTen)
                {
                    if (kv.Value.Tag is DataGridColumn col)
                        kv.Value.IsChecked = col.Visibility == Visibility.Visible;
                }
            }
            finally
            {
                _dangDongBoChonCot = false;
            }

            CapNhatDemCotChon();
        }

        private void CapNhatDemCotChon()
        {
            if (_chkCotTheoTen.Count == 0) return;

            int tong = _chkCotTheoTen.Count;
            int dangHien = 0;
            foreach (var kv in _chkCotTheoTen)
            {
                if (kv.Value.Tag is DataGridColumn col && col.Visibility == Visibility.Visible)
                    dangHien++;
            }

            if (btnChonCot != null)
                btnChonCot.Content = $"☷ Hiển thị cột ({dangHien}/{tong}) ▾";
            if (tbDemCotChon != null)
                tbDemCotChon.Text = $"{dangHien} / {tong} cột";
        }

        private void BtnChonCot_Click(object sender, RoutedEventArgs e)
        {
            if (popChonCot == null) return;
            KhoiTaoMenuChonCot();
            DongBoTrangThaiMenuChonCot();
            popChonCot.IsOpen = !popChonCot.IsOpen;
        }

        private void ChkCot_Changed(object sender, RoutedEventArgs e)
        {
            if (_dangDongBoChonCot) return;
            if (sender is not System.Windows.Controls.CheckBox chk || chk.Tag is not DataGridColumn col) return;

            bool muonHien = chk.IsChecked == true;
            if (!muonHien)
            {
                int soCotDangHien = 0;
                foreach (var kv in _chkCotTheoTen)
                {
                    if (kv.Value.Tag is DataGridColumn c && c.Visibility == Visibility.Visible)
                        soCotDangHien++;
                }

                if (soCotDangHien <= 1)
                {
                    _dangDongBoChonCot = true;
                    chk.IsChecked = true;
                    _dangDongBoChonCot = false;
                    return;
                }
            }

            col.Visibility = muonHien ? Visibility.Visible : Visibility.Collapsed;
            CapNhatDemCotChon();
        }

        private void BtnCotTatCa_Click(object sender, RoutedEventArgs e)
        {
            if (dgPerson == null) return;
            foreach (DataGridColumn col in dgPerson.Columns)
                col.Visibility = Visibility.Visible;
            DongBoTrangThaiMenuChonCot();
        }

        private void BtnCotToiGian_Click(object sender, RoutedEventArgs e)
        {
            if (dgPerson == null) return;
            foreach (DataGridColumn col in dgPerson.Columns)
            {
                string? header = col.Header as string;
                if (header == null) { col.Visibility = Visibility.Visible; continue; }
                col.Visibility = CotToiGian.Contains(header) ? Visibility.Visible : Visibility.Collapsed;
            }
            DongBoTrangThaiMenuChonCot();
        }

        private void ChkXuongDong_Changed(object sender, RoutedEventArgs e)
        {
            ApDungXuongDong();
        }

        private void ApDungXuongDong()
        {
            if (dgPerson == null) return;

            bool xuongDong = chkXuongDong?.IsChecked == true;
            var styleKey = xuongDong ? "CellWrapTextStyle" : "CellSingleLineTextStyle";
            var cellStyle = TryFindResource(styleKey) as Style;
            if (cellStyle == null) return;

            foreach (DataGridColumn col in dgPerson.Columns)
            {
                if (col is DataGridTextColumn textCol)
                    textCol.ElementStyle = cellStyle;
            }

            dgPerson.RowHeight = xuongDong ? double.NaN : 34;
            if (dgPerson.ItemsSource != null)
                dgPerson.Items.Refresh();
        }

        #endregion

        private void DongBoDanhSachDaChon()
        {
            foreach (HoSo r in _dong)
            {
                if (r.IsSelected) _daChon[r.MaHoSo] = r;
                else _daChon.Remove(r.MaHoSo);
            }
            SelectedCount = _daChon.Count;
            CapNhatChonTatCa();
        }

        private void CapNhatChonTatCa()
        {
            ChonNhieuDongHelper.CapNhatCheckBoxTatCa(_chkTatCa!, _dong, r => r.IsSelected);
        }

        private void GanChon(List<HoSo> dong)
        {
            _viTriMocChon = -1;
            foreach (HoSo r in dong) r.IsSelected = _daChon.ContainsKey(r.MaHoSo);
            SelectedCount = _daChon.Count;
            CapNhatChonTatCa();
        }
        #endregion

        #region Xử lý chính và truy vấn CSDL
        private BoLoc LayBoLocTuForm()
        {
            return new BoLoc
            {
                MaHoSo = txtMaHoSo.Text?.Trim() ?? "",
                SoHoSo = txtSoHoSo.Text?.Trim() ?? "",
                TenHoSo = txtTenHoSo.Text?.Trim() ?? "",
                LoaiHoSo = LayChuCombo(cboLoaiHoSo),
                NhomHoSo = LayChuCombo(cboNhomHoSo),
                TinhTrang = LayChuCombo(cboTinhTrang)
            };
        }

        private async Task TimKiemAsync()
        {
            if (!btnSearch.IsEnabled) return;

            btnSearch.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                _boLoc = LayBoLocTuForm();
                _tongSo = await DemTongAsync(_boLoc);
                if (_tongSo == 0)
                {
                    _dong.Clear(); dgPerson.ItemsSource = null; _daChon.Clear(); SelectedCount = 0;
                    _viTriMocChon = -1;
                    _tongSo = 0; _tongTrang = 1; _trang = 1;
                    CapNhatChonTatCa();
                    CapNhatPhanTrang(true);
                    tbStatus.Text = "Không tìm thấy hồ sơ nào phù hợp.";
                    return;
                }
                _tongTrang = (int)Math.Ceiling((double)_tongSo / _kichThuocTrang);
                if (_tongTrang == 0) _tongTrang = 1;
                _trang = 1;
                _dong = await LayKetQuaAsync(_boLoc, _trang, _kichThuocTrang);
                _daChon.Clear();
                _viTriMocChon = -1;
                dgPerson.ItemsSource = _dong; SelectedCount = 0; CapNhatChonTatCa(); CapNhatPhanTrang(false);
                tbStatus.Text = $"Tìm thấy {_tongSo:N0} hồ sơ";
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Lỗi Database", ex);
            }
            finally { btnSearch.IsEnabled = true; Mouse.OverrideCursor = null; }
        }

        private async Task<int> DemTongAsync(BoLoc filter)
        {
            using (SqlConnection conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync();
                using (SqlCommand cmd = new SqlCommand("sp_TraCuuMuonTra_DemMuonTra", conn))
                {
                    cmd.CommandType = System.Data.CommandType.StoredProcedure;
                    GanThamSoLoc(cmd, filter);
                    object? result = await cmd.ExecuteScalarAsync();
                    return (result != null && result != DBNull.Value) ? Convert.ToInt32(result) : 0;
                }
            }
        }

        private async Task<List<HoSo>> LayKetQuaAsync(BoLoc filter, int pageNumber, int pageSize)
        {
            var result = new List<HoSo>();
            using (SqlConnection conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync();
                using (SqlCommand cmd = new SqlCommand("sp_HoSo_TimMuonTra", conn))
                {
                    cmd.CommandType = System.Data.CommandType.StoredProcedure;
                    GanThamSoLoc(cmd, filter);
                    cmd.Parameters.AddWithValue("@Offset", (pageNumber - 1) * pageSize);
                    cmd.Parameters.AddWithValue("@PageSize", pageSize);

                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        int stt = ((pageNumber - 1) * pageSize) + 1;
                        while (await reader.ReadAsync())
                        {
                            result.Add(new HoSo
                            {
                                Stt = stt++,
                                MaHoSo = reader["MaHoSo"]?.ToString() ?? "",
                                SoHoSo = reader["SoHoSo"]?.ToString() ?? "",
                                TenHoSo = reader["TenHoSo"]?.ToString() ?? "",
                                LoaiHoSo = reader["LoaiHoSo"]?.ToString() ?? "",
                                NhomHoSo = reader["NhomHoSo"]?.ToString() ?? "",
                                TinhTrang = reader["TinhTrang"]?.ToString() ?? "",
                                Kho = reader["Kho"]?.ToString() ?? "",
                                Ngan = reader["Ngan"]?.ToString() ?? "",
                                Ke = reader["Ke"]?.ToString() ?? "",
                                Hop = reader["Hop"]?.ToString() ?? "",
                                GhiChu = reader["GhiChu"]?.ToString() ?? "",
                                Xem = "Xem"
                            });
                        }
                    }
                }
            }
            return result;
        }

        private void GanThamSoLoc(SqlCommand cmd, BoLoc filter)
        {
            cmd.Parameters.AddWithValue("@MaHoSo", filter.MaHoSo);
            cmd.Parameters.AddWithValue("@SoHoSo", filter.SoHoSo);
            cmd.Parameters.AddWithValue("@TenHoSo", filter.TenHoSo);
            cmd.Parameters.AddWithValue("@LoaiHoSo", filter.LoaiHoSo);
            cmd.Parameters.AddWithValue("@NhomHoSo", filter.NhomHoSo);
            cmd.Parameters.AddWithValue("@TinhTrang", filter.TinhTrang);
        }
        #endregion

        #region Phân trang
        private async Task NapTrangAsync()
        {
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try { _dong = await LayKetQuaAsync(_boLoc, _trang, _kichThuocTrang); GanChon(_dong); dgPerson.ItemsSource = _dong; CapNhatPhanTrang(false); }
            catch (Exception ex) { ThongBao.BaoLoi("Lỗi phân trang", ex); }
            finally { Mouse.OverrideCursor = null; }
        }

        private void CapNhatPhanTrang(bool isClear)
        {
            PhanTrang.Ve(PageButtonsPanel, tbTotalPages, txtPageNumber, _trang, _tongTrang, isClear, PageButton_Click);
        }

        private async void PageButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button btn && int.TryParse(btn.Content?.ToString(), out int page))
            {
                _trang = page;
                await NapTrangAsync();
            }
        }

        private async void BtnPrev_Click(object sender, RoutedEventArgs e)
        {
            if (_trang > 1)
            {
                _trang--;
                await NapTrangAsync();
            }
        }

        private async void BtnNext_Click(object sender, RoutedEventArgs e)
        {
            if (_trang < _tongTrang)
            {
                _trang++;
                await NapTrangAsync();
            }
        }

        private async void TxtPageNumber_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter && int.TryParse(txtPageNumber.Text, out int page))
            {
                if (page >= 1 && page <= _tongTrang)
                {
                    _trang = page;
                    await NapTrangAsync();
                }
                else
                {
                    ThongBao.CanhBao($"Vui lòng nhập từ 1 đến {_tongTrang}!", "Thông báo", System.Windows.Window.GetWindow(this));
                    txtPageNumber.Text = _trang.ToString();
                }
            }
        }
        #endregion

        #region Tiện ích
        private static string LayChuCombo(System.Windows.Controls.ComboBox? cb)
        {
            if (cb == null) return string.Empty;

            string? text = null;
            if (cb.IsEditable && !string.IsNullOrWhiteSpace(cb.Text))
            {
                text = cb.Text;
            }
            else if (cb.SelectedItem != null)
            {
                text = (cb.SelectedItem is ComboBoxItem cbi) ? cbi.Content?.ToString() : cb.SelectedItem.ToString();
            }

            text = text?.Trim();
            return (string.IsNullOrEmpty(text) || text.StartsWith("--")) ? string.Empty : text;
        }
        #endregion

        #region Mô hình dữ liệu

        private class BoLoc
        {
            public string MaHoSo { get; set; } = string.Empty;
            public string SoHoSo { get; set; } = string.Empty;
            public string TenHoSo { get; set; } = string.Empty;
            public string LoaiHoSo { get; set; } = string.Empty;
            public string NhomHoSo { get; set; } = string.Empty;
            public string TinhTrang { get; set; } = string.Empty;
        }

        public class HoSo : INotifyPropertyChanged
        {
            public int Stt { get; set; }
            public string MaHoSo { get; set; } = string.Empty;
            public string SoHoSo { get; set; } = string.Empty;
            public string TenHoSo { get; set; } = string.Empty;
            public string LoaiHoSo { get; set; } = string.Empty;
            public string NhomHoSo { get; set; } = string.Empty;
            public string TinhTrang { get; set; } = string.Empty;
            public string Kho { get; set; } = string.Empty;
            public string Ngan { get; set; } = string.Empty;
            public string Ke { get; set; } = string.Empty;
            public string Hop { get; set; } = string.Empty;
            public string GhiChu { get; set; } = string.Empty;
            public string Xem { get; set; } = string.Empty;
            private bool _isSelected;
            public bool IsSelected { get => _isSelected; set { _isSelected = value; OnPropertyChanged(); } }

            public event PropertyChangedEventHandler? PropertyChanged;
            protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
        #endregion
    }
}