using System;
using System.IO;

namespace NetMap.Services
{
    internal static class Logger
    {
        private static readonly object _sync = new();
        private static readonly string LogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs", "netmap.log");
        private const long MaxLogFileSizeBytes = 5 * 1024 * 1024; // 5MB
        private const int MaxLogFileBackups = 3;

        public static void Log(string message)
        {
            try
            {
                lock (_sync)
                {
                    var dir = Path.GetDirectoryName(LogPath)!;
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    
                    // Check if rotation is needed
                    if (File.Exists(LogPath))
                    {
                        var fileInfo = new FileInfo(LogPath);
                        if (fileInfo.Length > MaxLogFileSizeBytes)
                        {
                            RotateLogFiles();
                        }
                    }
                    
                    File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
                }
            }
            catch
            {
                // Logging must not throw
            }
        }

        private static void RotateLogFiles()
        {
            try
            {
                // Delete oldest backup if it exists
                var oldestBackup = $"{LogPath}.{MaxLogFileBackups}";
                if (File.Exists(oldestBackup))
                {
                    File.Delete(oldestBackup);
                }

                // Rotate existing backups
                for (int i = MaxLogFileBackups - 1; i >= 1; i--)
                {
                    var currentBackup = $"{LogPath}.{i}";
                    var nextBackup = $"{LogPath}.{i + 1}";
                    if (File.Exists(currentBackup))
                    {
                        File.Move(currentBackup, nextBackup, overwrite: true);
                    }
                }

                // Move current log to .1
                if (File.Exists(LogPath))
                {
                    File.Move(LogPath, $"{LogPath}.1", overwrite: true);
                }
            }
            catch
            {
                // Rotation failure should not stop logging
            }
        }
    }
}
