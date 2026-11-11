using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace AsteTarisio.Core
{
    public class PhotoTarget
    {
        public string Url { get; set; }
        public string FilePath { get; set; }
    }

    public static class PhotoTargets
    {
        public static string LotFolder(string baseDir, int saleId, int lot) =>
            Path.Combine(baseDir, "Foto", saleId.ToString(CultureInfo.InvariantCulture), "Lotto " + lot.ToString(CultureInfo.InvariantCulture));

        /// <summary>One file per photo: Foto\{sale}\Lotto {lot}\{filename as in the wiki line}.</summary>
        public static List<PhotoTarget> For(string baseDir, int saleId, int lot, LotDetail d)
        {
            var result = new List<PhotoTarget>();
            string folder = LotFolder(baseDir, saleId, lot);
            foreach (var p in d.Photos)
            {
                if (string.IsNullOrEmpty(p.Filename) || string.IsNullOrEmpty(p.Src) || p.Width <= 0) continue;
                result.Add(new PhotoTarget { Url = ImageUrls.ForPhoto(d.Id, p), FilePath = Path.Combine(folder, Path.GetFileName(p.Filename)) });
            }
            return result;
        }
    }
}
