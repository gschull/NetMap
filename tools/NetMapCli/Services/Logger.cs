using System;
using System.IO;

namespace NetMapCli.Services
{
    internal static class Logger
    {
        private static readonly object _sync = new();
        private static readonly string LogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs", "netmap-cli.log");

        public static void Log(string message)
        {
            try
            {
                lock (_sync)
                {
                    var dir = Path.GetDirectoryName(LogPath)!;
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
                }
            }
            catch { }
        }
    }
}
