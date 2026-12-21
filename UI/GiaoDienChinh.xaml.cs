using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace UI
{
    public partial class GiaoDienChinh : Window
    {
        private readonly NguoiDungService _nguoiDungService = new NguoiDungService();
        private int _navToken;

        public bool DaDangXuat { get; private set; }

        public GiaoDienChinh()
        {
            InitializeComponent();
            HienThiThongTinPhien();
        }

        private void HienThiThongTinPhien()
        {
            var phien = PhienDangNhap.HienTai;
            if (phien == null) return;

            tbTenNguoiDung.Text = phien.TenHienThi;
            string chiTiet = string.Join(" · ",
                Array.FindAll(new[] { phien.ChucVu, phien.TenDonVi }, s => !string.IsNullOrWhiteSpace(s)));
            tbThongTinDonVi.Text = string.IsNullOrWhiteSpace(chiTiet) ? phien.UserName : chiTiet;

            tbChaoMung.Text = $"Xin chào, {phien.TenHienThi}";
            tbThongTinPhien.Text = string.IsNullOrWhiteSpace(chiTiet)
                ? "Chọn một chức năng ở menu bên trái để bắt đầu"
                : $"{chiTiet} — Chọn một chức năng ở menu bên trái để bắt đầu";

            PhanQuyen.ApDungNutAdmin(btnQuanLyNguoiDung, anKhiKhongPhaiAdmin: true);
        }

        private void BtnDoiMatKhau_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new DoiMatKhauWindow();
            CuaSoHelper.MoHopThoai(dlg, this);
        }

        private async void BtnDangXuat_Click(object sender, RoutedEventArgs e)
        {
            if (!ThongBao.XacNhan("Bạn có muốn đăng xuất khỏi hệ thống?", "Xác nhận đăng xuất", MessageBoxImage.Question, this))
                return;

            await _nguoiDungService.DangXuatAsync();
            DaDangXuat = true;
            Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            StopSmoothScroll();
            base.OnClosed(e);
        }

        #region Menu

        private void OpenTraCuuHS_Click(object sender, RoutedEventArgs e) => NavigateTo<TraCuuHoSo>();
        private void OpenTraCuuBD_Click(object sender, RoutedEventArgs e) => NavigateTo<TraCuuBanDo>();
        private void OpenWindow1_Click(object sender, RoutedEventArgs e) => NavigateTo<LapPhieuMuon>();
        private void OpenWindow2_Click(object sender, RoutedEventArgs e) => NavigateTo<ChonHoSo>();
        private void OpenWindow3_Click(object sender, RoutedEventArgs e) => NavigateTo<QuanLyMuonTra>();
        private void OpenTheoDoiMuonHS_Click(object sender, RoutedEventArgs e) => NavigateTo<TheoDoiTraMuon>();

        private void NhapHSDatdai_Click(object sender, RoutedEventArgs e) => NavigateTo<NhapHoSoDatDai>();

        private void LickRecordDetailsView_Click(object sender, RoutedEventArgs e) => NavigateTo<ChiTietHoSo>();
        private void NhapBD_Click(object sender, RoutedEventArgs e) => NavigateTo<NhapHoSoBanDo>();
        private void NhapTL_Click(object sender, RoutedEventArgs e) => NavigateTo<ChiTietToBanDo>();
        private void NhapCTHS_Click(object sender, RoutedEventArgs e) => NavigateTo<NhapVanBanHoSo>();
        private void NhapTCTBD_Click(object sender, RoutedEventArgs e) => NavigateTo<NhapToBanDo>();
        private void OpenSoDoKho_Click(object sender, RoutedEventArgs e) => NavigateTo<SoDoKho>();
        private void OpenQuanLyNguoiDung_Click(object sender, RoutedEventArgs e)
        {
            if (!PhanQuyen.YeuCauAdmin("truy cập quản lý người dùng", this)) return;
            NavigateTo<QuanLyNguoiDung>();
        }
        #endregion

        #region Chuyển màn hình

        private void NavigateTo<T>() where T : UIElement, new()
        {

            if (MainScrollViewer.Content is T current)
            {
                _navToken++;
                current.BeginAnimation(UIElement.OpacityProperty, null);
                current.Opacity = 1;
                current.Focus();
                return;
            }

            ShowContentSmooth(new T());
        }

        private void ShowContentSmooth(UIElement newContent)
        {
            int token = ++_navToken;
            var oldContent = MainScrollViewer.Content as UIElement;

            void ShowNew()
            {
                if (token != _navToken) return;

                StopSmoothScroll();
                MainScrollViewer.Content = newContent;

                MainScrollViewer.VerticalScrollBarVisibility =
                    newContent is NhapHoSoDatDai
                        ? System.Windows.Controls.ScrollBarVisibility.Disabled
                        : System.Windows.Controls.ScrollBarVisibility.Auto;

                MainScrollViewer.ScrollToTop();
                pnlWelcome.Visibility = Visibility.Collapsed;

                newContent.BeginAnimation(UIElement.OpacityProperty, null);
                newContent.Opacity = 0;

                var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                fadeIn.Completed += (s, e) =>
                {
                    if (!ReferenceEquals(MainScrollViewer.Content, newContent)) return;
                    newContent.Opacity = 1;
                    newContent.BeginAnimation(UIElement.OpacityProperty, null);
                };
                newContent.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            }

            if (oldContent == null)
            {
                ShowNew();
                return;
            }

            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(120))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            fadeOut.Completed += (s, e) => ShowNew();
            oldContent.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        }

        #endregion

        #region Cuộn chuột trên view

        private const double WheelStep = 0.85;
        private const double SmoothTime = 0.09;

        private double _scrollTarget;
        private double _scrollCurrent;
        private bool _smoothRunning;
        private TimeSpan _lastRender = TimeSpan.Zero;

        private void MainScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled) return;

            var source = e.OriginalSource as DependencyObject;

            if (!IsInside(source, MainScrollViewer)) return;

            if (InnerCanScroll(source, e.Delta)) return;

            if (MainScrollViewer.ScrollableHeight <= 0) return;

            e.Handled = true;

            if (!_smoothRunning)
            {
                _scrollCurrent = MainScrollViewer.VerticalOffset;
                _scrollTarget = _scrollCurrent;
            }

            _scrollTarget = Math.Clamp(_scrollTarget - e.Delta * WheelStep, 0, MainScrollViewer.ScrollableHeight);
            StartSmoothScroll();
        }

        private void MainScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {

            if (_smoothRunning && e.VerticalChange != 0 &&
                Math.Abs(MainScrollViewer.VerticalOffset - _scrollCurrent) > 1.5)
            {
                StopSmoothScroll();
            }
        }

        private void StartSmoothScroll()
        {
            if (_smoothRunning) return;
            _smoothRunning = true;
            _lastRender = TimeSpan.Zero;
            CompositionTarget.Rendering += OnSmoothFrame;
        }

        private void StopSmoothScroll()
        {
            if (!_smoothRunning) return;
            _smoothRunning = false;
            CompositionTarget.Rendering -= OnSmoothFrame;
        }

        private void OnSmoothFrame(object? sender, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            double dt = _lastRender == TimeSpan.Zero ? 1.0 / 60 : (now - _lastRender).TotalSeconds;
            if (dt <= 0) return;
            _lastRender = now;

            _scrollTarget = Math.Min(_scrollTarget, MainScrollViewer.ScrollableHeight);

            double diff = _scrollTarget - _scrollCurrent;
            if (Math.Abs(diff) < 0.4)
            {
                _scrollCurrent = _scrollTarget;
                MainScrollViewer.ScrollToVerticalOffset(_scrollCurrent);
                StopSmoothScroll();
                return;
            }

            _scrollCurrent += diff * (1 - Math.Exp(-dt / SmoothTime));
            MainScrollViewer.ScrollToVerticalOffset(_scrollCurrent);
        }

        private static DependencyObject? ParentOf(DependencyObject d)
        {
            return d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }

        private static bool IsInside(DependencyObject? d, DependencyObject ancestor)
        {
            for (; d != null; d = ParentOf(d))
            {
                if (ReferenceEquals(d, ancestor)) return true;
            }
            return false;
        }

        private bool InnerCanScroll(DependencyObject? d, int delta)
        {
            for (; d != null && !ReferenceEquals(d, MainScrollViewer); d = ParentOf(d))
            {
                if (d is ScrollViewer sv &&
                    sv.VerticalScrollBarVisibility != System.Windows.Controls.ScrollBarVisibility.Disabled &&
                    sv.ScrollableHeight > 0)
                {
                    bool up = delta > 0;
                    if (up ? sv.VerticalOffset > 0 : sv.VerticalOffset < sv.ScrollableHeight) return true;
                }

                if (d is System.Windows.Controls.ComboBox cb && cb.IsDropDownOpen) return true;
            }
            return false;
        }

        #endregion

    }
}