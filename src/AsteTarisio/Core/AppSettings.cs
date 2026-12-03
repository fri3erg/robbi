using System;
using System.IO;
using System.Text;

namespace AsteTarisio.Core
{
    /// <summary>Choices Rob makes once, kept in impostazioni.txt next to the program.</summary>
    public class AppSettings
    {
        public const string FileName = "impostazioni.txt";
        private const string PhotoFolderKey = "cartella_foto";

        private readonly string _dir;
        private string _photoFolder;

        private AppSettings(string dir) => _dir = dir;

        /// <summary>Where photos and the sale's PDFs go: the chosen folder, or "Foto" next to the program.</summary>
        public string PhotoFolder
        {
            get => string.IsNullOrWhiteSpace(_photoFolder) ? Path.Combine(_dir, "Foto") : _photoFolder;
            set => _photoFolder = value;
        }

        public static AppSettings Load(string dir)
        {
            var s = new AppSettings(dir);
            try
            {
                string path = Path.Combine(dir, FileName);
                if (!File.Exists(path)) return s;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    if (line.Substring(0, eq).Trim() == PhotoFolderKey) s._photoFolder = line.Substring(eq + 1).Trim();
                }
            }
            catch (Exception e)
            {
                Log.Write(dir, "Settings unreadable: " + e.Message);
            }
            return s;
        }

        public void Save()
        {
            File.WriteAllText(Path.Combine(_dir, FileName), PhotoFolderKey + "=" + (_photoFolder ?? "") + "\r\n", new UTF8Encoding(false));
        }
    }
}
