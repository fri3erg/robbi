using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AsteTarisio.Core
{
    /// <summary>
    /// Public photo derivatives on images.tarisio.com, computed exactly as the site's own
    /// "TarisioDerivatives" script does. 1920 px (quality 72) is the largest public size.
    /// </summary>
    public static class ImageUrls
    {
        public const string Host = "https://images.tarisio.com";

        public static string Derivative(int id, string part, string src, int[] bbox, int tierWidth = 1920, int quality = 72)
        {
            int bboxWidth = bbox[2] - bbox[0];
            int width = Math.Min(tierWidth, bboxWidth);
            string key = src + "|" + string.Join(",", bbox.Select(v => v.ToString(CultureInfo.InvariantCulture))) + "|"
                         + width.ToString(CultureInfo.InvariantCulture) + "|" + quality.ToString(CultureInfo.InvariantCulture) + "|jpg";
            string hash;
            using (var sha = SHA256.Create())
            {
                var digest = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
                hash = string.Concat(digest.Take(4).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
            }
            return Host + "/" + (id / 1000).ToString(CultureInfo.InvariantCulture) + "/" + id.ToString(CultureInfo.InvariantCulture)
                   + "/" + Slug(part) + "-" + width.ToString(CultureInfo.InvariantCulture) + "-" + hash + ".jpg";
        }

        /// <summary>The site's sizes, smallest first: (width, JPEG quality).</summary>
        private static readonly (int Width, int Quality)[] Tiers = { (152, 74), (340, 74), (960, 82), (1920, 72) };

        /// <summary>
        /// The largest size the site serves for a picture this wide. The site lists its sizes smallest first and
        /// drops a size whose width repeats an earlier one, so a photo 960 px wide or narrower is only served at
        /// the w960 quality (the 1920 link for it returns 403).
        /// </summary>
        public static (int Width, int Quality) LargestTier(int bboxWidth)
        {
            foreach (var t in Tiers)
                if (bboxWidth <= t.Width) return t;
            return Tiers[Tiers.Length - 1];
        }

        /// <summary>The whole photo at the largest public size.</summary>
        public static string ForPhoto(int id, Photo p)
        {
            var (tier, quality) = LargestTier(p.Width);
            return Derivative(id, "photo-" + p.ImgId.ToString(CultureInfo.InvariantCulture), p.Src, new[] { 0, 0, p.Width, p.Height }, tier, quality);
        }

        /// <summary>The folder part of every photo link of an item: "129/129534/".</summary>
        public static string Folder(int id) =>
            (id / 1000).ToString(CultureInfo.InvariantCulture) + "/" + id.ToString(CultureInfo.InvariantCulture) + "/";

        /// <summary>
        /// <see cref="ForPhoto"/> without the host and folder, e.g. "photo-452731-1920-462d4a8b.jpg";
        /// null when the photo lacks the data the link needs.
        /// </summary>
        public static string NameForPhoto(int id, Photo p)
        {
            if (p == null || string.IsNullOrEmpty(p.Src) || p.Width <= 0 || p.Height <= 0) return null;
            return ForPhoto(id, p).Substring(Host.Length + 1 + Folder(id).Length);
        }

        /// <summary>The 340 px card picture the catalog page shows for a lot; null without thumbnail data.</summary>
        public static string Thumbnail(CatalogLot lot)
        {
            if (lot == null || string.IsNullOrEmpty(lot.ThumbSrc) || lot.ThumbBbox == null) return null;
            int width = lot.ThumbBbox[2] - lot.ThumbBbox[0];
            if (width <= 0) return null;
            var (tier, quality) = LargestTier(Math.Min(width, 340));
            return Derivative(lot.Id, lot.ThumbPart, lot.ThumbSrc, lot.ThumbBbox, tier, quality);
        }

        public static string Slug(string part)
        {
            string slug = Regex.Replace((part ?? "").ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            return slug.Length == 0 ? "photo" : slug;
        }
    }
}
