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

        public TheoDoiTraMuon()
        {
            InitializeComponent();
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: false, boQuaDataGrid: false);
            dgPerson.MouseDoubleClick += DgPerson_MouseDoubleClick;
            Unloaded += (_, _) => HuyTaiHienTai();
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
                    System.Windows.MessageBox.Show("Không tải được danh sách mượn trả:\n" + ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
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
                    System.Windows.MessageBox.Show("Không tải được thống kê:\n" + ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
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

        private void DgPerson_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            ChonNhieuDongHelper.XuLyShiftClickDong<MuonTraItem>(
                dgPerson, e, ref _viTriMocChon,
                item => item.IsSelected,
                (item, v) => item.IsSelected = v,
                CapNhatChonTatCa);
        }

        private void CapNhatChonTatCa()
        {
            ChonNhieuDongHelper.CapNhatCheckBoxTatCa(
                _chkTatCa!,
                dgPerson.ItemsSource as IEnumerable<MuonTraItem>,
                item => item.IsSelected);
        }

        private async void DgPerson_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            DependencyObject? d = e.OriginalSource as DependencyObject;
            while (d != null && !(d is DataGridRow))
            {
                if (d is System.Windows.Controls.Primitives.ButtonBase) return;
                d = VisualTreeHelper.GetParent(d);
            }

            if (d is DataGridRow row && row.Item is MuonTraItem item)
            {
                try
                {
                    await MoPhieuTraAsync(item);
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show("Lỗi mở phiếu trả:\n" + ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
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
                System.Windows.MessageBox.Show("Hồ sơ này đã trả và lưu trong kho rồi.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var phieu = new PhieuTra();
            phieu.DatHoSoTra(dsId);

            var win = new System.Windows.Window
            {
                Title = "Phiếu trả hồ sơ",
                Content = phieu,
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize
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

            bool daLuu = false;
            phieu.DongPhieu += luu => { daLuu = luu; win.Close(); };
            win.ShowDialog();

            if (daLuu) await NapDuLieuAsync();
        }

        #endregion
    }
}