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
    }
}
