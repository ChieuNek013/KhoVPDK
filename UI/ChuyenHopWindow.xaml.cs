#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WpfCursors = System.Windows.Input.Cursors;

namespace UI
{
    public partial class ChuyenHopWindow : Window
    {
        #region Lớp hiển thị nội bộ

        private sealed class HopChuyenViewItem
        {
            public int IdHop { get; set; }
            public int IdNganHienTai { get; set; }
            public int IdKeHienTai { get; set; }
            public int IdKhoHienTai { get; set; }
            public string MaHop { get; set; } = string.Empty;
            public string MoTa { get; set; } = string.Empty;
            public string ViTriHienTai { get; set; } = string.Empty;
        }

        private sealed class KhoChonItem
        {
            public KhoSoDoItem Kho { get; }
            public string HienThi => string.IsNullOrWhiteSpace(Kho.TenDonVi)
                ? $"{Kho.TenKho} ({Kho.SoKe} kệ · {Kho.PhanTramSuDung}%)" : $"{Kho.TenKho} — {Kho.TenDonVi} ({Kho.PhanTramSuDung}%)";

            public KhoChonItem(KhoSoDoItem kho) => Kho = kho;
        }

        private sealed class KeChonItem
        {
            public KeSoDoItem Ke { get; }
            public string HienThi => $"{Ke.TenKe} ({Ke.SoNgan} ngăn · {Ke.SoHop} hộp · {Ke.TrangThai})";

            public KeChonItem(KeSoDoItem ke) => Ke = ke;
        }

        private sealed class NganChonItem
        {
            public NganSoDoItem Ngan { get; }
            public string HienThi => $"{Ngan.TenNgan} ({Ngan.SoHop}/{Ngan.SucChuaToiDa} hộp · {Ngan.TrangThai})";

            public NganChonItem(NganSoDoItem ngan) => Ngan = ngan;
        }

        #endregion

        #region Trường dữ liệu

        private readonly SoDoKhoService _service;
        private readonly List<HopChuyenViewItem> _dsHop;
        private List<DonViItem> _dsChiNhanh = new List<DonViItem>();
        private bool _dangTai;
        private int _loadToken;

        public int? IdKhoDich { get; private set; }
        public int? IdKeDich { get; private set; }
        public int? IdNganDich { get; private set; }

        #endregion

        #region Khởi tạo & Nạp dữ liệu ban đầu

        public ChuyenHopWindow(SoDoKhoService service, IEnumerable<BangHopItem> dsHopCanChuyen)
        {
            InitializeComponent();
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _dsHop = (dsHopCanChuyen ?? Enumerable.Empty<BangHopItem>())
                .Select(x => new HopChuyenViewItem
                {
                    IdHop = x.IdHop,
                    IdNganHienTai = x.IdNgan,
                    IdKeHienTai = x.IdKe,
                    IdKhoHienTai = x.IdKho,
                    MaHop = string.IsNullOrWhiteSpace(x.MaHop) ? $"Hộp #{x.IdHop}" : x.MaHop,
                    MoTa = string.IsNullOrWhiteSpace(x.TenHop) ? "Hộp lưu trữ" : x.TenHop,
                    ViTriHienTai = x.ViTri
                })
                .ToList();

            tbSoLuongHop.Text = _dsHop.Count == 1
                ? "1 hộp được chọn để chuyển"
                : $"{_dsHop.Count} hộp được chọn để chuyển";
            lbHopChuyen.ItemsSource = _dsHop;
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: true, oDauTien: cboChiNhanh, nutLuu: btnXacNhan);
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await KhoiTaoDuLieuAsync();
        }

        private async Task KhoiTaoDuLieuAsync()
        {
            SetLoading(true);
            try
            {
                var tDonVi = _service.LayDonViAsync();
                var tKho = _service.LayDanhSachKhoAsync(null, null, null);
                await Task.WhenAll(tDonVi, tKho);

                _dsChiNhanh = new List<DonViItem>
                {
                    new DonViItem { Id = string.Empty, Ten = "-- Tất cả chi nhánh --" }
                };
                _dsChiNhanh.AddRange(await tDonVi);
                cboChiNhanh.ItemsSource = _dsChiNhanh;

                int idKhoMacDinh = _dsHop.FirstOrDefault()?.IdKhoHienTai ?? 0;
                string? idDonViMacDinh = (await tKho)
                    .FirstOrDefault(k => k.IdKho == idKhoMacDinh)?.IdDonVi;

                int idx = string.IsNullOrWhiteSpace(idDonViMacDinh)
                    ? 0
                    : _dsChiNhanh.FindIndex(x => string.Equals(x.Id, idDonViMacDinh, StringComparison.OrdinalIgnoreCase));

                cboChiNhanh.SelectedIndex = idx >= 0 ? idx : 0;
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được danh sách chi nhánh", ex, this);
            }
            finally
            {
                SetLoading(false);
            }
        }

