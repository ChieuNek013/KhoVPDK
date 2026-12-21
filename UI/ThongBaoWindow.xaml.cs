using System;
using System.Windows;
using System.Windows.Input;

namespace UI
{
    public partial class ThongBaoWindow : Window
    {
        private readonly MessageBoxResult _ketQuaDong;
        private MessageBoxResult _ketQuaChinh = MessageBoxResult.OK;
        private MessageBoxResult _ketQuaPhu1 = MessageBoxResult.Cancel;
        private MessageBoxResult _ketQuaPhu2 = MessageBoxResult.Cancel;

        public MessageBoxResult KetQua { get; private set; }

        public ThongBaoWindow(
            string noiDung,
            string tieuDe,
            MessageBoxButton nut,
            MessageBoxImage bieuTuong,
            MessageBoxResult macDinh = MessageBoxResult.None,
            string? chiTiet = null)
        {
            InitializeComponent();

            Title = string.IsNullOrWhiteSpace(tieuDe) ? "Thông báo" : tieuDe;
            tbTieuDe.Text = Title;
            tbNoiDung.Text = noiDung ?? string.Empty;
            Tag = LayLoaiThongBao(bieuTuong);

            if (!string.IsNullOrWhiteSpace(chiTiet))
            {
                pnlChiTietContainer.Visibility = Visibility.Visible;
                txtChiTiet.Text = chiTiet;
            }

            _ketQuaDong = CauHinhNut(nut, macDinh);
            KetQua = _ketQuaDong;
        }

        private static string LayLoaiThongBao(MessageBoxImage bieuTuong)
        {
            if (bieuTuong == MessageBoxImage.Error) return "Error";
            if (bieuTuong == MessageBoxImage.Warning) return "Warning";
            if (bieuTuong == MessageBoxImage.Question) return "Question";
            return "Info";
        }

        private MessageBoxResult CauHinhNut(MessageBoxButton nut, MessageBoxResult macDinh)
        {
            btnChinh.IsDefault = false;
            btnPhu1.IsDefault = false;
            btnPhu2.IsDefault = false;

            if (nut == MessageBoxButton.OKCancel)
            {
                btnChinh.Content = "Đồng ý";
                _ketQuaChinh = MessageBoxResult.OK;
                btnPhu1.Content = "Hủy";
                btnPhu1.Visibility = Visibility.Visible;
                _ketQuaPhu1 = MessageBoxResult.Cancel;
                btnPhu2.Visibility = Visibility.Collapsed;

                if (macDinh == MessageBoxResult.Cancel) btnPhu1.IsDefault = true;
                else btnChinh.IsDefault = true;
                return MessageBoxResult.Cancel;
            }

            if (nut == MessageBoxButton.YesNo)
            {
                btnChinh.Content = "Có";
                _ketQuaChinh = MessageBoxResult.Yes;
                btnPhu1.Content = "Không";
                btnPhu1.Visibility = Visibility.Visible;
                _ketQuaPhu1 = MessageBoxResult.No;
                btnPhu2.Visibility = Visibility.Collapsed;

                if (macDinh == MessageBoxResult.No) btnPhu1.IsDefault = true;
                else btnChinh.IsDefault = true;
                return MessageBoxResult.No;
            }

            if (nut == MessageBoxButton.YesNoCancel)
            {
                btnChinh.Content = "Có";
                _ketQuaChinh = MessageBoxResult.Yes;
                btnPhu1.Content = "Không";
                btnPhu1.Visibility = Visibility.Visible;
                _ketQuaPhu1 = MessageBoxResult.No;
                btnPhu2.Content = "Hủy";
                btnPhu2.Visibility = Visibility.Visible;
                _ketQuaPhu2 = MessageBoxResult.Cancel;

                if (macDinh == MessageBoxResult.No) btnPhu1.IsDefault = true;
                else if (macDinh == MessageBoxResult.Cancel) btnPhu2.IsDefault = true;
                else btnChinh.IsDefault = true;
                return MessageBoxResult.Cancel;
            }

            btnChinh.Content = "Đồng ý";
            _ketQuaChinh = MessageBoxResult.OK;
            btnPhu1.Visibility = Visibility.Collapsed;
            btnPhu2.Visibility = Visibility.Collapsed;
            btnChinh.IsDefault = true;
            return MessageBoxResult.OK;
        }

        private void ChonVaDong(MessageBoxResult kq)
        {
            KetQua = kq;
            try
            {
                DialogResult = kq == MessageBoxResult.OK || kq == MessageBoxResult.Yes;
            }
            catch
            {
                Close();
            }
        }

        private void BtnChinh_Click(object sender, RoutedEventArgs e)
        {
            ChonVaDong(_ketQuaChinh);
        }

        private void BtnPhu1_Click(object sender, RoutedEventArgs e)
        {
            ChonVaDong(_ketQuaPhu1);
        }

        private void BtnPhu2_Click(object sender, RoutedEventArgs e)
        {
            ChonVaDong(_ketQuaPhu2);
        }

        private void BtnDong_Click(object sender, RoutedEventArgs e)
        {
            ChonVaDong(_ketQuaDong);
        }

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                ChonVaDong(_ketQuaDong);
            }
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                try { DragMove(); } catch { }
            }
        }

        private void TbToggleChiTiet_Click(object sender, MouseButtonEventArgs e)
        {
            bool dangAn = bdChiTiet.Visibility != Visibility.Visible;
            bdChiTiet.Visibility = dangAn ? Visibility.Visible : Visibility.Collapsed;
            tbToggleChiTiet.Text = dangAn ? "Ẩn chi tiết lỗi" : "Xem chi tiết lỗi";
        }

        private void TbSaoChepLoi_Click(object sender, MouseButtonEventArgs e)
        {
            try
            {
                string noiDung = tbNoiDung.Text;
                if (!string.IsNullOrWhiteSpace(txtChiTiet.Text))
                    noiDung += Environment.NewLine + Environment.NewLine + txtChiTiet.Text;
                System.Windows.Clipboard.SetText(noiDung);
                tbSaoChepLoi.Text = "Đã sao chép";
            }
            catch
            {
            }
        }
    }
}
