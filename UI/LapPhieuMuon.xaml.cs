using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Data.SqlClient;

namespace UI
{
    public partial class LapPhieuMuon : System.Windows.Controls.UserControl
    {
        #region Trường dữ liệu

        private List<PhieuMuonItem> _dsHoSo = new List<PhieuMuonItem>();
        private System.Windows.Controls.CheckBox? _chkTatCa;
        private int _viTriMocChon = -1;
        private bool _dangLuu;

        private static readonly HashSet<string> CotNhomPhai = new HashSet<string>
        {
            "Kho", "Ngăn", "Kệ", "Ghi Chú", "Thao tác"
        };

        private static readonly HashSet<string> CotToiGian = new HashSet<string>
        {
            "Thao tác", "STT", "Mã hồ sơ", "Số hồ sơ", "Tên hồ sơ", "Kho", "Ngăn", "Kệ"
        };

        private readonly Dictionary<string, System.Windows.Controls.CheckBox> _chkCotTheoTen = new Dictionary<string, System.Windows.Controls.CheckBox>();
        private bool _dangDongBoChonCot;

        #endregion

        #region Khởi tạo & Thông báo

        public LapPhieuMuon()
        {
            InitializeComponent();
            dpNgayMuon.SelectedDate = DateTime.Today;
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: true, oDauTien: txtNguoiMuon, nutLuu: btnLuuPhieu);
            Loaded += (_, _) =>
            {
                KhoiTaoMenuChonCot();
                ApDungXuongDong();
                CapNhatSoHoSoChon();
            };
        }

        private void ThongBao(string noiDung)
        {
            UI.ThongBao.ThongTin(noiDung, "Thông báo", Window.GetWindow(this));
        }

        private void CanhBao(string noiDung)
        {
            UI.ThongBao.CanhBao(noiDung, "Thông báo", Window.GetWindow(this));
        }

        private void BaoLoi(string noiDung)
        {
            UI.ThongBao.BaoLoi(noiDung, "Lỗi", Window.GetWindow(this));
        }

        #endregion

        #region Nạp danh sách hồ sơ

        public void LoadSelectedHoSo(List<TraCuuMuonTra.HoSo> selectedItems)
        {
            _dsHoSo = new List<PhieuMuonItem>();
            int stt = 1;

            if (selectedItems == null)
            {
                HienThiLuoi();
                return;
            }

            foreach (TraCuuMuonTra.HoSo hs in selectedItems)
            {
                if (hs == null)
                    continue;

                PhieuMuonItem item = new PhieuMuonItem();

                item.Stt = stt;
                item.MaHoSo = hs.MaHoSo ?? string.Empty;
                item.SoHoSo = hs.SoHoSo ?? string.Empty;
                item.TenHoSo = hs.TenHoSo ?? string.Empty;
                item.LoaiHoSo = hs.LoaiHoSo ?? string.Empty;
                item.NhomHoSo = hs.NhomHoSo ?? string.Empty;
                item.Kho = hs.Kho ?? string.Empty;
                item.Ngan = hs.Ngan ?? string.Empty;
                item.Ke = hs.Ke ?? string.Empty;
                item.GhiChu = hs.GhiChu ?? string.Empty;
                item.IsSelected = true;

                _dsHoSo.Add(item);
                stt++;
            }

            HienThiLuoi();
        }

        private void HienThiLuoi()
        {
            _viTriMocChon = -1;
            dgPerson.ItemsSource = null;
            dgPerson.ItemsSource = _dsHoSo;
            CapNhatChonTatCa();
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
            foreach (PhieuMuonItem item in _dsHoSo) item.IsSelected = value;
            _viTriMocChon = -1;
            CapNhatChonTatCa();
        }

        private void CheckBox_Click(object sender, RoutedEventArgs e)
        {
            ChonNhieuDongHelper.XuLyCheckBoxClick<PhieuMuonItem>(
                dgPerson, sender, ref _viTriMocChon,
                (item, v) => item.IsSelected = v,
                CapNhatChonTatCa);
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

            ChonNhieuDongHelper.XuLyShiftClickDong<PhieuMuonItem>(
                dgPerson, e, ref _viTriMocChon,
                item => item.IsSelected,
                (item, v) => item.IsSelected = v,
                CapNhatChonTatCa);
        }

        private static DependencyObject? LayCha(DependencyObject d)
        {
            if (d is Visual || d is System.Windows.Media.Media3D.Visual3D)
                return VisualTreeHelper.GetParent(d);
            return LogicalTreeHelper.GetParent(d);
        }

        private void CapNhatChonTatCa()
        {
            ChonNhieuDongHelper.CapNhatCheckBoxTatCa(_chkTatCa!, _dsHoSo, item => item.IsSelected);
            CapNhatSoHoSoChon();
        }

