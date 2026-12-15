#nullable enable
using System.Windows;
using System.Windows.Input;
using WpfCursors = System.Windows.Input.Cursors;

namespace UI
{
    public partial class DoiMatKhauWindow : Window
    {
        private readonly NguoiDungService _service = new NguoiDungService();

        public DoiMatKhauWindow()
        {
            InitializeComponent();
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: false, oDauTien: txtMatKhauCu, nutLuu: btnLuu, boQuaDataGrid: false);
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            var phien = PhienDangNhap.HienTai;
            if (phien == null)
            {
                Close();
                return;
            }

            tbTaiKhoan.Text = $"Tài khoản: {phien.UserName} — {phien.TenHienThi}";
            txtMatKhauCu.Focus();
        }

        private async void BtnLuu_Click(object sender, RoutedEventArgs e)
        {
            tbLoi.Visibility = Visibility.Collapsed;

            var phien = PhienDangNhap.HienTai;
            if (phien == null)
            {
                ThongBao.CanhBao("Phiên đăng nhập không hợp lệ.", "Thông báo", this);
                return;
            }

            string cu = txtMatKhauCu.Password;
            string moi = txtMatKhauMoi.Password;
            string xacNhan = txtXacNhan.Password;

            if (string.IsNullOrEmpty(cu) || string.IsNullOrEmpty(moi) || string.IsNullOrEmpty(xacNhan))
            {
                HienLoi("Vui lòng nhập đầy đủ các trường mật khẩu.");
                return;
            }

            if (moi.Length < 6)
            {
                HienLoi("Mật khẩu mới phải có ít nhất 6 ký tự.");
                txtMatKhauMoi.Focus();
                return;
            }

            if (moi != xacNhan)
            {
                HienLoi("Mật khẩu xác nhận không khớp.");
                txtXacNhan.SelectAll();
                txtXacNhan.Focus();
                return;
            }

            btnLuu.IsEnabled = false;
            Mouse.OverrideCursor = WpfCursors.Wait;
            try
            {
                var (thanhCong, thongBao) = await _service.DoiMatKhauAsync(phien.IdUser, phien.UserName, cu, moi);
                if (!thanhCong)
                {
                    HienLoi(thongBao);
                    return;
                }

                ThongBao.ThongTin(thongBao, "Thông báo", this);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                HienLoi("Không đổi được mật khẩu: " + ex.Message);
            }
            finally
            {
                btnLuu.IsEnabled = true;
                Mouse.OverrideCursor = null;

            }
        }

        private void HienLoi(string noiDung)
        {
            tbLoi.Text = noiDung;
            tbLoi.Visibility = Visibility.Visible;
        }
    }
}
