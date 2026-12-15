using System.Windows;

namespace UI
{
    public partial class ThongTinMuonTra : System.Windows.Controls.UserControl
    {
        #region Khởi tạo & Sự kiện

        public event Action? Dong;

        public ThongTinMuonTra()
        {
            InitializeComponent();
        }

        private void BtnDong_Click(object sender, RoutedEventArgs e)
        {
            Dong?.Invoke();
        }

        #endregion

        #region Nạp dữ liệu & Hiển thị trạng thái

        public async Task LoadAsync(int idMuonTra)
        {
            ChiTietMuonTra? ct = await new NhatKyMuonTraService().ChiTietAsync(idMuonTra);
            if (ct == null)
            {
                ThongBao.CanhBao("Không tìm thấy phiếu mượn");
                Dong?.Invoke();
                return;
            }

            DataContext = ct;
            HienTrangThai(ct.DaTra);
        }

        private void HienTrangThai(bool daTra)
        {
            string text, bg, border, fg, dot;
            if (daTra)
            {
                text = "Đã trả hồ sơ"; bg = "#F0FDF4"; border = "#BBF7D0"; fg = "#166534"; dot = "#16A34A";
            }
            else
            {
                text = "Đang mượn"; bg = "#FFFBEB"; border = "#FDE68A"; fg = "#92400E"; dot = "#D97706";
            }

            badgeText.Text = text;
            badgeText.Foreground = Brush(fg);
            badgeBorder.Background = Brush(bg);
            badgeBorder.BorderBrush = Brush(border);
            badgeDot.Fill = Brush(dot);
        }

        #endregion

        #region Tiện ích

        private static System.Windows.Media.Brush Brush(string hex)
            => (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(hex)!;

        #endregion
    }
}