using System;
using System.Globalization;

namespace AsteTarisio.Core
{
    /// <summary>Reads https://tarisio.com/api/lot/{sale}/{lot} JSON.</summary>
    public static class LotParser
    {
        public static LotDetail Parse(string json)
        {
            var root = Json.Parse(json);
            var lot = root.Obj("lot");
            var detail = new LotDetail { Id = lot.Int("id") ?? 0 };

            foreach (var p in root.Arr("photos"))
            {
                detail.Photos.Add(new Photo
                {
                    Filename = p.Str("filename"),
                    Src = p.Str("src"),
                    ImgId = p.Long("img_id") ?? 0,
                    Width = p.Int("width") ?? 0,
                    Height = p.Int("height") ?? 0,
                });
            }

            foreach (var doc in root.Obj("certImages").Arr("images"))
            {
                string src = CatalogInput.TrustedSiteUrl(doc.Str("src"));
                string file = SafeName(doc.Str("file"));
                if (src != null && file != null) detail.Documents.Add(new LotDocument { File = file, Src = src });
            }

            foreach (var b in root.Arr("bids"))
            {
                detail.Bids.Add(new Bid
                {
                    Bidder = b.Str("bidder") ?? "",
                    Amount = b.Dbl("amount") ?? 0,
                    Date = DateTime.ParseExact(b.Str("date"), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                });
            }
            return detail;
        }

        /// <summary>The bare file name, without any folder part or characters Windows refuses; null if nothing is left.</summary>
        private static string SafeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string bare = name.Substring(Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\')) + 1).Trim();
            foreach (char ch in System.IO.Path.GetInvalidFileNameChars()) bare = bare.Replace(ch.ToString(), "");
            bare = bare.Trim('.', ' ');
            return bare.Length == 0 ? null : bare;
        }
    }
}
