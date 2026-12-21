using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace UI
{

    public partial class App : System.Windows.Application
    {
        public App()
        {

            if (System.Windows.Application.Current != null && !ReferenceEquals(System.Windows.Application.Current, this))
            {
                return;
            }

            InitializeComponent();
            SuaStyleContextMenu();
        }

        private sealed class MenuItemOnlyStyleSelector : System.Windows.Controls.StyleSelector
        {
            private readonly Style _menuItemStyle;

            public MenuItemOnlyStyleSelector(Style menuItemStyle)
            {
                _menuItemStyle = menuItemStyle;
            }

            public override Style? SelectStyle(object item, DependencyObject container)
            {
                return container is System.Windows.Controls.MenuItem ? _menuItemStyle : null;
            }
        }

        private void SuaStyleContextMenu()
        {
            if (TryFindResource(System.Windows.Controls.MenuItem.SeparatorStyleKey) is Style sepStyle
                && sepStyle.TargetType != typeof(System.Windows.Controls.Separator))
            {
                Resources[System.Windows.Controls.MenuItem.SeparatorStyleKey] = new Style(typeof(System.Windows.Controls.Separator));
            }

            SuaItemContainerStyle(typeof(System.Windows.Controls.ContextMenu));
            SuaItemContainerStyle(typeof(System.Windows.Controls.MenuItem));
        }

        private void SuaItemContainerStyle(Type controlType)
        {
            if (!(TryFindResource(controlType) is Style baseStyle))
                return;

            Style? itemStyle = TimSetterItemContainerStyle(baseStyle);
            if (itemStyle == null || itemStyle.TargetType == typeof(FrameworkElement) || itemStyle.TargetType == typeof(System.Windows.Controls.Control))
                return;

            var fixedStyle = new Style(controlType, baseStyle);
            fixedStyle.Setters.Add(new Setter(System.Windows.Controls.ItemsControl.ItemContainerStyleProperty, null));
            fixedStyle.Setters.Add(new Setter(System.Windows.Controls.ItemsControl.ItemContainerStyleSelectorProperty, new MenuItemOnlyStyleSelector(itemStyle)));
            Resources[controlType] = fixedStyle;
        }

        private Style? TimSetterItemContainerStyle(Style? style)
        {
            for (Style? cur = style; cur != null; cur = cur.BasedOn)
            {
                foreach (SetterBase sb in cur.Setters)
                {
                    if (sb is Setter s && s.Property == System.Windows.Controls.ItemsControl.ItemContainerStyleProperty)
                    {
                        if (s.Value is Style st)
                            return st;
                        if (s.Value is DynamicResourceExtension dre && TryFindResource(dre.ResourceKey) is Style dst)
                            return dst;
                    }
                }
            }
            return null;
        }

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

            MoPhienDangNhap();
        }

        private void MoPhienDangNhap()
        {
            var dangNhap = new DangNhap();
            bool? ok = dangNhap.ShowDialog();
            if (ok != true || !PhienDangNhap.DaDangNhap)
            {
                Shutdown();
                return;
            }

            var giaoDienChinh = new GiaoDienChinh();
            MainWindow = giaoDienChinh;
            giaoDienChinh.Closed += GiaoDienChinh_Closed;
            giaoDienChinh.Show();
        }

        private void GiaoDienChinh_Closed(object? sender, EventArgs e)
        {
            bool dangXuat = sender is GiaoDienChinh gdc && gdc.DaDangXuat;
            if (sender is GiaoDienChinh w)
                w.Closed -= GiaoDienChinh_Closed;

            PhienDangNhap.XoaPhien();
            MainWindow = null;

            if (dangXuat)
            {
                Dispatcher.BeginInvoke(new Action(MoPhienDangNhap));
                return;
            }

            Shutdown();
        }

        private void Application_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;
            AppLogger.LogError("DispatcherUnhandledException", e.Exception);
            ThongBao.BaoLoi("Đã xảy ra lỗi ngoài ý muốn trong quá trình xử lý.", e.Exception, CuaSoHelper.TimCuaSoChu(MainWindow));
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            AppLogger.LogError("AppDomain.UnhandledException", e.ExceptionObject as Exception);
        }

        private void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            AppLogger.LogError("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        }
    }
}
