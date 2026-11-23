using System;
using System.IO;

namespace LOA.Services
{
    /// <summary>
    /// LOA's own log file. Every line carries a level and the system name, e.g.
    /// <c>12:00:01.250 [WARN] [Events] Skipped loa:bad_event: unknown effect 'foo'</c>.
    /// Logging never throws: a failed write is dropped.
    /// </summary>
    public static class LoaLog
    {
        private static readonly object Gate = new object();
        private static string? _path;

        /// <summary>Starts a fresh log at <paramref name="path"/>, replacing the last session's.</summary>
        public static void Initialize(string path)
        {
            lock (Gate)
            {
                _path = path;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllText(path, string.Empty);
                }
                catch (Exception)
                {
                    _path = null;
                }
            }
        }

        public static void Info(string system, string message) => Write("INFO", system, message);

        public static void Warn(string system, string message) => Write("WARN", system, message);

        public static void Error(string system, string message, Exception? exception = null) =>
            Write("ERROR", system, exception == null ? message : message + Environment.NewLine + exception);

        private static void Write(string level, string system, string message)
        {
            lock (Gate)
            {
                if (_path == null)
                {
                    return;
                }

                try
                {
                    File.AppendAllText(_path, $"{DateTime.Now:HH:mm:ss.fff} [{level}] [{system}] {message}{Environment.NewLine}");
                }
                catch (Exception)
                {
                    // Never let logging break the game.
                }
            }
        }
    }
}
