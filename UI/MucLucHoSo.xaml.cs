using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

using Button = System.Windows.Controls.Button;
using MessageBox = System.Windows.MessageBox;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Brush = System.Windows.Media.Brush;

namespace UI
{

    public partial class MucLucHoSo : System.Windows.Controls.UserControl, IRecordTab
    {
        #region Hằng số và trường dữ liệu

        private const int KichThuocTrang = 20;
        private const int SoNutTrangToiDa = 7;

        private static readonly Brush ActivePageBrush = TaoBrushCoDinh("#1D4ED8");

        private readonly HoSoChiTietService _chiTietService = new HoSoChiTietService();
        private readonly HoSoFileService _fileService = new HoSoFileService();
        private CancellationTokenSource? _loadCts;
        private int _idHoSo;
        private List<HoSoChiTietItem> _trangHienTai = new List<HoSoChiTietItem>();
        private int _tongVanBan;
        private int _tongCoFile;
        private int _trang = 1;
        private bool _dangXuLy;

        private static Brush TaoBrushCoDinh(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            b.Freeze();
            return b;
        }

        public bool HasChanges => false;

        private int TongTrang
        {
            get { return Math.Max(1, (int)Math.Ceiling(_tongVanBan / (double)KichThuocTrang)); }
        }

        #endregion

        #region Khởi tạo & Nạp dữ liệu

        public MucLucHoSo()
        {
            InitializeComponent();
            txtPageNumber.KeyDown += TxtPageNumber_KeyDown;
            Unloaded += (_, _) => HuyTaiHienTai();
            CapNhatGiaoDienTrang();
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

        public async Task LoadAsync(int idHoSo)
        {
            if (_idHoSo != idHoSo)
                _trang = 1;
            _idHoSo = idHoSo;
            await TaiTrangAsync(_trang);
        }

        private async Task TaiTrangAsync(int trang)
        {
            HuyTaiHienTai();

            if (_idHoSo <= 0)
            {
                _trangHienTai = new List<HoSoChiTietItem>();
                _tongVanBan = 0;
                _tongCoFile = 0;
                _trang = 1;
                CapNhatGiaoDienTrang();
                return;
            }

            _trang = Math.Max(1, trang);

            using var cts = new CancellationTokenSource();
            _loadCts = cts;
            CancellationToken ct = cts.Token;

            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                var kq = await _chiTietService.DanhSachPhanTrangAsync(_idHoSo, _trang, KichThuocTrang, ct);
                if (ct.IsCancellationRequested) return;

                _tongVanBan = kq.TongVanBan;
                _tongCoFile = kq.TongCoFile;

                if (_trang > TongTrang)
                {
                    _trang = TongTrang;
                    kq = await _chiTietService.DanhSachPhanTrangAsync(_idHoSo, _trang, KichThuocTrang, ct);
                    if (ct.IsCancellationRequested) return;
                }

                _trangHienTai = kq.DanhSach;
                CapNhatGiaoDienTrang();
            }
            catch (Exception ex) when (DichVuCoSo.LaLoiHuy(ex, ct))
            {
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không tải được mục lục của hồ sơ.\n\n" + ex.Message, "Lỗi",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (ReferenceEquals(_loadCts, cts) || _loadCts == null)
                {
                    if (ReferenceEquals(_loadCts, cts)) _loadCts = null;
                    Mouse.OverrideCursor = null;
                }
            }
        }

        #endregion

        #region Phân trang

        private void CapNhatGiaoDienTrang()
        {
            _trang = Math.Min(Math.Max(1, _trang), TongTrang);

            dgPerson.ItemsSource = _trangHienTai;
            tbTotalDocuments.Text = _tongVanBan.ToString();
            tbTotalFiles.Text = _tongCoFile.ToString();
            tbTotalPages.Text = "/ " + TongTrang;
            txtPageNumber.Text = _trang.ToString();
            VeNutTrang();
        }

