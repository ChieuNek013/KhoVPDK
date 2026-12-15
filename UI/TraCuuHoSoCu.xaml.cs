#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Data.SqlClient;

namespace UI
{
    public partial class TraCuuHoSoCu : System.Windows.Controls.UserControl
    {
        #region Fields

        private int _pageSize = 50;

        private List<HoSo> _rows = new List<HoSo>();
        private int _currentPage = 1;
        private int _totalPages = 1;
        private int _totalRecords = 0;
        private bool _isLoaded = false;

        private bool _suppressCombo = false;

        private bool _dangNapDvhc;
        private List<DvhcItem> _dvhcMoi = new List<DvhcItem>();
        private Dictionary<string, List<DvhcCuItem>> _xaCuTheoHuyen = new Dictionary<string, List<DvhcCuItem>>();
        private ILookup<int, AnhXaItem>? _anhXaTheoXaCu;
        private Dictionary<int, DvhcItem> _dvhcTheoId = new Dictionary<int, DvhcItem>();

        private SearchFilter _currentFilter = new SearchFilter();

        private QuickMode _quick = QuickMode.None;

        private readonly HashSet<int> _selectedIds = new HashSet<int>();

        private System.Windows.Controls.CheckBox? _chkAll;

        private string _statusBase = string.Empty;

        private const string StatusHint = "Nhập thông tin rồi bấm Tìm kiếm, hoặc chọn một mục ở khung Lọc nhanh.";

        #endregion

        #region Initialization

        public TraCuuHoSoCu()
        {
            InitializeComponent();
            Loaded += TraCuuHS_Loaded;
        }

        private async void TraCuuHS_Loaded(object sender, RoutedEventArgs e)
        {
            if (_isLoaded) return;
            _isLoaded = true;

            UpdatePaginationUI(isClear: true);
            SetStatus(StatusHint);

            try
            {
                await LoadAllLookupsAsync();
            }
            catch (Exception ex)
            {
                ShowError("Lỗi tải danh mục", ex);
            }

            await RefreshQuickCountsAsync();
        }

        private async Task LoadAllLookupsAsync()
        {
            var tTinhTrang = Db.GetNamesAsync(
                "sp_TinhTrangHS_LayTenTheoID");

            var tNhom = Db.GetNamesAsync(
                "sp_LinhVuc_LayTenChuaXoa");

            var tLoai = Db.GetNamesAsync(
                "sp_LoaiHS_LayTenChuaXoa");

            var tKho = Db.GetLookupAsync(
                "sp_Kho_LayLookup");

            await Task.WhenAll(tTinhTrang, tNhom, tLoai, tKho);

            _suppressCombo = true;
            try
            {
                cboTinhTrang.ItemsSource = tTinhTrang.Result;
                cboNhomHoSo.ItemsSource = tNhom.Result;
                cboLoaiHoSo.ItemsSource = tLoai.Result;
                cboKho.ItemsSource = tKho.Result;
            }
            finally
            {
                _suppressCombo = false;
            }
            await LoadDvhcAsync();
        }

        #endregion

        #region Nhóm hồ sơ <-> Loại hồ sơ

