using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.Office2010.Excel;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace UI
{
    public partial class QuanLyMuonTra : System.Windows.Controls.UserControl
    {
        #region Trường dữ liệu

        private UIElement? _ControlView;
        private TraCuuMuonTra? _traCuuView;
        private LapPhieuMuon? _phieuMuonView;

        #endregion

        #region Khởi tạo & Vòng đời giao diện

        public QuanLyMuonTra()
        {
            InitializeComponent();
            this.Unloaded += Window3_Unloaded;
        }

        private void Window3_Unloaded(object sender, RoutedEventArgs e)
        {
            if (_traCuuView != null)
                _traCuuView.RequestLapPhieuMuon -= UcTraCuu_RequestLapPhieuMuon;  
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            OpenTraCuuMuonTra_Click(this, new RoutedEventArgs());
        }

        #endregion

        #region Điều hướng & Hiệu ứng chuyển màn hình

        private void OpenTraCuuMuonTra_Click(object sender, RoutedEventArgs e)  
        {
            var sv = this.FindName("MuonTraView") as ScrollViewer;
            if (sv == null) return;

            if (sv.Content is TraCuuMuonTra)
            {
                (sv.Content as UIElement)?.Focus();
                return;
            }

            if (_traCuuView == null)
            {
                _traCuuView = new TraCuuMuonTra();
                _traCuuView.RequestLapPhieuMuon += UcTraCuu_RequestLapPhieuMuon;
            }
            _ControlView = _traCuuView;
            ShowContentSmooth(_ControlView);
        }

        private void OpenWindow1_Click(object sender, RoutedEventArgs e) 
        {
            var sv = this.FindName("MuonTraView") as ScrollViewer;
            if (sv == null) return;

            if (sv.Content is LapPhieuMuon)
            {
                (sv.Content as UIElement)?.Focus();
                return;
            }

            if (_phieuMuonView == null)
                _phieuMuonView = new LapPhieuMuon();

            _ControlView = _phieuMuonView;
            ShowContentSmooth(_ControlView);
        }

        private void UcTraCuu_RequestLapPhieuMuon(object? sender, List<TraCuuMuonTra.HoSo> selectedHoSo) 
        {
            if (_phieuMuonView == null)
                _phieuMuonView = new LapPhieuMuon();

            _ControlView = _phieuMuonView;
            ShowContentSmooth(_ControlView);
            _phieuMuonView.LoadSelectedHoSo(selectedHoSo);
        }

        private void ShowContentSmooth(UIElement newContent)
        {
            var sv = this.FindName("MuonTraView") as ScrollViewer;
            if (sv == null) return;

            var oldContent = sv.Content as UIElement;
            var durationOut = TimeSpan.FromMilliseconds(150);
            var durationIn = TimeSpan.FromMilliseconds(220);

            newContent.Opacity = 0;

            void BeginFadeIn()
            {
                sv.Content = newContent;
                var fadeIn = new DoubleAnimation(0, 1, new Duration(durationIn))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }  
                };
                newContent.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            }

            if (oldContent == null)
            {
                BeginFadeIn();
                return;
            }

            var fadeOut = new DoubleAnimation(1, 0, new Duration(durationOut))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            fadeOut.Completed += (s, e) => BeginFadeIn();
            oldContent.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        }

        #endregion
    }
}
