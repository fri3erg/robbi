using System;
using System.IO;

namespace AsteTarisio.Core
{
    /// <summary>
    /// Where the program keeps Risultati, settings and photos. Normally next to the exe; when Windows or an antivirus
    /// won't let the program write there, a folder of its own under the user's local app data.
    /// </summary>
    public static class DataFolder
    {
        public static string Choose(string exeDir, string localAppData)
        {
            if (CanWrite(exeDir)) return exeDir;
            try
            {
                string fallback = Path.Combine(localAppData, "AsteTarisio");
                Directory.CreateDirectory(fallback);
                return fallback;
            }
            catch (Exception)
            {
                return exeDir; // nothing better: the run keeps the text in the window
            }
        }

        /// <summary>True when a file can be created (and removed) in "Risultati" under the folder.</summary>
        public static bool CanWrite(string dir)
        {
            try
            {
                string results = Path.Combine(dir, "Risultati");
                bool existed = Directory.Exists(results);
                Directory.CreateDirectory(results);
                string probe = Path.Combine(results, "prova-" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                if (!existed) Directory.Delete(results);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
