using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

using Button = System.Windows.Controls.Button;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace UI
{
    public partial class DanhMucBanDo : System.Windows.Controls.UserControl, IRecordTab
    {
        private const int KichThuocTrang = 20;
        private const int SoNutTrangToiDa = 7;

        private readonly HoSoFileService _fileService = new HoSoFileService();
        private HoSoBanDoService _service;
        private int _idHoSoBD;
        private List<ToBanDoRow> _tatCa = new List<ToBanDoRow>();
        private int _trang = 1;
        private bool _dangXuLyFile;

        public int? IdUser { get; set; }

        public bool HasChanges { get; private set; }

        private int TongTrang
        {
            get { return Math.Max(1, (int)Math.Ceiling(_tatCa.Count / (double)KichThuocTrang)); }
        }

        public DanhMucBanDo()
        {
            InitializeComponent();
            txtPageNumber.KeyDown += TxtPageNumber_KeyDown;
            HienTrang(1);
        }

        #region Nạp dữ liệu

        public async Task LoadAsync(int idHoSoBD)
        {
            _idHoSoBD = idHoSoBD;

            if (idHoSoBD <= 0)
            {
                _tatCa = new List<ToBanDoRow>();
                HienTongHop(new ToBanDoTongHop());
                HienTrang(1);
                return;
            }

            try
            {
                _service = new HoSoBanDoService();
                await TaiDanhSachAsync();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được danh mục bản đồ.", ex);
            }
        }

        private async Task TaiDanhSachAsync()
        {
            DanhMucBanDoDuLieu kq = await _service.DanhMucAsync(_idHoSoBD);
            _tatCa = kq.DanhSach;
            HienTongHop(kq.TongHop);
            HienTrang(_trang);
        }

        private void HienTongHop(ToBanDoTongHop t)
        {
            txtTongSoThua.Text = "Tổng số thửa: " + So(t.TongThua);
            txtTongToBanDo.Text = So(t.TongTo);
            txtTongTyLe500.Text = So(t.TyLe500);
            txtTongTyLe1000.Text = So(t.TyLe1000);
            txtTongTyLe2000.Text = So(t.TyLe2000);
            txtTongTyLe5000.Text = So(t.TyLe5000);
            txtTongTyLe10000.Text = So(t.TyLe10000);
        }

        private static string So(int n)
        {
            return n.ToString("N0", CauHinh.ViVN);
        }

        #endregion

        #region Thêm / sửa / xóa (giống mục lục hồ sơ: mở form riêng)

        private async void BtnThem_Click(object sender, RoutedEventArgs e)
        {
            await MoFormAsync(null);
        }

        private async void BtnSua_Click(object sender, RoutedEventArgs e)
        {
            var row = ((FrameworkElement)sender).DataContext as ToBanDoRow;
            if (row != null) await MoFormAsync(row);
        }

        private async void BtnXoa_Click(object sender, RoutedEventArgs e)
        {
            var row = ((FrameworkElement)sender).DataContext as ToBanDoRow;
            if (row == null || _service == null) return;
            if (!ThongBao.XacNhan("Xóa tờ số " + row.ToSo + " khỏi danh mục?", "Xác nhận xóa")) return;

            try
            {
                await _service.XoaToAsync(row.Id);
                HasChanges = true;
                await TaiDanhSachAsync();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không xóa được tờ bản đồ.", ex);
            }
        }

        private void BtnXemFileDgn_Click(object sender, RoutedEventArgs e)
        {
            var row = ((FrameworkElement)sender).DataContext as ToBanDoRow;
            if (row == null || !row.CoFile) return;
            HoSoFileService.MoAnToan(row.FileLocation);
        }

        private async void BtnThemHoacDoiFileDgn_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLyFile) return;
            var row = ((FrameworkElement)sender).DataContext as ToBanDoRow;
            if (row == null || row.Id <= 0) return;

            if (row.CoFile && !ThongBao.XacNhan(
                "Tờ số " + row.ToSo + " đã đính kèm file \"" + row.TenFileHienThi + "\".\nBạn có muốn chọn file DGN mới để thay thế không?",
                "Thay file DGN"))
            {
                return;
            }

            string duongDan = HoSoFileService.ChonTepDgn();
            if (string.IsNullOrWhiteSpace(duongDan)) return;

            _dangXuLyFile = true;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                FileDinhKem file = await _fileService.ThemDgnAsync(row.Id, _idHoSoBD, duongDan, IdUser ?? PhienDangNhap.IdUser);
                row.CapNhatFileDinhKem(file);
                HasChanges = true;
                dgPerson.Items.Refresh();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không đính kèm được file DGN.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                _dangXuLyFile = false;
            }
        }

        private async void BtnGoFileDgn_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLyFile) return;
            var row = ((FrameworkElement)sender).DataContext as ToBanDoRow;
            if (row == null || !row.IdFile.HasValue) return;

            if (!ThongBao.XacNhan("Gỡ file DGN \"" + row.TenFileHienThi + "\" khỏi tờ số " + row.ToSo + "?", "Xác nhận gỡ file"))
                return;

            _dangXuLyFile = true;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                await _fileService.XoaFileBanDoAsync(row.IdFile.Value, IdUser ?? PhienDangNhap.IdUser);
                row.CapNhatFileDinhKem(null);
                HasChanges = true;
                dgPerson.Items.Refresh();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không gỡ được file DGN.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                _dangXuLyFile = false;
            }
        }

        private async Task MoFormAsync(ToBanDoRow row)
        {
            if (_service == null || _idHoSoBD <= 0)
            {
                ThongBao.CanhBao("Chưa mở hồ sơ bản đồ nào.");
                return;
            }

            var form = new NhapToBanDo
            {
                Service = _service,
                IdHoSoBD = _idHoSoBD,
                IdUser = IdUser,
                RowSua = row
            };

            var dlg = new System.Windows.Window
            {
                Title = row != null ? "Sửa mục lục chi tiết" : "Nhập mục lục chi tiết",
                Content = form,
                Owner = System.Windows.Window.GetWindow(this),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = 1150,
                Height = 640,
                MinWidth = 950,
                MinHeight = 560,
                ShowInTaskbar = false
            };

            form.DongYeuCau += (s, ev) => dlg.Close();
            dlg.ShowDialog();

            if (form.DaThayDoi)
            {
                HasChanges = true;
                try { await TaiDanhSachAsync(); }
                catch (Exception ex) { ThongBao.BaoLoi("Không tải được danh mục tờ bản đồ.", ex); }
            }
        }

        #endregion

        #region Phân trang

        private void HienTrang(int trang)
        {
            _trang = Math.Min(Math.Max(1, trang), TongTrang);

            dgPerson.ItemsSource = _tatCa.Skip((_trang - 1) * KichThuocTrang).Take(KichThuocTrang).ToList();
            tbTotalPages.Text = "/ " + TongTrang;
            txtPageNumber.Text = _trang.ToString();
            VeNutTrang();
        }

        private void VeNutTrang()
        {
            PageButtonsPanel.Children.Clear();
            if (TongTrang <= 1) return;

            int dau = Math.Max(1, _trang - SoNutTrangToiDa / 2);
            int cuoi = Math.Min(TongTrang, dau + SoNutTrangToiDa - 1);
            dau = Math.Max(1, cuoi - SoNutTrangToiDa + 1);

            var kieu = TryFindResource("CustomFlatButton") as Style;
            for (int p = dau; p <= cuoi; p++)
            {
                int soTrang = p;
                var nut = new Button
                {
                    Content = p.ToString(),
                    Width = 32,
                    Height = 25,
                    Margin = new Thickness(0, 0, 4, 0),
                    Padding = new Thickness(0),
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                if (kieu != null) nut.Style = kieu;
                if (p == _trang)
                {
                    nut.FontWeight = FontWeights.Bold;
                    nut.Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#1D4ED8");
                }
                nut.Click += (s, e) => HienTrang(soTrang);
                PageButtonsPanel.Children.Add(nut);
            }
        }

        private void TxtPageNumber_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            int p;
            if (int.TryParse(txtPageNumber.Text.Trim(), out p)) HienTrang(p);
            else txtPageNumber.Text = _trang.ToString();
        }

        #endregion
    }
}