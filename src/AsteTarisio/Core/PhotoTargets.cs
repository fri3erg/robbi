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
        /// <summary>{photo folder}\{sale}: the sale's lot folders and its PDFs.</summary>
        public static string SaleFolder(string photoRoot, int saleId) =>
            Path.Combine(photoRoot, saleId.ToString(CultureInfo.InvariantCulture));

        public static string LotFolder(string photoRoot, int saleId, int lot) =>
            Path.Combine(SaleFolder(photoRoot, saleId), "Lotto " + lot.ToString(CultureInfo.InvariantCulture));

        /// <summary>One file per photo: {photo folder}\{sale}\Lotto {lot}\{file name on the site}.</summary>
        public static List<PhotoTarget> For(string photoRoot, int saleId, int lot, LotDetail d)
        {
            var result = new List<PhotoTarget>();
            string folder = LotFolder(photoRoot, saleId, lot);
            foreach (var p in d.Photos)
            {
                if (string.IsNullOrEmpty(p.Filename) || string.IsNullOrEmpty(p.Src) || p.Width <= 0) continue;
                result.Add(new PhotoTarget { Url = ImageUrls.ForPhoto(d.Id, p), FilePath = Path.Combine(folder, Path.GetFileName(p.Filename)) });
            }
            return result;
        }
    }
}
