#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BoLoc = UI.TraCuuBanDoBoLoc;
using HoSoBanDo = UI.HoSoBanDoTraCuuItem;
using LocNhanh = UI.LocNhanhBanDo;

namespace UI
{
    public partial class TraCuuBanDo : System.Windows.Controls.UserControl
    {
        #region Trường dữ liệu

        private readonly TraCuuBanDoService _searchService = new TraCuuBanDoService();
        private CancellationTokenSource? _queryCts;
        private int _kichThuocTrang = 20;

        private List<HoSoBanDo> _dong = new List<HoSoBanDo>();
        private int _trang = 1;
        private int _tongTrang = 1;
        private int _tongSo = 0;
        private bool _daNap = false;

        private bool _dangNapDvhc;
        private readonly DvhcBoLoc _dvhc = new DvhcBoLoc();

        private BoLoc _boLoc = new BoLoc();

        private LocNhanh _locNhanh = LocNhanh.None;

        private readonly HashSet<int> _idDaChon = new HashSet<int>();
        private System.Windows.Controls.CheckBox? _chkTatCa;
        private int _viTriMocChon = -1;
        private bool _dangCapNhatTatCa;
        private string _trangThaiGoc = string.Empty;

        private const string GoiY = "Nhập thông tin rồi bấm Tìm kiếm, hoặc chọn một mục ở khung Lọc nhanh.";

        private enum CheDoHienThi { CoBan = 0, TyLe = 1, TatCa = 2 }
        private CheDoHienThi _cheDoHienThi = CheDoHienThi.CoBan;

        private static readonly HashSet<string> CotTyLe = new HashSet<string>
        {
            "Tỷ lệ 500", "Tỷ lệ 1000", "Tỷ lệ 2000", "Tỷ lệ 5000", "Tỷ lệ 10000"
        };

        private static readonly HashSet<string> CotKhoBanDo = new HashSet<string>
        {
            "Tổng số tờ BĐ", "Thuộc đĩa số", "Kho", "Ngăn", "Kệ"
        };

        private static readonly HashSet<string> CotNhanDienBanDo = new HashSet<string>
        {
            "STT", "Mã Hồ Sơ", "Tập BĐ số", "Nội dung", "Tổng số tờ BĐ", "Xem"
        };

        private static readonly HashSet<string> CotToiGian = new HashSet<string>
        {
            "STT", "Mã Hồ Sơ", "Tập BĐ số", "Nội dung", "Tổng số tờ BĐ", "Kho", "Ngăn", "Kệ", "Xem"
        };

        private readonly Dictionary<string, System.Windows.Controls.CheckBox> _chkCotTheoTen = new Dictionary<string, System.Windows.Controls.CheckBox>();
        private bool _dangDongBoChonCot;

        #endregion

        #region Khởi tạo

        public TraCuuBanDo()
        {
            InitializeComponent();
            Loaded += TraCuu_Loaded;
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: false, boQuaDataGrid: false);
            Unloaded += (_, _) => HuyTruyVanHienTai();
        }

        private CancellationTokenSource TaoTruyVanMoi()
        {
            var truoc = _queryCts;
            var moi = new CancellationTokenSource();
            _queryCts = moi;
            if (truoc != null)
            {
                try { truoc.Cancel(); } catch { }
            }
            return moi;
        }

        private void HuyTruyVanHienTai()
        {
            var truoc = _queryCts;
            _queryCts = null;
            if (truoc != null)
            {
                try { truoc.Cancel(); } catch { }
            }
        }

        private async void TraCuu_Loaded(object sender, RoutedEventArgs e)
        {
            if (_daNap) return;
            _daNap = true;

            KhoiTaoMenuChonCot();
            ApDungCheDoHienThi();
            ApDungXuongDong();
            CapNhatPhanTrang(isClear: true);
            DatTrangThai(GoiY);

            try
            {
                await NapDanhMucAsync();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Lỗi tải danh mục", ex);
            }

            await NapSoLuongLocNhanhAsync();
        }

