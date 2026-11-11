using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace AsteTarisio.Core
{
    /// <summary>Technical details for us, in Risultati\log.txt. Never shown to Rob.</summary>
    public static class Log
    {
        private static readonly object Gate = new object();

        public static void Write(string baseDir, string message)
        {
            try
            {
                string dir = Path.Combine(baseDir, "Risultati");
                Directory.CreateDirectory(dir);
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + message + Environment.NewLine;
                lock (Gate) File.AppendAllText(Path.Combine(dir, "log.txt"), line, new UTF8Encoding(false));
            }
            catch
            {
                // Logging must never break the app.
            }
        }
    }
}
