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
        }

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

            while (true)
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
                giaoDienChinh.ShowDialog();

                bool dangXuat = giaoDienChinh.DaDangXuat;
                PhienDangNhap.XoaPhien();
                MainWindow = null;

                if (!dangXuat)
                {
                    Shutdown();
                    return;
                }
            }
        }

        private void Application_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;
            AppLogger.LogError("DispatcherUnhandledException", e.Exception);
            ThongBao.BaoLoi("Đã xảy ra lỗi ngoài ý muốn trong quá trình xử lý.", e.Exception, MainWindow);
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
