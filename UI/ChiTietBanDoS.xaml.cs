using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace UI
{
    public partial class ChiTietBanDoS : System.Windows.Controls.UserControl
    {
        private readonly Dictionary<Type, UIElement> _views = new Dictionary<Type, UIElement>();

        private int _navToken;

        private int _idHoSo;

        public bool HasChanges => _views.Values.OfType<IRecordTab>().Any(t => t.HasChanges);

        public ChiTietBanDoS()
        {
            InitializeComponent();

            MainScrollViewer.PreviewMouseWheel += MainScrollViewer_PreviewMouseWheel;
            MainScrollViewer.ScrollChanged += MainScrollViewer_ScrollChanged;

            Unloaded += (s, e) => StopSmoothScroll();
        }

        #region Mở hồ sơ

        public ChiTietBanDoS(int idHoSo) : this()
        {
            LoadRecord(idHoSo);
        }

        public void LoadRecord(int idHoSo)
        {
            _idHoSo = idHoSo;
            _navToken++;
            _views.Clear();
            MainContentArea.Content = null;
            NavigateTo<ChiTietBanDo>();
        }

        #endregion

        #region Menu

        private void OpenRecordDetails__Click(object sender, RoutedEventArgs e) => NavigateTo<ChiTietBanDo>();
        private void OpenDanhMucHS_Click(object sender, RoutedEventArgs e) => NavigateTo<DanhMucBanDo>();

        #endregion

        #region Chuyển màn hình

        private void NavigateTo<T>() where T : UIElement, new()
        {
            if (_idHoSo <= 0) return;

            if (MainContentArea.Content is T current)
            {
                _navToken++;
                current.BeginAnimation(UIElement.OpacityProperty, null);
                current.Opacity = 1;
                current.Focus();
                return;
            }

            if (!_views.TryGetValue(typeof(T), out UIElement? view))
            {
                view = new T();
                _views[typeof(T)] = view;

                if (view is IRecordTab tab) _ = LoadTabAsync(tab);
            }

            ShowContentSmooth(view);
        }

        private async Task LoadTabAsync(IRecordTab tab)
        {
            try
            {
                await tab.LoadAsync(_idHoSo);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show("Không tải được dữ liệu:\n" + ex.Message, "Lỗi",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ShowContentSmooth(UIElement newContent)
        {
            int token = ++_navToken;
            var oldContent = MainContentArea.Content as UIElement;

            void ShowNew()
            {
                if (token != _navToken) return;

                StopSmoothScroll();
                MainContentArea.Content = newContent;
                MainScrollViewer.ScrollToTop();

                newContent.BeginAnimation(UIElement.OpacityProperty, null);
                newContent.Opacity = 0;

                var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                fadeIn.Completed += (s, e) =>
                {
                    if (!ReferenceEquals(MainContentArea.Content, newContent)) return;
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

        #region Cuộn chuột mượt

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