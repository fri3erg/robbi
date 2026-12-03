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

        /// <summary>The whole photo at the largest public size.</summary>
        public static string ForPhoto(int id, Photo p) =>
            Derivative(id, "photo-" + p.ImgId.ToString(CultureInfo.InvariantCulture), p.Src, new[] { 0, 0, p.Width, p.Height });

        /// <summary>
        /// <see cref="ForPhoto"/> without "https://images.tarisio.com/", e.g. "129/129534/photo-452731-1920-462d4a8b.jpg";
        /// null when the photo lacks the data the link needs.
        /// </summary>
        public static string PathForPhoto(int id, Photo p)
        {
            if (p == null || string.IsNullOrEmpty(p.Src) || p.Width <= 0 || p.Height <= 0) return null;
            return ForPhoto(id, p).Substring(Host.Length + 1);
        }

        public static string Slug(string part)
        {
            string slug = Regex.Replace((part ?? "").ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            return slug.Length == 0 ? "photo" : slug;
        }
    }
}
