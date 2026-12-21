using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace UI
{
    public partial class TheoDoiTraMuon : System.Windows.Controls.UserControl
    {
        private CancellationTokenSource? _loadCts;
        private System.Windows.Controls.CheckBox? _chkTatCa;
        private int _viTriMocChon = -1;

        private readonly List<(DataGridColumn Col, System.Windows.Controls.CheckBox CheckBox, string Header)> _tuyChonCot = new();
        private bool _dangDongBoCot;

        private static readonly HashSet<string> CotToiGian = new(StringComparer.OrdinalIgnoreCase)
        {
            "STT", "Mã hồ sơ", "Tên hồ sơ", "Số phiếu", "Người mượn", "Ngày mượn", "Trạng thái"
        };

        private static readonly HashSet<string> CotCoBan = new(StringComparer.OrdinalIgnoreCase)
        {
            "STT", "Mã hồ sơ", "Số hồ sơ", "Tên hồ sơ", "Số phiếu", "Người mượn",
            "Điện thoại", "Ngày mượn", "Người trả", "Ngày trả", "Trạng thái",
            "Kho", "Kệ", "Ngăn", "Ghi Chú"
        };

        private static readonly HashSet<string> CotNhomHoSoMuon = new(StringComparer.OrdinalIgnoreCase)
        {
            "STT", "Mã hồ sơ", "Số hồ sơ", "Tên hồ sơ", "Loại Hồ Sơ", "Nhóm Hồ Sơ",
            "Số phiếu", "Người mượn", "Điện thoại", "Ngày mượn"
        };

        public TheoDoiTraMuon()
        {
            InitializeComponent();
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: false, boQuaDataGrid: false);
            dgPerson.MouseDoubleClick += DgPerson_MouseDoubleClick;
            Unloaded += (_, _) => HuyTaiHienTai();

            KhoiTaoTuyChonCot();
            ApDungXuongDong(true);
            ApDungNhomCot(CotCoBan);
        }

        private CancellationTokenSource TaoTruyVanMoi()
        {
            var truoc = _loadCts;
            var moi = new CancellationTokenSource();
            _loadCts = moi;
            if (truoc != null)
            {
                try { truoc.Cancel(); } catch { }
            }
            return moi;
        }

        private void HuyTaiHienTai()
        {
            var truoc = _loadCts;
            _loadCts = null;
            if (truoc != null)
            {
                try { truoc.Cancel(); } catch { }
            }
        }

        #region Tùy chỉnh hiển thị cột & xuống dòng

        private void KhoiTaoTuyChonCot()
        {
            pnlCotHoSo.Children.Clear();
            pnlCotTraKho.Children.Clear();
            _tuyChonCot.Clear();

            var chkStyle = TryFindResource("CustomFlatCheckBox") as Style;

            for (int i = 1; i < dgPerson.Columns.Count; i++)
            {
                var col = dgPerson.Columns[i];
                string header = col.Header?.ToString()?.Trim() ?? $"Cột {i}";

                var cb = new System.Windows.Controls.CheckBox
                {
                    Content = header,
                    IsChecked = col.Visibility == Visibility.Visible,
                    Margin = new Thickness(0, 3, 0, 3),
                    FontSize = 12.5,
                    Tag = col
                };
                if (chkStyle != null) cb.Style = chkStyle;

                cb.Checked += ChkCot_Changed;
                cb.Unchecked += ChkCot_Changed;

                if (CotNhomHoSoMuon.Contains(header))
                    pnlCotHoSo.Children.Add(cb);
                else
                    pnlCotTraKho.Children.Add(cb);

                _tuyChonCot.Add((col, cb, header));
            }

            CapNhatDemCot();
        }

        private void BtnChonCot_Click(object sender, RoutedEventArgs e)
        {
            popChonCot.IsOpen = !popChonCot.IsOpen;
        }

        private void ChkCot_Changed(object sender, RoutedEventArgs e)
        {
            if (_dangDongBoCot) return;
            if (sender is System.Windows.Controls.CheckBox cb && cb.Tag is DataGridColumn col)
            {
                col.Visibility = cb.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                CapNhatDemCot();
            }
        }

        private void BtnCotCoBan_Click(object sender, RoutedEventArgs e) => ApDungNhomCot(CotCoBan);

        private void BtnCotTatCa_Click(object sender, RoutedEventArgs e) => ApDungNhomCot(null);

        private void BtnCotToiGian_Click(object sender, RoutedEventArgs e) => ApDungNhomCot(CotToiGian);

        private void ApDungNhomCot(HashSet<string>? choPhep)
        {
            _dangDongBoCot = true;
            try
            {
                foreach (var (col, cb, header) in _tuyChonCot)
                {
                    bool hien = choPhep == null || choPhep.Contains(header);
                    col.Visibility = hien ? Visibility.Visible : Visibility.Collapsed;
                    cb.IsChecked = hien;
                }
            }
            finally
            {
                _dangDongBoCot = false;
            }
            CapNhatDemCot();
        }

        private void CapNhatDemCot()
        {
            int tong = _tuyChonCot.Count;
            int dangHien = _tuyChonCot.Count(x => x.Col.Visibility == Visibility.Visible);
            tbDemCotChon.Text = $"{dangHien} / {tong} cột";
            btnChonCot.Content = $"☷ Hiển thị cột ({dangHien}/{tong}) ▾";
        }

        private void ChkXuongDong_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            ApDungXuongDong(chkXuongDong.IsChecked == true);
        }

        private void ApDungXuongDong(bool xuongDong)
        {
            var styleKey = xuongDong ? "CellWrapTextStyle" : "CellSingleLineTextStyle";
            var cellStyle = TryFindResource(styleKey) as Style;

            dgPerson.RowHeight = xuongDong ? double.NaN : 34;

            if (cellStyle != null)
            {
                foreach (var col in dgPerson.Columns)
                {
                    if (col is DataGridTextColumn textCol)
                    {
                        textCol.ElementStyle = cellStyle;
                    }
                }
            }

            if (dgPerson.ItemsSource != null)
            {
                dgPerson.Items.Refresh();
            }
        }

        #endregion

        #region Nạp dữ liệu

        private async void UserControl_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible) await NapDuLieuAsync();
        }

        private async void TxtTimKiem_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter) await NapDuLieuAsync();
        }

        private async void CboTrangThai_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded) await NapDuLieuAsync();
        }

        private async void BtnTimKiem_Click(object sender, RoutedEventArgs e)
        {
            await NapDuLieuAsync();
        }

        private async Task NapDuLieuAsync()
        {
            using var cts = TaoTruyVanMoi();
            CancellationToken ct = cts.Token;
            int trangThai = cboTrangThai.SelectedIndex switch
            {
                0 => MuonTraDAL.DangMuon,
                1 => MuonTraDAL.DaLuuKho,
                _ => MuonTraDAL.TatCa
            };
            string tuKhoa = (txtTimKiem.Text ?? "").Trim();

            try
            {
                try
                {
                    List<MuonTraItem> ds = await MuonTraDAL.LayDanhSachAsync(tuKhoa, trangThai, ct);
                    if (ct.IsCancellationRequested) return;
                    _viTriMocChon = -1;
                    dgPerson.ItemsSource = null;
                    dgPerson.ItemsSource = ds;
                    CapNhatChonTatCa();
                }
                catch (Exception ex) when (DichVuCoSo.LaLoiHuy(ex, ct))
                {
                    return;
                }
                catch (Exception ex)
                {
                    ThongBao.BaoLoi("Không tải được danh sách mượn trả.", ex, Window.GetWindow(this));
                    return;
                }

                try
                {
                    var (soDangMuon, soDaTraThangNay) = await MuonTraDAL.LayThongKeAsync(ct);
                    if (ct.IsCancellationRequested) return;
                    runDangMuon.Text = soDangMuon.ToString();
                    runDaTra.Text = soDaTraThangNay.ToString();
                }
                catch (Exception ex) when (DichVuCoSo.LaLoiHuy(ex, ct))
                {
                }
                catch (Exception ex)
                {
                    ThongBao.BaoLoi("Không tải được thống kê.", ex, Window.GetWindow(this));
                }
            }
            finally
            {
                if (ReferenceEquals(_loadCts, cts)) _loadCts = null;
            }
        }

        #endregion

        #region Trả hồ sơ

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
            var ds = dgPerson.ItemsSource as IEnumerable<MuonTraItem>;
            if (ds != null)
            {
                foreach (MuonTraItem item in ds) item.IsSelected = value;
            }
            _viTriMocChon = -1;
            CapNhatChonTatCa();
        }

        private void CheckBox_Click(object sender, RoutedEventArgs e)
        {
            ChonNhieuDongHelper.XuLyCheckBoxClick<MuonTraItem>(
                dgPerson, sender, ref _viTriMocChon,
                (item, v) => item.IsSelected = v,
                CapNhatChonTatCa);
        }

        private static DependencyObject? LayCha(DependencyObject d)
        {
            if (d is Visual || d is System.Windows.Media.Media3D.Visual3D)
                return VisualTreeHelper.GetParent(d);
            return LogicalTreeHelper.GetParent(d);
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

            ChonNhieuDongHelper.XuLyShiftClickDong<MuonTraItem>(
                dgPerson, e, ref _viTriMocChon,
                item => item.IsSelected,
                (item, v) => item.IsSelected = v,
                CapNhatChonTatCa);
        }

        private void CapNhatChonTatCa()
        {
            var ds = dgPerson.ItemsSource as IList<MuonTraItem>;
            ChonNhieuDongHelper.CapNhatCheckBoxTatCa(
                _chkTatCa!,
                ds,
                item => item.IsSelected);

            int tong = ds?.Count ?? 0;
            int daChon = ds?.Count(x => x.IsSelected) ?? 0;
            int daChonDangMuon = ds?.Count(x => x.IsSelected && x.MaTrangThai == MuonTraDAL.DangMuon) ?? 0;

            tbStatus.Text = daChon > 0
                ? $"Hiển thị {tong} hồ sơ • Đã tích {daChon}"
                : $"Hiển thị {tong} hồ sơ";

            btnTraHoSo.Content = daChonDangMuon > 0
                ? $"↩ Trả hồ sơ ({daChonDangMuon})"
                : "↩ Trả hồ sơ";
        }

        private async void BtnTraHoSo_Click(object sender, RoutedEventArgs e)
        {
            var ds = dgPerson.ItemsSource as IEnumerable<MuonTraItem>;
            var dsTich = ds?.Where(x => x.IsSelected && x.MaTrangThai == MuonTraDAL.DangMuon)
                           .Select(x => x.IdMuonTra).ToList() ?? new List<int>();

            if (dsTich.Count > 0)
            {
                await MoPhieuTraTheoDanhSachAsync(dsTich);
                return;
            }

            if (dgPerson.SelectedItem is MuonTraItem dongDangChon)
            {
                await MoPhieuTraAsync(dongDangChon);
                return;
            }

            ThongBao.ThongTin(
                "Vui lòng tích chọn ít nhất một hồ sơ đang mượn (hoặc chọn dòng cần trả).",
                "Thông báo", Window.GetWindow(this));
        }

        private async void DgPerson_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            DependencyObject? d = e.OriginalSource as DependencyObject;
            while (d != null && !(d is DataGridRow))
            {
                if (d is System.Windows.Controls.Primitives.ButtonBase) return;
                if (d is System.Windows.Controls.Primitives.ScrollBar) return;
                if (d is System.Windows.Controls.Primitives.DataGridColumnHeader) return;
                d = LayCha(d);
            }

            if (d is DataGridRow row && row.Item is MuonTraItem item)
            {
                try
                {
                    await MoPhieuTraAsync(item);
                }
                catch (Exception ex)
                {
                    ThongBao.BaoLoi("Lỗi mở phiếu trả.", ex, Window.GetWindow(this));
                }
            }
        }

        private List<int> LayDanhSachCanTra(MuonTraItem dongBam)
        {
            var dsTich = (dgPerson.ItemsSource as IEnumerable<MuonTraItem>)?.Where(x => x.IsSelected && x.MaTrangThai == MuonTraDAL.DangMuon)
                .Select(x => x.IdMuonTra).ToList() ?? new List<int>();

            if (dsTich.Count > 0) return dsTich;

            return dongBam.MaTrangThai == MuonTraDAL.DangMuon ? new List<int> { dongBam.IdMuonTra } : new List<int>();
        }

        private async Task MoPhieuTraAsync(MuonTraItem dongBam)
        {
            List<int> dsId = LayDanhSachCanTra(dongBam);
            if (dsId.Count == 0)
            {
                ThongBao.ThongTin("Hồ sơ này đã trả và lưu trong kho rồi.", "Thông báo", Window.GetWindow(this));
                return;
            }

            await MoPhieuTraTheoDanhSachAsync(dsId);
        }

        private async Task MoPhieuTraTheoDanhSachAsync(List<int> dsId)
        {
            var phieu = new PhieuTra();
            phieu.DatHoSoTra(dsId);

            var win = new System.Windows.Window
            {
                Title = "Phiếu trả hồ sơ",
                Content = phieu,
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false
            };

            bool daLuu = false;
            phieu.DongPhieu += luu => { daLuu = luu; win.Close(); };
            CuaSoHelper.MoHopThoai(win, this);

            if (daLuu) await NapDuLieuAsync();
        }

        #endregion
    }
}
