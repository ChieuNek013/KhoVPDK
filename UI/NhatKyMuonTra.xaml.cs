using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace UI
{

    public partial class NhatKyMuonTra : System.Windows.Controls.UserControl, IRecordTab
    {
        private readonly NhatKyMuonTraService _service = new NhatKyMuonTraService();
        private int _idHoSo;
        private List<NhatKyItem> _ds = new List<NhatKyItem>();

         public bool HasChanges { get; private set; }

        public event Action<int>? MoPhieu;
        public event Action<int>? DaNap;
        public event Action? DaTraHoSo;

        public NhatKyMuonTra()
        {
            InitializeComponent();
        }

        #region Nạp dữ liệu

        public async Task LoadAsync(int idHoSo)
        {
            _idHoSo = idHoSo;
            _ds = await _service.NhatKyAsync(idHoSo);

            icNhatKy.ItemsSource = _ds;
            tbTrong.Visibility = _ds.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            HienTrangThai();
            DaNap?.Invoke(_ds.Count);
        }

        private void HienTrangThai()
        {

            NhatKyItem? dangMuon = _ds.FirstOrDefault(x => !x.DaTra);

            if (dangMuon != null)
            {
                bdTrangThai.Background = Brush("#FFFBEB");
                bdTrangThai.BorderBrush = Brush("#FDE68A");
                runTieuDe.Text = "Đang cho mượn";
                runChiTiet.Text = " - " + dangMuon.NguoiMuon + " - từ " + dangMuon.NgayMuonText;
                btnGhiNhanTra.Visibility = Visibility.Visible;
            }
            else
            {
                bdTrangThai.Background = Brush("#F0FDF4");
                bdTrangThai.BorderBrush = Brush("#BBF7D0");
                runTieuDe.Text = "Hồ sơ đang trong kho";
                runChiTiet.Text = _ds.Count == 0 ? "" : " - lần mượn gần nhất đã trả";
                btnGhiNhanTra.Visibility = Visibility.Collapsed;
            }
        }

        private static System.Windows.Media.Brush Brush(string hex)
            => (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(hex)!;

        #endregion

        #region Sự kiện

         private void Phieu_Click(object sender, MouseButtonEventArgs e)
        {
            if (((FrameworkElement)sender).DataContext is NhatKyItem item)
                MoPhieu?.Invoke(item.Id);
        }

         private async void BtnGhiNhanTra_Click(object sender, RoutedEventArgs e)
        {
            NhatKyItem? dangMuon = _ds.FirstOrDefault(x => !x.DaTra);
            if (dangMuon == null) return;

            var phieu = new PhieuTra();
            phieu.DatHoSoTra(new List<int> { dangMuon.Id });

            var win = new System.Windows.Window
            {
                Title = "Phiếu trả hồ sơ",
                Content = phieu,
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false
            };

            System.Windows.Window? owner = System.Windows.Window.GetWindow(this);
            if (owner != null)
            {
                win.Owner = owner;
                win.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                win.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            bool daLuu = false;
            phieu.DongPhieu += luu => { daLuu = luu; win.Close(); };
            win.ShowDialog();

            if (!daLuu) return;

            HasChanges = true;
            DaTraHoSo?.Invoke();
            try { await LoadAsync(_idHoSo); }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải lại được nhật ký mượn trả", ex); }
        }

        #endregion
    }
}