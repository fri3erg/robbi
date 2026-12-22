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
        /// <summary>{photo folder}\Tarisio {sale}: the sale's lot folders and its PDFs.</summary>
        public static string SaleFolder(string photoRoot, Catalog c) =>
            Path.Combine(photoRoot, CatalogDocs.SaleFolderName(c));

        public static string LotFolder(string photoRoot, Catalog c, int lot) =>
            Path.Combine(SaleFolder(photoRoot, c), "Lotto " + lot.ToString(CultureInfo.InvariantCulture));

        /// <summary>
        /// The name with a picture extension (.jpg, .jpeg; also .pdf for documents), adding ".jpg" otherwise, so a name
        /// from the site can never make Rob's double-click run something. The download must match the extension.
        /// </summary>
        public static string SafeExtension(string name, bool allowPdf)
        {
            string ext = Path.GetExtension(name ?? "").ToLowerInvariant();
            bool ok = ext == ".jpg" || ext == ".jpeg" || (allowPdf && ext == ".pdf");
            return ok ? name : name + ".jpg";
        }

        /// <summary>One file per photo and per certificate: {photo folder}\Tarisio {sale}\Lotto {lot}\{file name on the site}.</summary>
        public static List<PhotoTarget> For(string photoRoot, Catalog c, int lot, LotDetail d)
        {
            var result = new List<PhotoTarget>();
            string folder = LotFolder(photoRoot, c, lot);
            foreach (var p in d.Photos)
            {
                if (string.IsNullOrEmpty(p.Filename) || string.IsNullOrEmpty(p.Src) || p.Width <= 0) continue;
                result.Add(new PhotoTarget { Url = ImageUrls.ForPhoto(d.Id, p), FilePath = Path.Combine(folder, SafeExtension(Path.GetFileName(p.Filename), false)) });
            }
            // Certificates and letters go in the same folder: Rob wants every document of a lot he ticks.
            foreach (var doc in d.Documents)
                result.Add(new PhotoTarget { Url = doc.Src, FilePath = Path.Combine(folder, SafeExtension(doc.File, true)) });
            return result;
        }
    }
}
