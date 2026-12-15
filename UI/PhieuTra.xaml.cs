using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Microsoft.Data.SqlClient;

namespace UI
{
    public partial class PhieuTra : System.Windows.Controls.UserControl
    {
        #region Trường dữ liệu và sự kiện

        private List<int> _dsIdMuonTra = new List<int>();
        private bool _dangLuu;

        public event Action<bool>? DongPhieu;

        #endregion

        #region Khởi tạo & Đặt dữ liệu

        public PhieuTra()
        {
            InitializeComponent();
            dpNgayTra.SelectedDate = DateTime.Today;
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: true, oDauTien: txtNguoiTra, nutLuu: btnLuu);

        }

        public void DatHoSoTra(List<int> dsIdMuonTra)
        {
            _dsIdMuonTra = dsIdMuonTra ?? new List<int>();
        }

        private void LamMoiForm()
        {
            txtNguoiTra.Clear();
            txtDienThoai.Clear();
            txtGhiChu.Clear();
            dpNgayTra.SelectedDate = DateTime.Today;
            _dsIdMuonTra = new List<int>();
        }

        private void BtnHuyBo_Click(object sender, RoutedEventArgs e)
        {
            LamMoiForm();
            DongPhieu?.Invoke(false);
        }

        #endregion

        #region Lưu phiếu trả

        private async void BtnLuuPhieu_Click(object sender, RoutedEventArgs e)
        {
            if (_dangLuu) return;
            if (!KiemTraDuLieu()) return;

            string nguoiTra = txtNguoiTra.Text.Trim();
            string dienThoai = txtDienThoai.Text.Trim();
            string ghiChuTra = txtGhiChu.Text.Trim();
            DateTime ngayTra = dpNgayTra.SelectedDate!.Value;
            List<int> dsId = new List<int>(_dsIdMuonTra);

            _dangLuu = true;
            btnLuu.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                await MuonTraDAL.TraNhieuHoSoAsync(dsId, nguoiTra, dienThoai, ngayTra, ghiChuTra);

                System.Windows.MessageBox.Show("Đã lưu phiếu trả thành công!", "Thông báo",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                LamMoiForm();
                DongPhieu?.Invoke(true);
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
                AppLogger.LogError("Không lưu được phiếu trả", ex);
                System.Windows.MessageBox.Show("Không lưu được phiếu trả.\n" + ex.Message, "Lỗi",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _dangLuu = false;
                btnLuu.IsEnabled = true;
                Mouse.OverrideCursor = null;
            }
        }

        #endregion

        #region Tiện ích & Hỗ trợ

        private void CanhBao(string noiDung)
        {
            System.Windows.MessageBox.Show(noiDung, "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private bool KiemTraDuLieu()
        {
            if (_dsIdMuonTra.Count == 0)
            {
                CanhBao("Chưa có hồ sơ nào để trả! Hãy chọn hồ sơ ở màn Theo dõi mượn trả.");
                return false;
            }

            if (txtNguoiTra.Text.Trim() == "")
            {
                CanhBao("Vui lòng nhập tên người trả!");
                txtNguoiTra.Focus();
                return false;
            }

            if (dpNgayTra.SelectedDate == null)
            {
                CanhBao("Vui lòng chọn ngày trả !");
                return false;
            }

            return true;
        }

        #endregion
    }
}