        private void CapNhatSoHoSoChon()
        {
            if (tbSoHoSoChon == null) return;
            int daChon = 0;
            foreach (var item in _dsHoSo)
            {
                if (item.IsSelected) daChon++;
            }
            tbSoHoSoChon.Text = $"Đã chọn {daChon} / {_dsHoSo.Count} hồ sơ";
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

        #endregion

        #region Thao tác & Sự kiện giao diện

        private void BtnXem_Click(object sender, RoutedEventArgs e)
        {
            System.Windows.Controls.Button? nut =
                sender as System.Windows.Controls.Button;

            if (nut == null || nut.Tag == null)
                return;

            ThongBao("Xem chi tiết hồ sơ: " + nut.Tag.ToString());
        }

        private void BtnXoaLapPhieu_Click(object sender, RoutedEventArgs e)
        {
            System.Windows.Controls.Button? nut =
                sender as System.Windows.Controls.Button;

            if (nut == null || nut.Tag == null)
                return;

            string maHoSo = nut.Tag.ToString() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(maHoSo))
                return;

            if (!UI.ThongBao.XacNhan("Bạn có chắc muốn xoá hồ sơ " + maHoSo + " khỏi phiếu mượn?", "Xác nhận xoá", MessageBoxImage.Question, Window.GetWindow(this)))
                return;

            PhieuMuonItem? canXoa =
                _dsHoSo.Find(x => x.MaHoSo == maHoSo);

            if (canXoa != null)
            {
                _dsHoSo.Remove(canXoa);
            }

            int stt = 1;

            foreach (PhieuMuonItem item in _dsHoSo)
            {
                item.Stt = stt;
                stt++;
            }

            HienThiLuoi();
        }

        private void BtnHuyBo_Click(object sender, RoutedEventArgs e)
        {
            ThongBao("Đã hủy bỏ thao tác!");
        }

        #endregion

        #region Lưu phiếu mượn

        private async void BtnLuuPhieu_Click(object sender, RoutedEventArgs e)
        {
            if (_dangLuu)
                return;

            if (!KiemTraDuLieu())
                return;

            List<string> dsMaHoSo = LayMaHoSoDaChon();

            if (dsMaHoSo.Count == 0)
            {
                CanhBao("Chưa có hồ sơ nào được chọn để mượn!");
                return;
            }

            ThongTinPhieuMuon phieu = TaoPhieuTuForm();

            var btn = sender as System.Windows.Controls.Button;
            _dangLuu = true;
            if (btn != null) btn.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;

            try
            {
                await MuonTraDAL.LuuPhieuAsync(phieu, dsMaHoSo);

                ThongBao("Đã lưu phiếu mượn thành công!");

                LamMoiForm();
            }
            catch (InvalidOperationException ex)
            {
                CanhBao(ex.Message);
            }
            catch (SqlException ex) when (ex.Number == 50000)
            {
                CanhBao(ex.Message);
            }
            catch (Exception ex)
            {
                AppLogger.LogError("Lỗi không lưu phiếu mượn được", ex);
                BaoLoi("Lỗi không lưu phiếu mượn được:\n" + ex.Message);
            }
            finally
            {
                _dangLuu = false;
                if (btn != null) btn.IsEnabled = true;
                Mouse.OverrideCursor = null;
            }
        }

        private bool KiemTraDuLieu()
        {
            if (string.IsNullOrWhiteSpace(txtNguoiMuon.Text))
            {
                CanhBao("Vui lòng nhập tên người mượn!");
                txtNguoiMuon.Focus();
                return false;
            }

            if (dpNgayMuon.SelectedDate == null)
            {
                CanhBao("Vui lòng chọn ngày mượn!");
                return false;
            }

            return true;
        }

        private List<string> LayMaHoSoDaChon()
        {
            List<string> ds = new List<string>();

            foreach (PhieuMuonItem item in _dsHoSo)
            {
                if (item.IsSelected &&
                    !string.IsNullOrWhiteSpace(item.MaHoSo))
                {
                    ds.Add(item.MaHoSo);
                }
            }

            return ds;
        }

        private ThongTinPhieuMuon TaoPhieuTuForm()
        {
            string phuongThuc = string.Empty;

            if (cboPhuongThuc.SelectedItem is ComboBoxItem muc)
            {
                phuongThuc = muc.Content?.ToString() ?? string.Empty;
            }

            ThongTinPhieuMuon phieu = new ThongTinPhieuMuon();

            phieu.NguoiMuon = txtNguoiMuon.Text.Trim();
            phieu.DienThoai = txtDienThoai.Text ?? string.Empty;
            phieu.DiaChi = txtDiaChi.Text ?? string.Empty;
            phieu.SoPhieu = txtSoPhieu.Text ?? string.Empty;

            phieu.NgayMuon = dpNgayMuon.SelectedDate ?? DateTime.Today;

            phieu.PhuongThuc = phuongThuc;
            phieu.NoiDung = txtNoiDung.Text ?? string.Empty;
            phieu.MucDich = txtMucDich.Text ?? string.Empty;
            phieu.GhiChu = txtGhiChu.Text ?? string.Empty;

            return phieu;
        }

        private void LamMoiForm()
        {
            txtNguoiMuon.Clear();
            txtDienThoai.Clear();
            txtDiaChi.Clear();
            txtSoPhieu.Clear();
            txtNoiDung.Clear();
            txtMucDich.Clear();
            txtGhiChu.Clear();

            dpNgayMuon.SelectedDate = DateTime.Today;
            cboPhuongThuc.SelectedIndex = 0;

            _dsHoSo = new List<PhieuMuonItem>();

            HienThiLuoi();
        }

        #endregion
    }

    #region Mô hình dữ liệu

    public class PhieuMuonItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private bool _isSelected;
        public int Stt { get; set; }

        public string MaHoSo { get; set; } = string.Empty;
        public string SoHoSo { get; set; } = string.Empty;
        public string TenHoSo { get; set; } = string.Empty;
        public string LoaiHoSo { get; set; } = string.Empty;
        public string NhomHoSo { get; set; } = string.Empty;
        public string Kho { get; set; } = string.Empty;
        public string Ngan { get; set; } = string.Empty;
        public string Ke { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;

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
    }

    #endregion
}