        #endregion

        #region Điều hướng Chi nhánh -> Kho -> Kệ -> Ngăn

        private async void CboChiNhanh_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            await NapKhoDichAsync();
        }

        private async Task NapKhoDichAsync()
        {
            int token = ++_loadToken;
            string? idDonVi = (cboChiNhanh.SelectedItem as DonViItem)?.Id;
            if (string.IsNullOrWhiteSpace(idDonVi)) idDonVi = null;

            SetLoading(true);
            try
            {
                var dsKho = await _service.LayDanhSachKhoAsync(idDonVi, null, null);
                if (token != _loadToken) return;

                var items = dsKho.Select(x => new KhoChonItem(x)).ToList();
                cboKho.ItemsSource = items;

                if (items.Count == 0)
                {
                    cboKe.ItemsSource = null;
                    cboNgan.ItemsSource = null;
                    CapNhatThongTinNgan();
                    return;
                }

                int idKhoMacDinh = _dsHop.FirstOrDefault()?.IdKhoHienTai ?? 0;
                int idx = items.FindIndex(x => x.Kho.IdKho == idKhoMacDinh);
                cboKho.SelectedIndex = idx >= 0 ? idx : 0;
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được danh sách kho đích", ex, this);
            }
            finally
            {
                SetLoading(false);
            }
        }

        private async void CboKho_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cboKho.SelectedItem is not KhoChonItem khoItem)
            {
                cboKe.ItemsSource = null;
                cboNgan.ItemsSource = null;
                CapNhatThongTinNgan();
                return;
            }

            int token = ++_loadToken;
            SetLoading(true);
            try
            {
                var dsKe = await _service.LayDanhSachKeAsync(khoItem.Kho.IdKho, null, null);
                if (token != _loadToken) return;

                var items = dsKe.Select(x => new KeChonItem(x)).ToList();
                cboKe.ItemsSource = items;

                if (items.Count == 0)
                {
                    cboNgan.ItemsSource = null;
                    CapNhatThongTinNgan();
                    return;
                }

                int idKeMacDinh = _dsHop.FirstOrDefault()?.IdKeHienTai ?? 0;
                int idx = items.FindIndex(x => x.Ke.IdKe == idKeMacDinh);
                cboKe.SelectedIndex = idx >= 0 ? idx : 0;
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được danh sách kệ đích", ex, this);
            }
            finally
            {
                SetLoading(false);
            }
        }

        private async void CboKe_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cboKe.SelectedItem is not KeChonItem keItem)
            {
                cboNgan.ItemsSource = null;
                CapNhatThongTinNgan();
                return;
            }

            int token = ++_loadToken;
            SetLoading(true);
            try
            {
                var dsNgan = await _service.LayDanhSachNganAsync(keItem.Ke.IdKe, null, null);
                if (token != _loadToken) return;

                var items = dsNgan.Select(x => new NganChonItem(x)).ToList();
                cboNgan.ItemsSource = items;

                if (items.Count == 0)
                {
                    CapNhatThongTinNgan();
                    return;
                }

                int idNganMacDinh = _dsHop.FirstOrDefault()?.IdNganHienTai ?? 0;
                int idxKhac = items.FindIndex(x => x.Ngan.IdNgan != idNganMacDinh && x.Ngan.SoHop < x.Ngan.SucChuaToiDa);
                if (idxKhac < 0) idxKhac = items.FindIndex(x => x.Ngan.IdNgan != idNganMacDinh);
                cboNgan.SelectedIndex = idxKhac >= 0 ? idxKhac : 0;
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được danh sách ngăn đích", ex, this);
            }
            finally
            {
                SetLoading(false);
            }
        }

        private void CboNgan_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            CapNhatThongTinNgan();
        }

        #endregion

        #region Kiểm tra sức chứa & Xác nhận chuyển

        private void CapNhatThongTinNgan()
        {
            if (cboNgan.SelectedItem is not NganChonItem nganItem)
            {
                tbSucChuaChiTiet.Text = "Chưa chọn ngăn";
                pbSucChuaNgan.Value = 0;
                pbSucChuaNgan.Foreground = LayBrush("PrimaryBlue");
                tbCanhBaoNgan.Visibility = Visibility.Collapsed;
                btnXacNhan.IsEnabled = false;
                return;
            }

            NganSoDoItem ngan = nganItem.Ngan;
            int soHopChuyenMoi = _dsHop.Count(x => x.IdNganHienTai != ngan.IdNgan);
            int tongSauChuyen = ngan.SoHop + soHopChuyenMoi;
            int sucChua = Math.Max(1, ngan.SucChuaToiDa);
            int pct = Math.Min(100, (int)Math.Round(tongSauChuyen * 100.0 / sucChua));

            tbSucChuaChiTiet.Text = soHopChuyenMoi > 0
                ? $"{tongSauChuyen} / {ngan.SucChuaToiDa} hộp ({pct}%)"
                : $"{ngan.SoHop} / {ngan.SucChuaToiDa} hộp";
            pbSucChuaNgan.Value = pct;

            if (soHopChuyenMoi == 0)
            {
                pbSucChuaNgan.Foreground = LayBrush("WarnBrush");
                tbCanhBaoNgan.Text = "Tất cả hộp đã chọn hiện đang nằm trong ngăn này. Vui lòng chọn ngăn khác.";
                tbCanhBaoNgan.Foreground = LayBrush("WarnBrush");
                tbCanhBaoNgan.Visibility = Visibility.Visible;
                btnXacNhan.IsEnabled = false;
                return;
            }

            btnXacNhan.IsEnabled = !_dangTai;

            if (tongSauChuyen > ngan.SucChuaToiDa)
            {
                pbSucChuaNgan.Foreground = LayBrush("DangerBrush");
                tbCanhBaoNgan.Text = $"Cảnh báo: Ngăn đích sẽ vượt sức chứa tối đa ({tongSauChuyen}/{ngan.SucChuaToiDa} hộp).";
                tbCanhBaoNgan.Foreground = LayBrush("DangerBrush");
                tbCanhBaoNgan.Visibility = Visibility.Visible;
            }
            else if (tongSauChuyen * 100 >= sucChua * 65)
            {
                pbSucChuaNgan.Foreground = LayBrush("WarnBrush");
                tbCanhBaoNgan.Visibility = Visibility.Collapsed;
            }
            else
            {
                pbSucChuaNgan.Foreground = LayBrush("OkBrush");
                tbCanhBaoNgan.Visibility = Visibility.Collapsed;
            }
        }

        private async void BtnXacNhan_Click(object sender, RoutedEventArgs e)
        {
            if (cboKho.SelectedItem is not KhoChonItem khoItem ||
                cboKe.SelectedItem is not KeChonItem keItem ||
                cboNgan.SelectedItem is not NganChonItem nganItem)
            {
                ThongBao.CanhBao("Vui lòng chọn đầy đủ chi nhánh, kho, kệ và ngăn đích.", "Thông báo", this);
                return;
            }

            NganSoDoItem nganDich = nganItem.Ngan;
            List<int> idsCanChuyen = _dsHop
                .Where(x => x.IdNganHienTai != nganDich.IdNgan)
                .Select(x => x.IdHop)
                .ToList();

            if (idsCanChuyen.Count == 0)
            {
                ThongBao.CanhBao("Các hộp được chọn đã ở trong ngăn đích này.", "Thông báo", this);
                return;
            }

            int tongSauChuyen = nganDich.SoHop + idsCanChuyen.Count;
            if (tongSauChuyen > nganDich.SucChuaToiDa)
            {
                bool tiepTuc = ThongBao.XacNhan(
                    $"Ngăn \"{nganDich.TenNgan}\" hiện có {nganDich.SoHop}/{nganDich.SucChuaToiDa} hộp. " +
                    $"Sau khi chuyển thêm {idsCanChuyen.Count} hộp sẽ thành {tongSauChuyen}/{nganDich.SucChuaToiDa} hộp.\n\nBạn vẫn muốn chuyển?", "Xác nhận vượt sức chứa", MessageBoxImage.Warning, this);
                if (!tiepTuc) return;
            }

            SetLoading(true);
            try
            {
                string? idDonViDich = (cboChiNhanh.SelectedItem as DonViItem)?.Id;
                if (string.IsNullOrWhiteSpace(idDonViDich))
                    idDonViDich = khoItem.Kho.IdDonVi;

                await _service.ChuyenHopAsync(idsCanChuyen, nganDich.IdNgan, idDonViDich);  
                IdKhoDich = khoItem.Kho.IdKho;
                IdKeDich = keItem.Ke.IdKe;
                IdNganDich = nganDich.IdNgan;
                DialogResult = true;
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không chuyển được hộp", ex, this);
            }
            finally
            {
                SetLoading(false);
            }
        }

        #endregion

        #region Giao diện

        private SolidColorBrush LayBrush(string key) => (SolidColorBrush)FindResource(key);

        private void SetLoading(bool isLoading)
        {
            _dangTai = isLoading;
            loadingOverlay.Visibility = isLoading ? Visibility.Visible : Visibility.Collapsed;
            btnXacNhan.IsEnabled = !isLoading && cboNgan.SelectedItem is NganChonItem n && _dsHop.Any(x => x.IdNganHienTai != n.Ngan.IdNgan);   
            Mouse.OverrideCursor = isLoading ? WpfCursors.Wait : null;
        }

        #endregion
    }
}
