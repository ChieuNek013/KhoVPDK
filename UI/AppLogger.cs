#nullable enable
using System;
using System.IO;
using System.Text;

namespace UI
{
    public static class AppLogger
    {
        private static readonly object _lock = new object();
        private static readonly string LogDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VPDK_KhoLuuTru",
            "logs");

        public static void LogError(string context, Exception? ex = null)
        {
            Write("ERROR", context, ex);
        }

        public static void LogWarning(string context, Exception? ex = null)
        {
            Write("WARN", context, ex);
        }

        private static void Write(string level, string context, Exception? ex)
        {
            try
            {
                var sb = new StringBuilder();
                sb.Append('[')
                  .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
                  .Append("] [")
                  .Append(level)
                  .Append("] [User=")
                  .Append(string.IsNullOrEmpty(PhienDangNhap.UserName) ? "-" : PhienDangNhap.UserName)
                  .Append("] ")
                  .AppendLine(context);

                if (ex != null)
                {
                    sb.AppendLine(ex.ToString());
                }

                string filePath = Path.Combine(LogDir, $"ui-{DateTime.Now:yyyyMMdd}.log");
                lock (_lock)
                {
                    Directory.CreateDirectory(LogDir);
                    File.AppendAllText(filePath, sb.ToString(), Encoding.UTF8);
                }
            }
            catch
            {
            }
        }
    }
}