        private async void cboNhomHoSo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressCombo) return;
            try
            {
                await ReloadLoaiHoSoAsync(GetComboText(cboNhomHoSo));
            }
            catch (Exception ex)
            {
                ShowError("Lỗi khi tải Loại hồ sơ", ex);
            }
        }

        private async void cboLoaiHoSo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressCombo) return;

            string loai = GetComboText(cboLoaiHoSo);
            if (loai.Length == 0) return;
            if (GetComboText(cboNhomHoSo).Length > 0) return;

            try
            {
                var names = await Db.GetNamesAsync("sp_LinhVuc_LayTheoLoaiHS",
                    Db.P("@Loai", loai));

                if (names.Count == 0) return;

                _suppressCombo = true;
                try { cboNhomHoSo.SelectedItem = names[0]; }
                finally { _suppressCombo = false; }
            }
            catch (Exception ex)
            {
                ShowError("Lỗi khi tải Nhóm hồ sơ", ex);
            }
        }

        private async Task ReloadLoaiHoSoAsync(string nhom)
        {
            List<string> loai;
            if (nhom.Length == 0)
            {
                loai = await Db.GetNamesAsync(
                    "sp_LoaiHS_LayTenChuaXoa");
            }
            else
            {
                loai = await Db.GetNamesAsync("sp_LoaiHS_LayTheoTenLinhVuc",
                    Db.P("@Nhom", nhom));
            }

            _suppressCombo = true;
            try
            {
                cboLoaiHoSo.ItemsSource = loai;
                cboLoaiHoSo.SelectedIndex = -1;
            }
            finally
            {
                _suppressCombo = false;
            }
        }

        #endregion

        #region Vị trí lưu trữ: Kho -> Kệ -> Ngăn -> Hộp

        private async void cboKho_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ResetCombo(cboKe);
            ResetCombo(cboNgan);
            ResetCombo(cboHop);

            if (!(cboKho.SelectedItem is LookupItem kho)) return;
            try
            {
                cboKe.ItemsSource = await Db.GetLookupAsync(
                    "sp_Ke_LayTheoKho",
                    Db.P("@Id", kho.Id));
            }
            catch (Exception ex) { ShowError("Lỗi tải Kệ", ex); }
        }

        private async void cboKe_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ResetCombo(cboNgan);
            ResetCombo(cboHop);

            if (!(cboKe.SelectedItem is LookupItem ke)) return;
            try
            {
                cboNgan.ItemsSource = await Db.GetLookupAsync(
                    "sp_Ngan_LayTheoKe",
                    Db.P("@Id", ke.Id));
            }
            catch (Exception ex) { ShowError("Lỗi tải Ngăn", ex); }
        }

        private async void cboNgan_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ResetCombo(cboHop);

            if (!(cboNgan.SelectedItem is LookupItem ngan)) return;
            try
            {
                cboHop.ItemsSource = await Db.GetLookupAsync(
                    "sp_Hop_LayTheoNgan",
                    Db.P("@Id", ngan.Id));
            }
            catch (Exception ex) { ShowError("Lỗi tải Hộp", ex); }
        }

        private static void ResetCombo(System.Windows.Controls.ComboBox cb)
        {
            cb.SelectedIndex = -1;
            cb.ItemsSource = null;
            if (cb.IsEditable) cb.Text = string.Empty;
        }

        #endregion

        #region UI Event Handlers

        private async void cboPageSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isLoaded) return;
            if (!(cboPageSize.SelectedItem is ComboBoxItem item)) return;
            if (!int.TryParse(item.Content?.ToString(), out int size) || size == _pageSize) return;

            _pageSize = size;
            if (_totalRecords == 0) return;

            _totalPages = Math.Max(1, (int)Math.Ceiling((double)_totalRecords / _pageSize));
            _currentPage = 1;
            await LoadPageAsync();
        }

        private async void BtnSearch_Click(object sender, RoutedEventArgs e)
        {
            await SearchDataAsync();
        }

        private async void TxtTimKiemNhanh_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                await SearchDataAsync();
            }
        }

        private async void SearchCard_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter
                && e.OriginalSource is System.Windows.Controls.TextBox tb
                && !tb.AcceptsReturn)
            {
                e.Handled = true;
                await SearchDataAsync();
            }
        }

        private async void BtnQuick_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is System.Windows.Controls.RadioButton rb)) return;
            if (!Enum.TryParse(rb.Tag?.ToString(), out QuickMode mode)) return;

            if (_quick == mode)
            {
                rb.IsChecked = false;
                _quick = QuickMode.None;
            }
            else
            {
                _quick = mode;
            }

            await SearchDataAsync();
        }

        private async void BtnClearFilter_Click(object sender, RoutedEventArgs e)
        {
            txtMaHoSo.Text = string.Empty;
            txtSoHoSo.Text = string.Empty;
            txtTenHoSo.Text = string.Empty;
            ClearCombo(cboTinhTrang);
            txtTimKiemNhanh.Text = string.Empty;

            _quick = QuickMode.None;
            foreach (UIElement child in pnlQuick.Children)
            {
                if (child is System.Windows.Controls.RadioButton rb) rb.IsChecked = false;
            }

            ResetDvhc();

            _suppressCombo = true;
            try
            {
                ClearCombo(cboNhomHoSo);
                ClearCombo(cboLoaiHoSo);
            }
            finally
            {
                _suppressCombo = false;
            }

            txtNoiDung.Text = string.Empty;
            dpNgayBanHanh.SelectedDate = null;
            dpTuNam.SelectedDate = null;
            dpDenNam.SelectedDate = null;
            txtTo.Text = string.Empty;
            txtThua.Text = string.Empty;

            ClearCombo(cboKho);

            txtSoKyHieuVB.Text = string.Empty;
            txtTacGiaVB.Text = string.Empty;
            txtTrichYeu.Text = string.Empty;

            ClearGrid();
            SetStatus(StatusHint);

            try { await ReloadLoaiHoSoAsync(string.Empty); }
            catch (Exception ex) { ShowError("Lỗi khi tải Loại hồ sơ", ex); }
        }

        private void BtnXoaNgayBanHanh_Click(object sender, RoutedEventArgs e)
        {
            dpNgayBanHanh.SelectedDate = null;
        }

        private void BtnAdvanced_Click(object sender, RoutedEventArgs e)
        {
            bool show = pnlAdvanced.Visibility != Visibility.Visible;
            pnlAdvanced.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            btnAdvanced.Content = show ? "⚙ Tìm nâng cao ▲" : "⚙ Tìm nâng cao ▼";
        }

        private void dgPerson_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            if (e.Handled) return;
            e.Handled = true;

            var eventArg = new System.Windows.Input.MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = sender
            };

            var parent = (sender as FrameworkElement)?.Parent as UIElement;
            parent?.RaiseEvent(eventArg);
        }

        private void ClearGrid()
        {
            _rows = new List<HoSo>();
            _selectedIds.Clear();
            UpdateCheckAll();
            dgPerson.ItemsSource = null;
            _totalRecords = 0;
            _totalPages = 1;
            _currentPage = 1;
            UpdatePaginationUI(isClear: true);
        }

        #endregion

        #region Chọn dòng & Xuất Excel

        private void ChkAll_Loaded(object sender, RoutedEventArgs e)
        {
            _chkAll = sender as System.Windows.Controls.CheckBox;
            UpdateCheckAll();
        }

        private void ChkAll_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is System.Windows.Controls.CheckBox cb)) return;
            _chkAll = cb;

            bool value = cb.IsChecked == true;
            foreach (HoSo r in _rows) r.IsSelected = value;
            UpdateCheckAll();
        }

        private void UpdateCheckAll()
        {
            if (_chkAll == null) return;

            bool all = _rows.Count > 0;
            foreach (HoSo r in _rows)
            {
                if (!r.IsSelected) { all = false; break; }
            }
            _chkAll.IsChecked = all;
        }

        private void AttachSelection(List<HoSo> rows)
        {
            foreach (HoSo r in rows)
            {
                r.IsSelected = _selectedIds.Contains(r.IdHoSo);
                r.PropertyChanged += HoSo_PropertyChanged;
            }
            UpdateCheckAll();
            RefreshStatus();
        }

        private void HoSo_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(HoSo.IsSelected) || !(sender is HoSo hs)) return;

            if (hs.IsSelected) _selectedIds.Add(hs.IdHoSo);
            else _selectedIds.Remove(hs.IdHoSo);

            UpdateCheckAll();
            RefreshStatus();
        }

        private async void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_totalRecords == 0)
            {
                System.Windows.MessageBox.Show("Chưa có danh sách để xuất. Hãy tìm kiếm trước.", "Thông báo",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            bool onlySelected = _selectedIds.Count > 0;
            int expected = onlySelected ? _selectedIds.Count : _totalRecords;
            if (expected > 1000000)
            {
                System.Windows.MessageBox.Show("Quá nhiều dòng để xuất (tối đa khoảng 1.000.000). Hãy lọc thêm rồi xuất lại.",
                    "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Xuất danh sách hồ sơ ra Excel",
                Filter = "Excel (*.xlsx)|*.xlsx",
                FileName = "DanhSachHoSo_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".xlsx"
            };
            if (dlg.ShowDialog() != true) return;

            btnExport.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                SearchFilter filter = _currentFilter.WithIds(onlySelected ? new List<int>(_selectedIds) : null);
                List<HoSo> data = await GetSearchResultsFromDbAsync(filter, 1, int.MaxValue);

                var headers = new[]
                {
                    "STT", "Mã hồ sơ", "Số hồ sơ", "Tên hồ sơ", "Tờ", "Thửa", "Tình trạng", "Loại hồ sơ", "Nhóm hồ sơ",
                    "Đơn vị hành chính cũ", "Đơn vị hành chính mới", "Nội dung hồ sơ", "Số ký hiệu VB", "Tác giả văn bản",
                    "Trích yếu nội dung", "Ngày văn bản", "Kho", "Kệ", "Ngăn", "Hộp"
                };
                var widths = new double[] { 7, 24, 14, 34, 10, 10, 16, 24, 22, 30, 30, 40, 20, 24, 45, 14, 10, 10, 10, 10 };

                var rows = new List<string[]>(data.Count);
                int n = 1;
                foreach (HoSo h in data)
                {
                    rows.Add(new[]
                    {
                        (n++).ToString(), h.MaHoSo, h.SoHoSo, h.TenHoSo, h.To, h.Thua, h.TinhTrang, h.LoaiHoSo, h.NhomHoSo,
                        h.DonViCu, h.DonViMoi, h.NoiDungHoSo, h.SoKyHieu, h.TacGia, h.TrichYeu, h.NgayVanBanText,
                        h.Kho, h.Ke, h.Ngan, h.Hop
                    });
                }

                string path = dlg.FileName;
                await Task.Run(() => XlsxWriter.Save(path, "Danh sách hồ sơ", headers, rows, widths));

                MessageBoxResult ask = System.Windows.MessageBox.Show(
                    "Đã xuất " + data.Count.ToString("N0") + " hồ sơ.\n\nMở file ngay?", "Xuất Excel",
                    MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (ask == MessageBoxResult.Yes)
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                ShowError("Không xuất được file Excel (file đang mở ở chương trình khác?)", ex);
            }
            finally
            {
                btnExport.IsEnabled = true;
                Mouse.OverrideCursor = null;
            }
        }

        #endregion

        #region Lọc nhanh: số hồ sơ trên nhãn

        private async Task RefreshQuickCountsAsync()
        {
            try
            {
                string sql = "SELECT "
                    + "(SELECT COUNT(1) FROM TBLHoSo H WHERE H.ISDELETE = 0 AND " + QuickCondition(QuickMode.NoThuaDat) + "), "
                    + "(SELECT COUNT(1) FROM TBLHoSo H WHERE H.ISDELETE = 0 AND " + QuickCondition(QuickMode.NoStorage) + "), "
                    + "(SELECT COUNT(1) FROM TBLHoSo H WHERE H.ISDELETE = 0 AND " + QuickCondition(QuickMode.NoDvhcMoi) + "), "
                    + "(SELECT COUNT(1) FROM TBLHoSo H WHERE H.ISDELETE = 0 AND " + QuickCondition(QuickMode.NoVanBan) + ")";

                using (var conn = DbConnectionProvider.GetConnection())
                {
                    await conn.OpenAsync();
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.CommandTimeout = 120;
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            if (await reader.ReadAsync())
                            {
                                SetBadge(bdNoThuaDat, tbCntNoThuaDat, reader.GetInt32(0));
                                SetBadge(bdNoStorage, tbCntNoStorage, reader.GetInt32(1));
                                SetBadge(bdNoDvhcMoi, tbCntNoDvhcMoi, reader.GetInt32(2));
                                SetBadge(bdNoVanBan, tbCntNoVanBan, reader.GetInt32(3));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Đếm lọc nhanh lỗi: " + ex.Message);
            }
        }

        private static void SetBadge(Border badge, TextBlock label, int count)
        {
            label.Text = count.ToString("N0");
            badge.Background = new SolidColorBrush(count > 0 ? System.Windows.Media.Color.FromRgb(0xDC, 0x26, 0x26) : System.Windows.Media.Color.FromRgb(0x16, 0xA3, 0x4A));
            badge.Visibility = Visibility.Visible;
        }

        #endregion

        #region Đơn vị hành chính (Tỉnh cũ -> Huyện cũ -> Xã cũ ; Tỉnh hiện tại -> Xã mới)

        private const string TinhCuDongNai = "Tỉnh Đồng Nai";
        private const string TinhCuBinhPhuoc = "Tỉnh Bình Phước";
        private const string TenTinhMoi = "TP. Đồng Nai";

        private static DvhcCuItem Huyen(string ma, string ten)
        {
            return new DvhcCuItem { MaHuyen = ma, Ten = ten };
        }

        private static readonly List<DvhcCuItem> HuyenCuDongNai = new List<DvhcCuItem>
        {
            Huyen("731", "TP Biên Hòa"), Huyen("732", "TP Long Khánh"), Huyen("734", "huyện Tân Phú"),
            Huyen("735", "huyện Vĩnh Cửu"), Huyen("736", "huyện Định Quán"), Huyen("737", "huyện Trảng Bom"),
            Huyen("738", "huyện Thống Nhất"), Huyen("739", "huyện Cẩm Mỹ"), Huyen("740", "huyện Long Thành"),
            Huyen("741", "huyện Xuân Lộc"), Huyen("742", "huyện Nhơn Trạch")
        };

        private static readonly List<DvhcCuItem> HuyenCuBinhPhuoc = new List<DvhcCuItem>
        {
            Huyen("688", "TX Phước Long"), Huyen("689", "TP Đồng Xoài"), Huyen("690", "TX Bình Long"),
            Huyen("691", "huyện Bù Gia Mập"), Huyen("692", "huyện Lộc Ninh"), Huyen("693", "huyện Bù Đốp"),
            Huyen("694", "huyện Hớn Quản"), Huyen("695", "huyện Đồng Phú"), Huyen("696", "huyện Bù Đăng"),
            Huyen("697", "TX Chơn Thành"), Huyen("698", "huyện Phú Riềng")
        };

        private static void NapCombo(System.Windows.Controls.ComboBox cbo, System.Collections.IEnumerable? ds)
        {
            cbo.DisplayMemberPath = "Ten";
            cbo.SelectedValuePath = "Id";
            cbo.ItemsSource = ds;
        }

        private static void NapChuoi(System.Windows.Controls.ComboBox cbo, IEnumerable<string> ds, int chon)
        {
            cbo.DisplayMemberPath = null;
            cbo.SelectedValuePath = null;
            cbo.ItemsSource = ds;
            cbo.SelectedIndex = chon;
        }

        private async Task LoadDvhcAsync()
        {
            try
            {
                var service = new HoSoService(Db.ConnectionString, "H19.202");
                DvhcDuLieu dl = await service.DVHCTatCaAsync();
                NapDVHC(dl);
            }
            catch (Exception ex)
            {
                ShowError("Không tải được danh mục đơn vị hành chính", ex);
            }
        }

        private void NapDVHC(DvhcDuLieu dl)
        {
            _dangNapDvhc = true;
            try
            {
                _dvhcMoi = dl.Moi;
                _dvhcTheoId = dl.Moi.GroupBy(d => d.Id).ToDictionary(g => g.Key, g => g.First());
                _anhXaTheoXaCu = dl.AnhXa.ToLookup(a => a.IdDVHCCu);

                var viVN = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
                _xaCuTheoHuyen = dl.Cu.Where(d => !string.IsNullOrWhiteSpace(d.MaHuyen))
                    .GroupBy(d => ChuanMa(d.MaHuyen))
                    .ToDictionary(g => g.Key, g =>
                    {
                        int capXa = g.GroupBy(d => d.Cap).OrderByDescending(x => x.Count()).First().Key;
                        return g.Where(d => d.Cap == capXa)
                                .OrderBy(d => d.SttXa ?? int.MaxValue)
                                .ThenBy(d => d.Ten, StringComparer.Create(viVN, true))
                                .ToList();
                    });

                NapChuoi(cboTinhCu, new[] { TinhCuDongNai, TinhCuBinhPhuoc }, -1);
                NapChuoi(cboTinh, new[] { TenTinhMoi }, 0);
                NapCombo(cboHuyenCu, DanhSachHuyenCu(null));
                NapCombo(cboDVHCCu, null);
                NapCombo(cboDVHC, _dvhcMoi);
            }
            finally { _dangNapDvhc = false; }
        }

        private void ResetDvhc()
        {
            _dangNapDvhc = true;
            try
            {
                cboTinhCu.SelectedIndex = -1;
                NapCombo(cboHuyenCu, DanhSachHuyenCu(null));
                NapCombo(cboDVHCCu, null);
                NapCombo(cboDVHC, _dvhcMoi);
            }
            finally { _dangNapDvhc = false; }
        }

        private static List<DvhcCuItem> DanhSachHuyenCu(string? tinhCu)
        {
            if (tinhCu == TinhCuDongNai) return new List<DvhcCuItem>(HuyenCuDongNai);
            if (tinhCu == TinhCuBinhPhuoc) return new List<DvhcCuItem>(HuyenCuBinhPhuoc);
            var tatCa = new List<DvhcCuItem>(HuyenCuDongNai);
            tatCa.AddRange(HuyenCuBinhPhuoc);
            return tatCa;
        }

        private static string ChuanMa(string ma)
        {
            if (string.IsNullOrWhiteSpace(ma)) return "";
            ma = ma.Trim();
            return ma.TrimStart('0').Length == 0 ? "0" : ma.TrimStart('0');
        }

        private List<DvhcCuItem> XaCuCuaHuyen(string maHuyen)
        {
            List<DvhcCuItem>? ds;
            return _xaCuTheoHuyen.TryGetValue(ChuanMa(maHuyen), out ds) ? ds : new List<DvhcCuItem>();
        }

        private void CboTinhCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNapDvhc || _anhXaTheoXaCu == null) return;
            _dangNapDvhc = true;
            try
            {
                NapCombo(cboHuyenCu, DanhSachHuyenCu(cboTinhCu.SelectedItem as string));
                NapCombo(cboDVHCCu, null);
                NapCombo(cboDVHC, _dvhcMoi);
            }
            finally { _dangNapDvhc = false; }
        }

        private void CboHuyenCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNapDvhc || _anhXaTheoXaCu == null) return;
            _dangNapDvhc = true;
            try
            {
                var huyen = cboHuyenCu.SelectedItem as DvhcCuItem;
                var xa = huyen == null ? new List<DvhcCuItem>() : XaCuCuaHuyen(huyen.MaHuyen);
                NapCombo(cboDVHCCu, xa);
                NapCombo(cboDVHC, _dvhcMoi);
            }
            finally { _dangNapDvhc = false; }
        }

        private void CboDVHCCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNapDvhc || _anhXaTheoXaCu == null) return;
            var xaCu = cboDVHCCu.SelectedItem as DvhcCuItem;
            if (xaCu == null) return;

            _dangNapDvhc = true;
            try
            {
                var ds = _anhXaTheoXaCu[xaCu.Id]
                    .OrderByDescending(a => a.HieuLucTu ?? DateTime.MinValue)
                    .Select(a => a.IdDVHC).Distinct()
                    .Select(id => { DvhcItem? d; return _dvhcTheoId.TryGetValue(id, out d) ? d : null; })
                    .Where(d => d != null)
                    .ToList();

                if (ds.Count == 0)
                {
                    NapCombo(cboDVHC, _dvhcMoi);
                }
                else
                {
                    NapCombo(cboDVHC, ds);
                    if (ds.Count == 1) cboDVHC.SelectedIndex = 0;
                }
            }
            finally { _dangNapDvhc = false; }
        }

        private List<int>? LayIdXaCuCanLoc()
        {
            if (cboDVHCCu.SelectedItem is DvhcCuItem xa)
                return new List<int> { xa.Id };

            if (cboHuyenCu.SelectedItem is DvhcCuItem huyen)
                return XaCuCuaHuyen(huyen.MaHuyen).Select(d => d.Id).ToList();

            if (cboTinhCu.SelectedItem is string tinh)
                return DanhSachHuyenCu(tinh).SelectMany(h => XaCuCuaHuyen(h.MaHuyen)).Select(d => d.Id).ToList();

            return null;
        }

        #endregion

        #region Xem chi tiết hồ sơ

        private void dgPerson_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            DependencyObject? d = e.OriginalSource as DependencyObject;
            while (d != null && !(d is DataGridRow))
            {
                if (d is System.Windows.Controls.Primitives.ButtonBase) return;
                d = VisualTreeHelper.GetParent(d);
            }

            if (d is DataGridRow row && row.Item is HoSo hs)
            {
                OpenDetails(hs);
            }
        }

        private async void OpenDetails(HoSo hs)
        {
            var view = new ChiTietHoSo(hs.IdHoSo);
            var win = new System.Windows.Window
            {
                Title = "Chi tiết hồ sơ - " + hs.MaHoSo,
                Content = view,
                Width = 1200,
                Height = 800,
                MinWidth = 900,
                MinHeight = 600
            };

            var owner = System.Windows.Window.GetWindow(this);
            if (owner != null)
            {
                win.Owner = owner;
                win.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                win.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            win.ShowDialog();

            if (view.HasChanges)
            {

                await LoadPageAsync();
                await RefreshQuickCountsAsync();
            }
        }

        #endregion

        #region Search (SERVER-SIDE PAGINATION)

        private SearchFilter GetFilterFromUI(bool isAdvanced)
        {
            var f = new SearchFilter
            {
                MaHoSo = txtMaHoSo.Text?.Trim() ?? string.Empty,
                SoHoSo = txtSoHoSo.Text?.Trim() ?? string.Empty,
                TenHoSo = txtTenHoSo.Text?.Trim() ?? string.Empty,
                TinhTrang = GetComboText(cboTinhTrang),
                Keyword = txtTimKiemNhanh.Text?.Trim() ?? string.Empty,
                Quick = _quick
            };

            f.To = txtTo.Text?.Trim() ?? string.Empty;
            f.Thua = txtThua.Text?.Trim() ?? string.Empty;
            f.KhoId = (cboKho.SelectedItem as LookupItem)?.Id;
            f.KeId = (cboKe.SelectedItem as LookupItem)?.Id;
            f.NganId = (cboNgan.SelectedItem as LookupItem)?.Id;
            f.HopId = (cboHop.SelectedItem as LookupItem)?.Id;

            if (!isAdvanced) return f;

            f.DvhcCuIds = LayIdXaCuCanLoc();
            f.DvhcMoiId = cboDVHC.SelectedValue as int?;
            f.NhomHoSo = GetComboText(cboNhomHoSo);
            f.LoaiHoSo = GetComboText(cboLoaiHoSo);
            f.NoiDung = txtNoiDung.Text?.Trim() ?? string.Empty;
            f.NgayBanHanh = dpNgayBanHanh.SelectedDate;
            f.TuNam = dpTuNam.SelectedDate;
            f.DenNam = dpDenNam.SelectedDate;
            f.SoKyHieu = txtSoKyHieuVB.Text?.Trim() ?? string.Empty;
            f.TacGia = txtTacGiaVB.Text?.Trim() ?? string.Empty;
            f.TrichYeu = txtTrichYeu.Text?.Trim() ?? string.Empty;
            return f;
        }

        private async Task SearchDataAsync()
        {
            if (!btnSearch.IsEnabled) return;

            btnSearch.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;

            try
            {
                _currentFilter = GetFilterFromUI(pnlAdvanced.Visibility == Visibility.Visible);

                _totalRecords = await GetTotalRecordsAsync(_currentFilter);

                if (_totalRecords == 0)
                {
                    ClearGrid();
                    SetStatus("Không tìm thấy hồ sơ nào phù hợp.");
                    return;
                }

                _totalPages = Math.Max(1, (int)Math.Ceiling((double)_totalRecords / _pageSize));
                _currentPage = 1;

                _selectedIds.Clear();
                _rows = await GetSearchResultsFromDbAsync(_currentFilter, _currentPage, _pageSize);
                AttachSelection(_rows);

                dgPerson.ItemsSource = _rows;
                UpdatePaginationUI(isClear: false);
                SetStatus($"Tìm thấy {_totalRecords:N0} hồ sơ");
            }
            catch (Exception ex)
            {
                ShowError("Có lỗi xảy ra khi truy xuất cơ sở dữ liệu", ex);
            }
            finally
            {
                btnSearch.IsEnabled = true;
                Mouse.OverrideCursor = null;
            }
        }

        private async Task<int> GetTotalRecordsAsync(SearchFilter filter)
        {
            using (var conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync();
                using (var cmd = new SqlCommand())
                {
                    var query = new StringBuilder();
                    query.Append("SELECT COUNT(1) ");
                    query.Append(BuildFromClause(filter, full: false));
                    query.Append(" WHERE H.ISDELETE = 0 ");
                    BuildWhereClause(query, cmd, filter);

                    cmd.CommandText = query.ToString();
                    cmd.Connection = conn;

                    object? result = await cmd.ExecuteScalarAsync();
                    return (result == null || result == DBNull.Value) ? 0 : Convert.ToInt32(result);
                }
            }
        }

        private async Task<List<HoSo>> GetSearchResultsFromDbAsync(SearchFilter filter, int pageNumber, int pageSize)
        {
            var result = new List<HoSo>();

            using (var conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync();
                using (var cmd = new SqlCommand())
                {
                    var query = new StringBuilder();
                    string chiTietCondition = BuildChiTietCondition(filter);

                    query.Append(@"
                        WITH PagedCTE AS (
                            SELECT
                                H.ID_HoSo, H.MaHoSo, H.SoHoSo, H.TenHoSo,
                                H.TieuDeNoiDungHS AS NoiDungHoSo,
                                L.TenLoaiHS       AS LoaiHoSo,
                                N.TenLinhVuc       AS NhomHoSo,
                                DC.TEN_KVHC       AS DonViCu,
                                DM.TenDVHC        AS DonViMoi,
                                TT.TenTinhTrangHS AS TinhTrang,
                                KH.TenKho         AS Kho,
                                K.TenKe           AS Ke,
                                NG.TenNgan        AS Ngan,
                                HP.TenHop         AS Hop ");

                    query.Append(BuildFromClause(filter, full: true));
                    query.Append(" WHERE H.ISDELETE = 0 ");
                    BuildWhereClause(query, cmd, filter);

                    query.Append(@"
                            ORDER BY H.ID_HoSo DESC
                            OFFSET @Offset ROWS
                            FETCH NEXT @PageSize ROWS ONLY
                        )
                        -- BƯỚC 2: chỉ với 50 dòng đó mới lấy thêm văn bản chi tiết + tờ/thửa
                        SELECT
                            P.*,
                            CT.TacGia, CT.TrichYeu, CT.NgayVanBan, CT.SoKyHieu,
                            TD.DsTo, TD.DsThua
                        FROM PagedCTE P
                        OUTER APPLY (
                            SELECT TOP 1 C.TRICHYEUND AS TrichYeu, C.TacGia, C.NgayVanBan, C.SoKyHieu
                            FROM TBLHoSoChiTiet C
                            WHERE C.ID_HoSo = P.ID_HoSo AND C.ISDELETE = 0 " + chiTietCondition + @"
                            ORDER BY C.ID_HoSoChiTiet DESC
                        ) CT
                        OUTER APPLY (
                            SELECT
                                STUFF((SELECT ', ' + CAST(T.SoTo AS VARCHAR(12))
                                       FROM TBL_LKThuaDat LK
                                       INNER JOIN TBLThuaDat T ON T.ID_ThuaDat = LK.ID_ThuaDat
                                       WHERE LK.ID_HoSo = P.ID_HoSo
                                       ORDER BY T.ID_ThuaDat
                                       FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS DsTo,
                                STUFF((SELECT ', ' + CAST(T.SoThua AS VARCHAR(12))
                                       FROM TBL_LKThuaDat LK
                                       INNER JOIN TBLThuaDat T ON T.ID_ThuaDat = LK.ID_ThuaDat
                                       WHERE LK.ID_HoSo = P.ID_HoSo
                                       ORDER BY T.ID_ThuaDat
                                       FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS DsThua
                        ) TD
                        ORDER BY P.ID_HoSo DESC ");

                    cmd.Parameters.AddWithValue("@Offset", (pageNumber - 1) * pageSize);
                    cmd.Parameters.AddWithValue("@PageSize", pageSize);

                    cmd.CommandText = query.ToString();
                    cmd.Connection = conn;

                    cmd.CommandTimeout = 120;
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        int stt = ((pageNumber - 1) * pageSize) + 1;
                        while (await reader.ReadAsync())
                        {
                            result.Add(new HoSo
                            {
                                Stt = stt++,
                                IdHoSo = reader.Int("ID_HoSo") ?? 0,
                                MaHoSo = reader.Str("MaHoSo"),
                                SoHoSo = reader.Str("SoHoSo"),
                                TenHoSo = reader.Str("TenHoSo"),
                                NoiDungHoSo = reader.Str("NoiDungHoSo"),
                                To = reader.Str("DsTo"),
                                Thua = reader.Str("DsThua"),
                                LoaiHoSo = reader.Str("LoaiHoSo"),
                                NhomHoSo = reader.Str("NhomHoSo"),
                                DonViCu = reader.Str("DonViCu"),
                                DonViMoi = reader.Str("DonViMoi"),
                                SoKyHieu = reader.Str("SoKyHieu"),
                                TacGia = reader.Str("TacGia"),
                                TrichYeu = reader.Str("TrichYeu"),
                                NgayVanBan = reader.Date("NgayVanBan"),
                                TinhTrang = reader.Str("TinhTrang"),
                                Kho = reader.Str("Kho"),
                                Ke = reader.Str("Ke"),
                                Ngan = reader.Str("Ngan"),
                                Hop = reader.Str("Hop")
                            });
                        }
                    }
                }
            }
            return result;
        }

        private static string BuildFromClause(SearchFilter f, bool full)
        {
            var sb = new StringBuilder("FROM TBLHoSo H ");

            if (full || f.NeedsLoai)
                sb.Append(@"INNER JOIN TBLLoaiHS L ON L.ID_LoaiHS = H.ID_LoaiHS
                            INNER JOIN TBLLinhVuc N ON N.ID_LinhVuc = L.ID_LinhVuc ");

            if (full)
                sb.Append("LEFT JOIN TBLDVHC_CU DC ON DC.ID_DVHCCu = H.ID_DVHCCu ");

            if (full)
                sb.Append("LEFT JOIN TBLDVHC DM ON DM.ID_DVHC = H.ID_DVHC ");

            if (full || !string.IsNullOrEmpty(f.TinhTrang))
                sb.Append("LEFT JOIN TBLTinhTrangHS TT ON TT.ID_TinhTrangHS = H.TrangThai ");

            if (full || f.NeedsStorage)
                sb.Append(@"LEFT JOIN TBLHop HP ON HP.ID_Hop = H.ID_Hop
                            LEFT JOIN TBLNgan NG ON NG.ID_Ngan = HP.ID_Ngan
                            LEFT JOIN TBLKe K ON K.ID_Ke = NG.ID_Ke
                            LEFT JOIN TBLKho KH ON KH.ID_Kho = K.ID_Kho ");

            return sb.ToString();
        }

        private void BuildWhereClause(StringBuilder query, SqlCommand cmd, SearchFilter filter)
        {
            if (filter.Quick != QuickMode.None)
            {
                query.Append(" AND " + QuickCondition(filter.Quick) + " ");
            }

            if (filter.Ids != null && filter.Ids.Count > 0)
            {
                query.Append(" AND H.ID_HoSo IN (" + string.Join(",", filter.Ids) + ") ");
            }

            if (filter.HasChiTietFilter)
            {
                string cond = BuildChiTietCondition(filter);
                query.Append(" AND EXISTS (SELECT 1 FROM TBLHoSoChiTiet C WHERE C.ID_HoSo = H.ID_HoSo AND C.ISDELETE = 0 "
                             + cond + ") ");

                if (!string.IsNullOrEmpty(filter.SoKyHieu)) cmd.Parameters.AddWithValue("@SoKyHieu", Like(filter.SoKyHieu));
                if (!string.IsNullOrEmpty(filter.TacGia)) cmd.Parameters.AddWithValue("@TacGia", Like(filter.TacGia));
                if (!string.IsNullOrEmpty(filter.TrichYeu)) cmd.Parameters.AddWithValue("@TrichYeu", Like(filter.TrichYeu));
                if (filter.NgayBanHanh.HasValue) cmd.Parameters.AddWithValue("@NgayBanHanh", filter.NgayBanHanh.Value.Date);
                if (filter.TuNam.HasValue) cmd.Parameters.AddWithValue("@TuNgay", new DateTime(filter.TuNam.Value.Year, 1, 1));
                if (filter.DenNam.HasValue && filter.DenNam.Value.Year < 9999)
                    cmd.Parameters.AddWithValue("@DenNgay", new DateTime(filter.DenNam.Value.Year + 1, 1, 1));
            }

            if (!string.IsNullOrEmpty(filter.To) || !string.IsNullOrEmpty(filter.Thua))
            {
                var sb = new StringBuilder(
                    " AND EXISTS (SELECT 1 FROM TBL_LKThuaDat LK INNER JOIN TBLThuaDat T ON T.ID_ThuaDat = LK.ID_ThuaDat WHERE LK.ID_HoSo = H.ID_HoSo ");

                bool ok = true;
                if (!string.IsNullOrEmpty(filter.To))
                {
                    if (int.TryParse(filter.To, out int soTo))
                    {
                        sb.Append(" AND T.SoTo = @To ");
                        cmd.Parameters.AddWithValue("@To", soTo);
                    }
                    else ok = false;
                }
                if (!string.IsNullOrEmpty(filter.Thua))
                {
                    if (int.TryParse(filter.Thua, out int soThua))
                    {
                        sb.Append(" AND T.SoThua = @Thua ");
                        cmd.Parameters.AddWithValue("@Thua", soThua);
                    }
                    else ok = false;
                }
                sb.Append(") ");

                query.Append(ok ? sb.ToString() : " AND 1 = 0 ");
            }

            if (!string.IsNullOrEmpty(filter.Keyword))
            {
                query.Append(" AND (H.MaHoSo LIKE @KW ESCAPE '\\' OR H.SoHoSo LIKE @KW ESCAPE '\\' OR H.TenHoSo LIKE @KW ESCAPE '\\') ");
                cmd.Parameters.AddWithValue("@KW", Like(filter.Keyword));
            }
            if (!string.IsNullOrEmpty(filter.MaHoSo))
            {
                query.Append(" AND H.MaHoSo LIKE @MaHoSo ESCAPE '\\' ");
                cmd.Parameters.AddWithValue("@MaHoSo", Like(filter.MaHoSo));
            }
            if (!string.IsNullOrEmpty(filter.SoHoSo))
            {
                query.Append(" AND H.SoHoSo LIKE @SoHoSo ESCAPE '\\' ");
                cmd.Parameters.AddWithValue("@SoHoSo", Like(filter.SoHoSo));
            }
            if (!string.IsNullOrEmpty(filter.TenHoSo))
            {
                query.Append(" AND H.TenHoSo LIKE @TenHoSo ESCAPE '\\' ");
                cmd.Parameters.AddWithValue("@TenHoSo", Like(filter.TenHoSo));
            }
            if (!string.IsNullOrEmpty(filter.TinhTrang))
            {
                query.Append(" AND TT.TenTinhTrangHS = @TinhTrang ");
                cmd.Parameters.AddWithValue("@TinhTrang", filter.TinhTrang);
            }
            if (filter.DvhcCuIds != null)
            {
                query.Append(filter.DvhcCuIds.Count == 0
                    ? " AND 1 = 0 "
                    : " AND H.ID_DVHCCu IN (" + string.Join(",", filter.DvhcCuIds) + ") ");
            }
            if (filter.DvhcMoiId != null)
            {
                query.Append(" AND H.ID_DVHC = @DvhcMoiId ");
                cmd.Parameters.AddWithValue("@DvhcMoiId", filter.DvhcMoiId.Value);
            }
            if (!string.IsNullOrEmpty(filter.NhomHoSo))
            {
                query.Append(" AND N.TenLinhVuc = @NhomHoSo ");
                cmd.Parameters.AddWithValue("@NhomHoSo", filter.NhomHoSo);
            }
            if (!string.IsNullOrEmpty(filter.LoaiHoSo))
            {
                query.Append(" AND L.TenLoaiHS = @LoaiHoSo ");
                cmd.Parameters.AddWithValue("@LoaiHoSo", filter.LoaiHoSo);
            }
            if (!string.IsNullOrEmpty(filter.NoiDung))
            {
                query.Append(" AND H.TieuDeNoiDungHS LIKE @NoiDung ESCAPE '\\' ");
                cmd.Parameters.AddWithValue("@NoiDung", Like(filter.NoiDung));
            }

            if (filter.HopId.HasValue)
            {
                query.Append(" AND H.ID_Hop = @HopId ");
                cmd.Parameters.AddWithValue("@HopId", filter.HopId.Value);
            }
            else if (filter.NganId.HasValue)
            {
                query.Append(" AND HP.ID_Ngan = @NganId ");
                cmd.Parameters.AddWithValue("@NganId", filter.NganId.Value);
            }
            else if (filter.KeId.HasValue)
            {
                query.Append(" AND NG.ID_Ke = @KeId ");
                cmd.Parameters.AddWithValue("@KeId", filter.KeId.Value);
            }
            else if (filter.KhoId.HasValue)
            {
                query.Append(" AND K.ID_Kho = @KhoId ");
                cmd.Parameters.AddWithValue("@KhoId", filter.KhoId.Value);
            }
        }

        private static string Like(string s)
        {
            s = s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
            return "%" + s + "%";
        }

        private static string BuildChiTietCondition(SearchFilter f)
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(f.SoKyHieu)) sb.Append(" AND C.SoKyHieu LIKE @SoKyHieu ESCAPE '\\' ");
            if (!string.IsNullOrEmpty(f.TacGia)) sb.Append(" AND C.TacGia LIKE @TacGia ESCAPE '\\' ");
            if (!string.IsNullOrEmpty(f.TrichYeu)) sb.Append(" AND C.TRICHYEUND LIKE @TrichYeu ESCAPE '\\' ");
            if (f.NgayBanHanh.HasValue) sb.Append(" AND C.NgayVanBan = @NgayBanHanh ");
            if (f.TuNam.HasValue) sb.Append(" AND C.NgayVanBan >= @TuNgay ");
            if (f.DenNam.HasValue && f.DenNam.Value.Year < 9999) sb.Append(" AND C.NgayVanBan < @DenNgay ");
            return sb.ToString();
        }

        #endregion

        #region Pagination (UI)

        private async Task LoadPageAsync()
        {
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                _rows = await GetSearchResultsFromDbAsync(_currentFilter, _currentPage, _pageSize);
                AttachSelection(_rows);
                dgPerson.ItemsSource = _rows;
                UpdatePaginationUI(isClear: false);
            }
            catch (Exception ex)
            {
                ShowError("Lỗi phân trang", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        private void UpdatePaginationUI(bool isClear)
        {
            PageButtonsPanel.Children.Clear();

            if (isClear)
            {
                tbTotalPages.Text = "/ 0";
                txtPageNumber.Text = "0";
                return;
            }

            tbTotalPages.Text = $"/ {_totalPages}";
            txtPageNumber.Text = _currentPage.ToString();

            foreach (string pageStr in GetPageNumbers(_currentPage, _totalPages))
            {
                if (pageStr == "...")
                {
                    PageButtonsPanel.Children.Add(new TextBlock
                    {
                        Text = "...",
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(5, 0, 5, 0),
                        FontSize = 16
                    });
                    continue;
                }

                bool isCurrent = int.Parse(pageStr) == _currentPage;
                var btn = new System.Windows.Controls.Button
                {
                    Content = pageStr,
                    Width = 30,
                    Height = 30,
                    Margin = new Thickness(2, 0, 2, 0),
                    Background = isCurrent ? System.Windows.Media.Brushes.LightSkyBlue : System.Windows.Media.Brushes.White,
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                btn.Click += PageButton_Click;
                PageButtonsPanel.Children.Add(btn);
            }
        }

        private static List<string> GetPageNumbers(int current, int total)
        {
            var result = new List<string>();
            if (total <= 7)
            {
                for (int i = 1; i <= total; i++) result.Add(i.ToString());
                return result;
            }

            result.Add("1");
            if (current > 3) result.Add("...");

            int start = Math.Max(2, current - 1);
            int end = Math.Min(total - 1, current + 1);
            for (int i = start; i <= end; i++) result.Add(i.ToString());

            if (current < total - 2) result.Add("...");
            result.Add(total.ToString());
            return result;
        }

        private async void PageButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button btn
                && int.TryParse(btn.Content?.ToString(), out int page)
                && page != _currentPage)
            {
                _currentPage = page;
                await LoadPageAsync();
            }
        }

        private async void txtPageNumber_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != System.Windows.Input.Key.Enter) return;

            if (int.TryParse(txtPageNumber.Text, out int page) && page >= 1 && page <= _totalPages)
            {
                if (page != _currentPage)
                {
                    _currentPage = page;
                    await LoadPageAsync();
                }
            }
            else
            {
                System.Windows.MessageBox.Show($"Vui lòng nhập từ 1 đến {_totalPages}!");
                txtPageNumber.Text = _currentPage.ToString();
            }
        }

        #endregion

        #region Helpers

        private static string GetComboText(System.Windows.Controls.ComboBox? cb)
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

        private static void ClearCombo(System.Windows.Controls.ComboBox cb)
        {
            cb.SelectedIndex = -1;
            if (cb.IsEditable) cb.Text = string.Empty;
        }

        private void SetStatus(string text)
        {
            _statusBase = text;
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            string s = _statusBase;
            if (_quick != QuickMode.None) s += "   •   Lọc nhanh: " + QuickLabel(_quick);
            if (_selectedIds.Count > 0) s += "   •   Đã chọn " + _selectedIds.Count.ToString("N0");
            tbStatus.Text = s;

            btnExport.Content = _selectedIds.Count > 0
                ? "⬇ Xuất Excel (" + _selectedIds.Count.ToString("N0") + ")"
                : "⬇ Xuất Excel";
        }

        private static string QuickCondition(QuickMode mode)
        {
            switch (mode)
            {
                case QuickMode.NoThuaDat:
                    return "NOT EXISTS (SELECT 1 FROM TBL_LKThuaDat LKQ INNER JOIN TBLThuaDat TQ ON TQ.ID_ThuaDat = LKQ.ID_ThuaDat WHERE LKQ.ID_HoSo = H.ID_HoSo)";
                case QuickMode.NoStorage:
                    return "NOT EXISTS (SELECT 1 FROM TBLHop HQ WHERE HQ.ID_Hop = H.ID_Hop)";
                case QuickMode.NoDvhcMoi:
                    return "NOT EXISTS (SELECT 1 FROM TBLDVHC DQ WHERE DQ.ID_DVHC = H.ID_DVHC)";
                case QuickMode.NoVanBan:
                    return "NOT EXISTS (SELECT 1 FROM TBLHoSoChiTiet CQ WHERE CQ.ID_HoSo = H.ID_HoSo AND CQ.ISDELETE = 0)";
                default:
                    return "1 = 1";
            }
        }

        private static string QuickLabel(QuickMode mode)
        {
            switch (mode)
            {
                case QuickMode.NoThuaDat: return "Chưa có tờ thửa";
                case QuickMode.NoStorage: return "Chưa có vị trí lưu trữ";
                case QuickMode.NoDvhcMoi: return "Chưa có xã/phường mới";
                case QuickMode.NoVanBan: return "Chưa có văn bản chi tiết";
                default: return string.Empty;
            }
        }

        private static void ShowError(string title, Exception ex)
        {
            System.Windows.MessageBox.Show(title + ":\n" + ex.Message, "Lỗi",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }

        #endregion

        #region Data Models

        private static class XlsxWriter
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

        private enum QuickMode
        {
            None,
            NoThuaDat,
            NoStorage,
            NoDvhcMoi,
            NoVanBan
        }

        private class SearchFilter
        {
            public string MaHoSo { get; set; } = string.Empty;
            public string SoHoSo { get; set; } = string.Empty;
            public string TenHoSo { get; set; } = string.Empty;
            public string TinhTrang { get; set; } = string.Empty;
            public List<int>? DvhcCuIds { get; set; }
            public int? DvhcMoiId { get; set; }
            public string NhomHoSo { get; set; } = string.Empty;
            public string LoaiHoSo { get; set; } = string.Empty;
            public string NoiDung { get; set; } = string.Empty;
            public DateTime? NgayBanHanh { get; set; }
            public DateTime? TuNam { get; set; }
            public DateTime? DenNam { get; set; }
            public string To { get; set; } = string.Empty;
            public string Thua { get; set; } = string.Empty;
            public int? KhoId { get; set; }
            public int? KeId { get; set; }
            public int? NganId { get; set; }
            public int? HopId { get; set; }
            public string SoKyHieu { get; set; } = string.Empty;
            public string TacGia { get; set; } = string.Empty;
            public string TrichYeu { get; set; } = string.Empty;
            public string Keyword { get; set; } = string.Empty;
            public QuickMode Quick { get; set; } = QuickMode.None;
            public List<int>? Ids { get; set; }

            public SearchFilter WithIds(List<int>? ids)
            {
                var copy = (SearchFilter)MemberwiseClone();
                copy.Ids = ids;
                return copy;
            }

            public bool HasChiTietFilter =>
                !string.IsNullOrEmpty(SoKyHieu) || !string.IsNullOrEmpty(TacGia) ||
                !string.IsNullOrEmpty(TrichYeu) || NgayBanHanh.HasValue ||
                TuNam.HasValue || DenNam.HasValue;

            public bool NeedsLoai => !string.IsNullOrEmpty(LoaiHoSo) || !string.IsNullOrEmpty(NhomHoSo);

            public bool NeedsStorage => KhoId.HasValue || KeId.HasValue || NganId.HasValue || HopId.HasValue;
        }

        private class HoSo : INotifyPropertyChanged
        {
            public event PropertyChangedEventHandler? PropertyChanged;

            private bool _isSelected;

            public bool IsSelected
            {
                get => _isSelected;
                set
                {
                    if (_isSelected == value) return;
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }

            public int Stt { get; set; }
            public int IdHoSo { get; set; }
            public string MaHoSo { get; set; } = string.Empty;
            public string SoHoSo { get; set; } = string.Empty;
            public string TenHoSo { get; set; } = string.Empty;
            public string NoiDungHoSo { get; set; } = string.Empty;
            public string To { get; set; } = string.Empty;
            public string Thua { get; set; } = string.Empty;
            public string LoaiHoSo { get; set; } = string.Empty;
            public string NhomHoSo { get; set; } = string.Empty;
            public string DonViCu { get; set; } = string.Empty;
            public string DonViMoi { get; set; } = string.Empty;
            public string SoKyHieu { get; set; } = string.Empty;
            public string TacGia { get; set; } = string.Empty;
            public string TrichYeu { get; set; } = string.Empty;
            public DateTime? NgayVanBan { get; set; }
            public string TinhTrang { get; set; } = string.Empty;
            public string Kho { get; set; } = string.Empty;
            public string Ke { get; set; } = string.Empty;
            public string Ngan { get; set; } = string.Empty;
            public string Hop { get; set; } = string.Empty;

            public string NgayVanBanText => NgayVanBan.HasValue ? NgayVanBan.Value.ToString("dd/MM/yyyy") : string.Empty;
        }

        #endregion
    }
}