        private async void HienTrang(int trang)
        {
            int dich = Math.Min(Math.Max(1, trang), TongTrang);
            if (dich == _trang && _idHoSo > 0 && _trangHienTai.Count > 0)
            {
                txtPageNumber.Text = _trang.ToString();
                return;
            }
            await TaiTrangAsync(dich);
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
                    nut.Foreground = ActivePageBrush;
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

        #region Thêm / Sửa / Xóa mục lục

        private async void OpenNhapTL__Click(object sender, RoutedEventArgs e)
        {
            await MoFormAsync(null);
        }

        private async void BtnSua_Click(object sender, RoutedEventArgs e)
        {
            var x = ((FrameworkElement)sender).DataContext as HoSoChiTietItem;
            if (x != null) await MoFormAsync(x.Id);
        }

        private async void BtnXoa_Click(object sender, RoutedEventArgs e)
        {
            var x = ((FrameworkElement)sender).DataContext as HoSoChiTietItem;
            if (x == null) return;

            var hoi = MessageBox.Show("Xóa văn bản \"" + (x.TenVanBan ?? "") + "\" khỏi mục lục?", "Xác nhận xóa",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (hoi != MessageBoxResult.Yes) return;

            try
            {
                await new HoSoChiTietService().XoaAsync(x.Id, _idHoSo);
                await LoadAsync(_idHoSo);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không xóa được văn bản.\n\n" + ex.Message, "Lỗi",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task MoFormAsync(int? idSua)
        {
            var form = new NhapVanBanHoSo
            {
                IdHoSo = _idHoSo,
                IdChiTietCanSua = idSua
            };

            var dlg = new System.Windows.Window
            {
                Title = idSua.HasValue ? "Sửa mục lục chi tiết" : "Thêm mục lục chi tiết",
                Content = form,
                Owner = System.Windows.Window.GetWindow(this),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = 1200,
                Height = 800,
                MinWidth = 900,
                MinHeight = 600,
                ShowInTaskbar = false
            };

            form.DongYeuCau += (s, ev) => dlg.Close();

            dlg.ShowDialog();

            if (form.HasChanges)
                await LoadAsync(_idHoSo);
        }

        private void BtnXemFile_Click(object sender, RoutedEventArgs e)
        {
            var x = ((FrameworkElement)sender).DataContext as HoSoChiTietItem;
            if (x == null || !x.CoFile) return;

            HoSoFileService.MoAnToan(x.FileLocation);
        }

        private async void BtnThemHoacDoiFile_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;

            var x = ((FrameworkElement)sender).DataContext as HoSoChiTietItem;
            if (x == null || x.Id <= 0) return;

            if (x.CoFile && !ThongBao.XacNhan(
                "Văn bản này đã đính kèm file \"" + x.TenFileHienThi + "\".\nBạn có muốn chọn file PDF mới để thay thế không?",  "Thay file pdf",
                macDinh: MessageBoxResult.No,
                chu: System.Windows.Window.GetWindow(this)))
            {
                return;
            }

            string? duongDan = HoSoFileService.ChonTepPdf("Chọn file PDF (scan) đính kèm tài liệu");
            if (string.IsNullOrWhiteSpace(duongDan)) return;

            _dangXuLy = true;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                bool daCoFile = x.CoFile;
                var kqDem = await Task.Run(() => AutoSign.DemTrangPdfHelper.DemMotFilePdf(duongDan));
                FileDinhKem file = await _fileService.ThemPdfKemKhoGiayAsync(
                    x.Id, _idHoSo, duongDan, kqDem.ThanhCong ? kqDem : null, PhienDangNhap.IdUser);
                x.CapNhatFileDinhKem(file);
                if (!daCoFile) _tongCoFile++;

                dgPerson.Items.Refresh();
                tbTotalFiles.Text = _tongCoFile.ToString();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không đính kèm được file PDF.", ex, System.Windows.Window.GetWindow(this)); 
            }
            finally
            {
                Mouse.OverrideCursor = null;
                _dangXuLy = false;
            }
        }

        private async void BtnGoFile_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;

            var x = ((FrameworkElement)sender).DataContext as HoSoChiTietItem;
            if (x == null || !x.IdFile.HasValue) return;

            if (!ThongBao.XacNhan(
                "Gỡ file PDF \"" + x.TenFileHienThi + "\" khỏi văn bản này?",
                "Xác nhận gỡ file",
                macDinh: MessageBoxResult.No,
                chu: System.Windows.Window.GetWindow(this)))
            {
                return;
            }

            _dangXuLy = true;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                await _fileService.XoaAsync(x.IdFile.Value, PhienDangNhap.IdUser);
                x.CapNhatFileDinhKem(null);
                _tongCoFile = Math.Max(0, _tongCoFile - 1);
                dgPerson.Items.Refresh();
                tbTotalFiles.Text = _tongCoFile.ToString();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không gỡ được file PDF.", ex, System.Windows.Window.GetWindow(this)); 
            }
            finally
            {
                Mouse.OverrideCursor = null;
                _dangXuLy = false;
            }
        }

        #endregion
    }
}