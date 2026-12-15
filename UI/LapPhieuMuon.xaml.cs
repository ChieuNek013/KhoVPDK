using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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

        #endregion

        #region Khởi tạo & Thông báo

        public LapPhieuMuon()
        {
            InitializeComponent();
            dpNgayMuon.SelectedDate = DateTime.Today;
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: true, oDauTien: txtNguoiMuon, nutLuu: btnLuuPhieu);
        }

        private void ThongBao(string noiDung)
        {
            System.Windows.MessageBox.Show(noiDung, "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void CanhBao(string noiDung)
        {
            System.Windows.MessageBox.Show(noiDung, "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void BaoLoi(string noiDung)
        {
            System.Windows.MessageBox.Show(noiDung, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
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
            ChonNhieuDongHelper.XuLyShiftClickDong<PhieuMuonItem>(
                dgPerson, e, ref _viTriMocChon,
                item => item.IsSelected,
                (item, v) => item.IsSelected = v,
                CapNhatChonTatCa);
        }

        private void CapNhatChonTatCa()
        {
            ChonNhieuDongHelper.CapNhatCheckBoxTatCa(_chkTatCa!, _dsHoSo, item => item.IsSelected);
        }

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

            MessageBoxResult kq = System.Windows.MessageBox.Show("Bạn có chắc muốn xoá hồ sơ " + maHoSo + " khỏi phiếu mượn?", "Xác nhận xoá", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (kq != MessageBoxResult.Yes)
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
