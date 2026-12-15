#nullable enable
using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Windows.UI.Composition;
using WpfCursors = System.Windows.Input.Cursors;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace UI
{
    public partial class DangNhap : Window
    {
        #region Trường dữ liệu

        private readonly NguoiDungService _service = new NguoiDungService();
        private static readonly string DuongDanGhiNho = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VPDK_KhoLuuTru", "tai_khoan.txt");

        #endregion

        #region Khởi tạo

        public DangNhap()
        {
            InitializeComponent();
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: false, nutLuu: btnLogin, boQuaDataGrid: false);
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            NapTaiKhoanGhiNho();
            if (string.IsNullOrWhiteSpace(txtUsername.Text))
                txtUsername.Focus();
            else
                txtPassword.Focus();
        }

        #endregion

        #region Xử lý sự kiện

        private void TxtUsername_KeyDown(object sender, WpfKeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                txtPassword.Focus();
                e.Handled = true;
            }
        }

        private async void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            AnLoi();

            string tenDangNhap = txtUsername.Text.Trim();
            string matKhau = txtPassword.Password;

            if (string.IsNullOrEmpty(tenDangNhap))
            {
                HienLoi("Vui lòng nhập tên đăng nhập.");
                txtUsername.Focus();
                return;
            }

            if (string.IsNullOrEmpty(matKhau))
            {
                HienLoi("Vui lòng nhập mật khẩu.");
                txtPassword.Focus();
                return;
            }

            SetDangXuLy(true);
            try
            {
                KetQuaDangNhap kq = await _service.DangNhapAsync(tenDangNhap, matKhau);
                if (!kq.ThanhCong)
                {
                    HienLoi(kq.ThongBao);
                    txtPassword.SelectAll();
                    txtPassword.Focus();
                    return;
                }

                LuuTaiKhoanGhiNho(tenDangNhap, chkGhiNho.IsChecked == true);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                HienLoi("Không kết nối được cơ sở dữ liệu: " + ex.Message);
            }
            finally
            {
                SetDangXuLy(false);
            }
        }

        private void TbQuenMatKhau_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            ThongBao.ThongTin(
                "Vui lòng liên hệ quản trị hệ thống hoặc bộ phận CNTT để được cấp lại mật khẩu tài khoản nội bộ.",
                "Quên mật khẩu", this);
        }

        #endregion

        #region Tiện ích nội bộ

        private void SetDangXuLy(bool dangXuLy)
        {
            btnLogin.IsEnabled = !dangXuLy;
            btnLogin.Content = dangXuLy ? "ĐANG KIỂM TRA..." : "ĐĂNG NHẬP";
            txtUsername.IsEnabled = !dangXuLy;
            txtPassword.IsEnabled = !dangXuLy;
            Mouse.OverrideCursor = dangXuLy ? WpfCursors.Wait : null;
        }

        private void HienLoi(string noiDung)
        {
            tbLoi.Text = noiDung;
            tbLoi.Visibility = Visibility.Visible;
        }

        private void AnLoi()
        {
            tbLoi.Text = string.Empty;
            tbLoi.Visibility = Visibility.Collapsed;
        }

        private void NapTaiKhoanGhiNho()
        {
            try
            {
                if (!File.Exists(DuongDanGhiNho)) return;
                string user = File.ReadAllText(DuongDanGhiNho).Trim();
                if (!string.IsNullOrEmpty(user))
                {
                    txtUsername.Text = user;
                    chkGhiNho.IsChecked = true;
                }
            }
            catch
            {
            }
        }

        private static void LuuTaiKhoanGhiNho(string tenDangNhap, bool ghiNho)
        {
            try
            {
                if (!ghiNho)
                {
                    if (File.Exists(DuongDanGhiNho)) File.Delete(DuongDanGhiNho);
                    return;
                }

                string? dir = Path.GetDirectoryName(DuongDanGhiNho);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(DuongDanGhiNho, tenDangNhap);
            }
            catch
            {
            }
        }

        #endregion
    }
}