        private async Task NapDanhMucAsync()
        {
            var tTyLe = Db.GetLookupAsync("sp_TyLe_LayDanhSach");

            var tLoai = Db.GetNamesAsync("sp_HoSoBanDo_LayTenLoaiHS");
            var tNhom = Db.GetNamesAsync("sp_HoSoBanDo_LayTenLinhVuc");

            var tKho = Db.GetLookupTheoDonViAsync("sp_Kho_LayLookup");

            await Task.WhenAll(tTyLe, tLoai, tNhom, tKho);

            cboTyLe.ItemsSource = tTyLe.Result.Select(x => x.Name).ToList();
            cboLoaiHoSo.ItemsSource = tLoai.Result;
            cboNhomBanDo.ItemsSource = tNhom.Result;
            cboKho.ItemsSource = tKho.Result;

            await TaiDanhMucDvhcAsync();
        }

        #endregion

        #region Vị trí lưu trữ: Kho -> Kệ -> Ngăn

        private async void CboKho_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            DatLaiCombo(cboKe);
            DatLaiCombo(cboNgan);

            if (!(cboKho.SelectedItem is LookupItem kho)) return;
            try
            {
                cboKe.ItemsSource = await Db.GetLookupAsync(
                    "sp_Ke_LayTheoKho", Db.P("@Id", kho.Id));
            }
            catch (Exception ex) { ThongBao.BaoLoi("Lỗi tải Kệ", ex); }
        }

        private async void CboKe_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            DatLaiCombo(cboNgan);

            if (!(cboKe.SelectedItem is LookupItem ke)) return;
            try
            {
                cboNgan.ItemsSource = await Db.GetLookupAsync(
                    "sp_Ngan_LayTheoKe", Db.P("@Id", ke.Id));
            }
            catch (Exception ex) { ThongBao.BaoLoi("Lỗi tải Ngăn", ex); }
        }

        private static void DatLaiCombo(System.Windows.Controls.ComboBox cb)
        {
            cb.SelectedIndex = -1;
            cb.ItemsSource = null;
            if (cb.IsEditable) cb.Text = string.Empty;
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

        private async void BtnSearch_Click(object sender, RoutedEventArgs e)
        {
            await TimKiemAsync();
        }

        private async void TxtTimKiemNhanh_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                await TimKiemAsync();
            }
        }

        private async void SearchCard_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter
                && e.OriginalSource is System.Windows.Controls.TextBox tb
                && !tb.AcceptsReturn)
            {
                e.Handled = true;
                await TimKiemAsync();
            }
        }

        private async void BtnQuick_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is System.Windows.Controls.RadioButton rb)) return;
            if (!Enum.TryParse(rb.Tag?.ToString(), out LocNhanh mode)) return;

            if (_locNhanh == mode)
            {
                rb.IsChecked = false;
                _locNhanh = LocNhanh.None;
            }
            else
            {
                _locNhanh = mode;
            }

            await TimKiemAsync();
        }

        private async void BtnClearFilter_Click(object sender, RoutedEventArgs e)
        {
            txtTapBanDo.Text = string.Empty;
            txtToBanDo.Text = string.Empty;
            XoaCombo(cboTyLe);
            txtTimKiemNhanh.Text = string.Empty;

            _locNhanh = LocNhanh.None;
            foreach (UIElement child in pnlQuick.Children)
            {
                if (child is System.Windows.Controls.RadioButton rb) rb.IsChecked = false;
            }

            ResetDvhc();
            XoaCombo(cboNhomBanDo);
            XoaCombo(cboLoaiHoSo);
            txtNoiDung.Text = string.Empty;
            dpNgayDoVe.SelectedDate = null;
            dpNgayPheDuyet.SelectedDate = null;

            XoaCombo(cboKho);

            DatCheDoHienThi(CheDoHienThi.CoBan);

            XoaLuoi();
            DatTrangThai(GoiY);
            await NapSoLuongLocNhanhAsync(boQuaCache: true);
        }

        private void BtnXoaNgayDoVe_Click(object sender, RoutedEventArgs e)
        {
            dpNgayDoVe.SelectedDate = null;
        }

        private void BtnXoaNgayPheDuyet_Click(object sender, RoutedEventArgs e)
        {
            dpNgayPheDuyet.SelectedDate = null;
        }

        private void BtnAdvanced_Click(object sender, RoutedEventArgs e)
        {
            bool show = pnlAdvanced.Visibility != Visibility.Visible;
            pnlAdvanced.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            btnAdvanced.Content = show ? "⚙ Tìm nâng cao ▲" : "⚙ Tìm nâng cao ▼";
        }

        private void DgPerson_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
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

        private void XoaLuoi()
        {
            _dong = new List<HoSoBanDo>();
            _idDaChon.Clear();
            _viTriMocChon = -1;
            CapNhatChonTatCa();
            dgPerson.ItemsSource = null;
            _tongSo = 0;
            _tongTrang = 1;
            _trang = 1;
            CapNhatPhanTrang(isClear: true);
        }

        #endregion

        #region Chọn dòng & Xuất Excel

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
            _dangCapNhatTatCa = true;
            try
            {
                foreach (HoSoBanDo r in _dong)
                {
                    r.IsSelected = value;
                    if (value) _idDaChon.Add(r.IdHoSoBD);
                    else _idDaChon.Remove(r.IdHoSoBD);
                }
            }
            finally
            {
                _dangCapNhatTatCa = false;
            }
            _viTriMocChon = -1;
            CapNhatChonTatCa();
            CapNhatTrangThai();
        }

        private void ChkRow_Click(object sender, RoutedEventArgs e)
        {
            ChonNhieuDongHelper.XuLyCheckBoxClick<HoSoBanDo>(
                dgPerson, sender, ref _viTriMocChon,
                (r, v) => r.IsSelected = v);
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

            ChonNhieuDongHelper.XuLyShiftClickDong<HoSoBanDo>(
                dgPerson, e, ref _viTriMocChon,
                r => r.IsSelected,
                (r, v) => r.IsSelected = v);
        }

        #region Tùy chỉnh hiển thị cột & Xuống dòng

        private void DatCheDoHienThi(CheDoHienThi mode)
        {
            _cheDoHienThi = mode;
            ApDungCheDoHienThi();
        }

        private void ApDungCheDoHienThi()
        {
            if (dgPerson == null || dgPerson.Columns.Count == 0) return;

            CheDoHienThi mode = _cheDoHienThi;
            foreach (DataGridColumn col in dgPerson.Columns)
            {
                string? header = col.Header as string;
                if (header == null) { col.Visibility = Visibility.Visible; continue; }

                bool laTyLe = CotTyLe.Contains(header);
                bool hien;
                switch (mode)
                {
                    case CheDoHienThi.TyLe:
                        hien = laTyLe || CotNhanDienBanDo.Contains(header);
                        break;
                    case CheDoHienThi.CoBan:
                        hien = !laTyLe;
                        break;
                    default:
                        hien = true;
                        break;
                }
                col.Visibility = hien ? Visibility.Visible : Visibility.Collapsed;
            }

            DongBoTrangThaiMenuChonCot();
        }

        private void KhoiTaoMenuChonCot()
        {
            if (dgPerson == null || pnlCotHoSo == null || pnlCotTyLeKho == null) return;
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

                bool nhomPhai = CotTyLe.Contains(header) || CotKhoBanDo.Contains(header);
                (nhomPhai ? pnlCotTyLeKho : pnlCotHoSo).Children.Add(chk);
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

        private void BtnCotCoBan_Click(object sender, RoutedEventArgs e)
        {
            DatCheDoHienThi(CheDoHienThi.CoBan);
        }

        private void BtnCotTyLe_Click(object sender, RoutedEventArgs e)
        {
            DatCheDoHienThi(CheDoHienThi.TyLe);
        }

        private void BtnCotTatCa_Click(object sender, RoutedEventArgs e)
        {
            DatCheDoHienThi(CheDoHienThi.TatCa);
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

        private void CapNhatChonTatCa()
        {
            ChonNhieuDongHelper.CapNhatCheckBoxTatCa(_chkTatCa!, _dong, r => r.IsSelected);
        }

        private void GanChon(List<HoSoBanDo> rows)
        {
            _viTriMocChon = -1;
            foreach (HoSoBanDo r in rows)
            {
                r.IsSelected = _idDaChon.Contains(r.IdHoSoBD);
                r.PropertyChanged += HoSo_ThayDoi;
            }
            CapNhatChonTatCa();
            CapNhatTrangThai();
        }

        private void HoSo_ThayDoi(object? sender, PropertyChangedEventArgs e)
        {
            if (_dangCapNhatTatCa || e.PropertyName != nameof(HoSoBanDo.IsSelected) || !(sender is HoSoBanDo hs)) return;

            if (hs.IsSelected) _idDaChon.Add(hs.IdHoSoBD);
            else _idDaChon.Remove(hs.IdHoSoBD);

            CapNhatChonTatCa();
            CapNhatTrangThai();
        }

        private async void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_tongSo == 0)
            {
                ThongBao.ThongTin("Chưa có danh sách để xuất. Hãy tìm kiếm trước.", "Thông báo", System.Windows.Window.GetWindow(this));
                return;
            }

            bool onlySelected = _idDaChon.Count > 0;
            int expected = onlySelected ? _idDaChon.Count : _tongSo;
            if (expected > 1000000)
            {
                ThongBao.CanhBao("Quá nhiều dòng để xuất (tối đa khoảng 1.000.000). Hãy lọc thêm rồi xuất lại.",
                    "Thông báo", System.Windows.Window.GetWindow(this));
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Xuất danh sách hồ sơ bản đồ ra Excel",
                Filter = "Excel (*.xlsx)|*.xlsx",
                FileName = "DanhSachHoSoBanDo_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".xlsx"
            };
            if (dlg.ShowDialog() != true) return;

            btnExport.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                BoLoc filter = _boLoc.WithIds(onlySelected ? new List<int>(_idDaChon) : null);

                var headers = new[]
                {
                    "STT", "Mã hồ sơ", "Tập BĐ số", "Nội dung", "Loại hồ sơ", "Nhóm hồ sơ", "Đơn vị hành chính cũ", "Đơn vị hành chính mới",
                    "Tổng số tờ BĐ", "Tỷ lệ 500", "Tỷ lệ 1000", "Tỷ lệ 2000", "Tỷ lệ 5000", "Tỷ lệ 10000",
                    "Ngày đo vẽ", "Ngày phê duyệt", "Thuộc đĩa số", "Kho", "Ngăn", "Kệ", "Ghi chú"
                };
                var widths = new double[] { 7, 22, 14, 45, 24, 22, 30, 30, 14, 11, 11, 11, 11, 11, 14, 16, 16, 10, 10, 10, 30 };

                string path = dlg.FileName;
                int exportedCount = await XlsxWriter.SaveStreamingAsync(
                    path,
                    "Danh sách hồ sơ bản đồ",
                    headers,
                    widths,
                    async (writeRow, ct) =>
                    {
                        await _searchService.XuatTheoLoAsync(filter, 2000, h =>
                        {
                            writeRow(new[]
                            {
                                h.Stt.ToString(), h.MaHoSo, h.TapBDSo, h.NoiDung, h.LoaiHoSo, h.NhomHoSo, h.DonViCu, h.DonViMoi,
                                h.TongSoToBD, h.TyLe500, h.TyLe1000, h.TyLe2000, h.TyLe5000, h.TyLe10000,
                                h.NgayDoVe, h.NgayPheDuyet, h.DiaSo, h.Kho, h.Ngan, h.Ke, h.GhiChu
                            });
                        }, ct).ConfigureAwait(false);
                    });

                NguoiDungService.GhiNhatKyNen("Tra cứu bản đồ", "Xuất Excel", "TBLHoSoBanDo", null, $"Xuất {exportedCount} hồ sơ bản đồ ra Excel");

                if (ThongBao.XacNhan(
                    "Đã xuất " + exportedCount.ToString("N0") + " hồ sơ.\n\nMở file ngay?", "Xuất Excel",
                    MessageBoxImage.Information, System.Windows.Window.GetWindow(this)))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không xuất được file Excel (file đang mở ở chương trình khác?)", ex);
            }
            finally
            {
                btnExport.IsEnabled = true;
                Mouse.OverrideCursor = null;
            }
        }

        #endregion

        #region Lọc nhanh: số hồ sơ trên nhãn

        private async Task NapSoLuongLocNhanhAsync(bool boQuaCache = false)
        {
            try
            {
                var kq = await _searchService.LaySoLuongLocNhanhAsync(boQuaCache);
                if (kq == null) return;

                DatNhan(bdNoToBanDo, tbCntNoToBanDo, kq.NoToBanDo);
                DatNhan(bdNoStorage, tbCntNoStorage, kq.NoStorage);
                DatNhan(bdNoDvhcMoi, tbCntNoDvhcMoi, kq.NoDvhcMoi);
            }
            catch (Exception ex) when (DichVuCoSo.LaLoiHuy(ex))
            {
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Đếm lọc nhanh lỗi: " + ex.Message);
            }
        }

        private static void DatNhan(Border badge, TextBlock label, int count)
        {
            label.Text = count.ToString("N0");
            badge.Background = new SolidColorBrush(count > 0 ? System.Windows.Media.Color.FromRgb(0xDC, 0x26, 0x26) : System.Windows.Media.Color.FromRgb(0x16, 0xA3, 0x4A));
            badge.Visibility = Visibility.Visible;
        }

        private static string NhanLocNhanh(LocNhanh mode)
        {
            switch (mode)
            {
                case LocNhanh.NoToBanDo: return "Chưa có tờ bản đồ";
                case LocNhanh.NoStorage: return "Chưa có vị trí lưu trữ";
                case LocNhanh.NoDvhcMoi: return "Chưa có xã/phường mới";
                default: return string.Empty;
            }
        }

        #endregion

        #region Đơn vị hành chính (Tỉnh cũ -> Huyện cũ -> Xã cũ ; Tỉnh hiện tại -> Xã mới)

        private static void NapCombo(System.Windows.Controls.ComboBox cbo, System.Collections.IEnumerable? ds)
        {
            cbo.DisplayMemberPath = "Ten";
            cbo.SelectedValuePath = "Id";
            cbo.ItemsSource = ds;
        }

        private async Task TaiDanhMucDvhcAsync()
        {
            try
            {
                var service = new HoSoService();
                DvhcDuLieu dl = await service.DVHCTatCaAsync();
                NapDVHC(dl);
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được danh mục đơn vị hành chính", ex);
            }
        }

        private void NapDVHC(DvhcDuLieu dl)
        {
            _dangNapDvhc = true;
            try
            {
                _dvhc.Nap(dl);

                NapCombo(cboTinhCu, _dvhc.TinhCu);
                cboTinhCu.SelectedIndex = -1;
                NapCombo(cboTinh, _dvhc.TinhMoi);
                cboTinh.SelectedIndex = _dvhc.TinhMoi.Count == 1 ? 0 : -1;
                NapCombo(cboHuyenCu, _dvhc.HuyenCu(null));
                NapCombo(cboDVHCCu, null);
                NapCombo(cboDVHC, _dvhc.TatCaDvhc);
            }
            finally { _dangNapDvhc = false; }
        }

        private void ResetDvhc()
        {
            _dangNapDvhc = true;
            try
            {
                cboTinhCu.SelectedIndex = -1;
                NapCombo(cboHuyenCu, _dvhc.HuyenCu(null));
                NapCombo(cboDVHCCu, null);
                NapCombo(cboDVHC, _dvhc.TatCaDvhc);
            }
            finally { _dangNapDvhc = false; }
        }

        private void CboTinhCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNapDvhc || !_dvhc.DaNap) return;
            _dangNapDvhc = true;
            try
            {
                NapCombo(cboHuyenCu, _dvhc.HuyenCu(cboTinhCu.SelectedValue as string));
                NapCombo(cboDVHCCu, null);
                NapCombo(cboDVHC, _dvhc.TatCaDvhc);
            }
            finally { _dangNapDvhc = false; }
        }

        private void CboHuyenCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNapDvhc || !_dvhc.DaNap) return;
            _dangNapDvhc = true;
            try
            {
                var huyen = cboHuyenCu.SelectedItem as DvhcCuItem;
                var xa = huyen == null ? new List<DvhcCuItem>() : _dvhc.XaCu(huyen.MaHuyen);
                NapCombo(cboDVHCCu, xa);
                NapCombo(cboDVHC, _dvhc.TatCaDvhc);
            }
            finally { _dangNapDvhc = false; }
        }

        private void CboDVHCCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNapDvhc || !_dvhc.DaNap) return;
            var xaCu = cboDVHCCu.SelectedItem as DvhcCuItem;
            if (xaCu == null) return;

            _dangNapDvhc = true;
            try
            {
                var ds = _dvhc.DvhcTuongUng(xaCu.Id);

                if (ds.Count == 0)
                {
                    NapCombo(cboDVHC, _dvhc.TatCaDvhc);
                }
                else
                {
                    NapCombo(cboDVHC, ds);
                    if (ds.Count == 1) cboDVHC.SelectedIndex = 0;
                }
            }
            finally { _dangNapDvhc = false; }
        }

        private List<string>? LayIdXaCuCanLoc()
        {
            if (cboDVHCCu.SelectedItem is DvhcCuItem xa)
                return new List<string> { xa.Id };

            if (cboHuyenCu.SelectedItem is DvhcCuItem huyen)
                return _dvhc.XaCu(huyen.MaHuyen).Select(d => d.Id).ToList();

            if (cboTinhCu.SelectedValue is string tinh)
                return _dvhc.HuyenCu(tinh).SelectMany(h => _dvhc.XaCu(h.MaHuyen)).Select(d => d.Id).ToList();

            return null;
        }

        #endregion

        #region Xem chi tiết hồ sơ bản đồ

        private async void DgPerson_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            DependencyObject? d = e.OriginalSource as DependencyObject;
            while (d != null && !(d is DataGridRow))
            {
                if (d is System.Windows.Controls.Primitives.ButtonBase) return;
                d = LayCha(d);
            }

            if (d is DataGridRow row && row.Item is HoSoBanDo hs)
            {
                try { await MoChiTietAsync(hs); }
                catch (Exception ex) { ThongBao.BaoLoi("Lỗi mở chi tiết hồ sơ bản đồ", ex); }
            }
        }

        private async void DgPerson_PreviewMouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            DependencyObject? d = e.OriginalSource as DependencyObject;
            while (d != null && !(d is DataGridCell)) d = LayCha(d);

            if (d is DataGridCell cell
                && cell.Column != null
                && cell.Column.Header as string == "Xem"
                && cell.DataContext is HoSoBanDo hs)
            {
                try { await MoChiTietAsync(hs); }
                catch (Exception ex) { ThongBao.BaoLoi("Lỗi mở chi tiết hồ sơ bản đồ", ex); }
            }
        }

        private static DependencyObject? LayCha(DependencyObject d)
        {
            if (d is System.Windows.Media.Visual || d is System.Windows.Media.Media3D.Visual3D)
                return VisualTreeHelper.GetParent(d);
            return LogicalTreeHelper.GetParent(d);
        }

        private async Task MoChiTietAsync(HoSoBanDo hs)
        {
            var view = new ChiTietBanDoS(hs.IdHoSoBD);
            var win = new System.Windows.Window
            {
                Title = "Chi tiết hồ sơ bản đồ - " + hs.TapBDSo,
                Content = view,
                Width = 1200,
                Height = 800,
                MinWidth = 900,
                MinHeight = 600,
                ShowInTaskbar = false
            };

            CuaSoHelper.MoHopThoai(win, this);

            if (view.HasChanges)
            {
                TraCuuBanDoService.XoaCacheLocNhanh();
                await NapTrangAsync();
                await NapSoLuongLocNhanhAsync(boQuaCache: true);
            }
        }

        #endregion

        #region Tìm kiếm (phân trang phía máy chủ qua Stored Procedure)

        private BoLoc LayBoLocTuForm(bool isAdvanced)
        {
            var f = new BoLoc
            {
                TapBD = txtTapBanDo.Text?.Trim() ?? string.Empty,
                ToBD = txtToBanDo.Text?.Trim() ?? string.Empty,
                TyLe = LayChuCombo(cboTyLe),
                TuKhoa = txtTimKiemNhanh.Text?.Trim() ?? string.Empty,
                KhoId = (cboKho.SelectedItem as LookupItem)?.Id,
                KeId = (cboKe.SelectedItem as LookupItem)?.Id,
                NganId = (cboNgan.SelectedItem as LookupItem)?.Id,
                MucLocNhanh = _locNhanh
            };

            if (!isAdvanced) return f;

            f.DvhcCuIds = LayIdXaCuCanLoc();
            f.DvhcMoiId = cboDVHC.SelectedValue as string;
            f.PhuongXaMoi = (cboDVHC.SelectedItem as DvhcItem)?.Ten ?? string.Empty;
            f.NhomBanDo = LayChuCombo(cboNhomBanDo);
            f.LoaiHoSo = LayChuCombo(cboLoaiHoSo);
            f.NoiDung = txtNoiDung.Text?.Trim() ?? string.Empty;
            f.NgayDoVe = dpNgayDoVe.SelectedDate;
            f.NgayPheDuyet = dpNgayPheDuyet.SelectedDate;
            return f;
        }

        private async Task TimKiemAsync()
        {
            using var cts = TaoTruyVanMoi();
            CancellationToken ct = cts.Token;

            btnSearch.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;

            try
            {
                _boLoc = LayBoLocTuForm(pnlAdvanced.Visibility == Visibility.Visible);

                _tongSo = await _searchService.DemTongAsync(_boLoc, ct);
                if (ct.IsCancellationRequested) return;

                if (_tongSo == 0)
                {
                    XoaLuoi();
                    DatTrangThai("Không tìm thấy hồ sơ nào phù hợp.");
                    return;
                }

                _tongTrang = Math.Max(1, (int)Math.Ceiling((double)_tongSo / _kichThuocTrang));
                _trang = 1;

                _idDaChon.Clear();
                _dong = await _searchService.LayKetQuaAsync(_boLoc, _trang, _kichThuocTrang, ct);
                if (ct.IsCancellationRequested) return;

                GanChon(_dong);

                dgPerson.ItemsSource = _dong;
                CapNhatPhanTrang(isClear: false);
                DatTrangThai($"Tìm thấy {_tongSo:N0} hồ sơ");
            }
            catch (Exception ex) when (DichVuCoSo.LaLoiHuy(ex, ct))
            {
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Có lỗi xảy ra khi truy xuất cơ sở dữ liệu", ex);
            }
            finally
            {
                if (ReferenceEquals(_queryCts, cts) || _queryCts == null)
                {
                    if (ReferenceEquals(_queryCts, cts)) _queryCts = null;
                    btnSearch.IsEnabled = true;
                    Mouse.OverrideCursor = null;
                }
            }
        }

        #endregion

        #region Phân trang

        private async Task NapTrangAsync()
        {
            using var cts = TaoTruyVanMoi();
            CancellationToken ct = cts.Token;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                _dong = await _searchService.LayKetQuaAsync(_boLoc, _trang, _kichThuocTrang, ct);
                if (ct.IsCancellationRequested) return;

                GanChon(_dong);
                dgPerson.ItemsSource = _dong;
                CapNhatPhanTrang(isClear: false);
            }
            catch (Exception ex) when (DichVuCoSo.LaLoiHuy(ex, ct))
            {
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Lỗi phân trang", ex);
            }
            finally
            {
                if (ReferenceEquals(_queryCts, cts) || _queryCts == null)
                {
                    if (ReferenceEquals(_queryCts, cts)) _queryCts = null;
                    Mouse.OverrideCursor = null;
                }
            }
        }

        private void CapNhatPhanTrang(bool isClear)
        {
            PhanTrang.Ve(PageButtonsPanel, tbTotalPages, txtPageNumber, _trang, _tongTrang, isClear, PageButton_Click);
        }

        private async void PageButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button btn
                && int.TryParse(btn.Content?.ToString(), out int page)
                && page != _trang)
            {
                _trang = page;
                await NapTrangAsync();
            }
        }

        private async void TxtPageNumber_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != System.Windows.Input.Key.Enter) return;

            if (int.TryParse(txtPageNumber.Text, out int page) && page >= 1 && page <= _tongTrang)
            {
                if (page != _trang)
                {
                    _trang = page;
                    await NapTrangAsync();
                }
            }
            else
            {
                ThongBao.CanhBao($"Vui lòng nhập từ 1 đến {_tongTrang}!", "Thông báo", System.Windows.Window.GetWindow(this));
                txtPageNumber.Text = _trang.ToString();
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

        private static void XoaCombo(System.Windows.Controls.ComboBox cb)
        {
            cb.SelectedIndex = -1;
            if (cb.IsEditable) cb.Text = string.Empty;
        }

        private void DatTrangThai(string text)
        {
            _trangThaiGoc = text;
            CapNhatTrangThai();
        }

        private void CapNhatTrangThai()
        {
            string s = _trangThaiGoc;
            if (_locNhanh != LocNhanh.None) s += "   •   Lọc nhanh: " + NhanLocNhanh(_locNhanh);
            if (_idDaChon.Count > 0) s += "   •   Đã chọn " + _idDaChon.Count.ToString("N0");
            tbStatus.Text = s;

            btnExport.Content = _idDaChon.Count > 0 ? "⬇ Xuất Excel (" + _idDaChon.Count.ToString("N0") + ")" : "⬇ Xuất Excel";
        }

        #endregion
    }
}