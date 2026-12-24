using System;
using System.IO;

namespace Dreams.Core
{
    /// <summary>One small text file, so that no error is swallowed without a trace.</summary>
    public static class Log
    {
        private static readonly object Gate = new object();
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dreams Software Collection");

        public static void Error(string where, Exception ex) => Write(where + ": " + ex);

        public static void Write(string text)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Folder);
                    var file = new FileInfo(Path.Combine(Folder, "log.txt"));
                    if (file.Exists && file.Length > 512 * 1024) file.Delete();
                    File.AppendAllText(file.FullName, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}{Environment.NewLine}");
                }
            }
            catch (IOException) { }                 // A log that cannot be written must not stop the app
            catch (UnauthorizedAccessException) { }
        }
    }
}
