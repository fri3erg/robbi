using System;
using System.Collections.Generic;

namespace AsteTarisio.Core
{
    public class Catalog
    {
        public int SaleId { get; set; }
        public string Title { get; set; }

        /// <summary>The catalog page as downloaded, for the local copy that is photographed.</summary>
        public string PageHtml { get; set; }
        public string CurrencySymbol { get; set; }
        public bool IsActive { get; set; }

        /// <summary>A T2 sale (Tarisio's trade auctions), whose pages live under catalog-t2.</summary>
        public bool IsT2 { get; set; }

        public string Url => CatalogInput.CatalogUrl(SaleId, IsT2);

        /// <summary>The sale's own name, e.g. "October 2026".</summary>
        public string SaleName { get; set; }

        public string City { get; set; }

        /// <summary>Bidding opens / ends (the sale's local time).</summary>
        public DateTime? StartDate { get; set; }

        public DateTime? EndDate { get; set; }

        /// <summary>The site's PDF catalogue and its corrections (null when the sale has none).</summary>
        public string CatalogPdf { get; set; }

        public string AddendaPdf { get; set; }

        public List<CatalogLot> Lots { get; set; } = new List<CatalogLot>();
    }

    public class CatalogLot
    {
        public int Lot { get; set; }
        public int Id { get; set; }
        public string Desc { get; set; }
        public int BidCount { get; set; }
        public double? Hammer { get; set; }
        public double? BuyerPremium { get; set; }
        public double? CurBid { get; set; }
        public double? OpeningBid { get; set; }
        public bool Unsold { get; set; }
        public bool Withdrawn { get; set; }
        public int NPhotos { get; set; }

        /// <summary>The line under the title on the site, e.g. "By Peter Benedek, 1997.".</summary>
        public string Label { get; set; }

        public double? LowEst { get; set; }
        public double? HighEst { get; set; }

        /// <summary>The catalog card's photo: derivative part, source path and crop box.</summary>
        public string ThumbPart { get; set; }

        public string ThumbSrc { get; set; }
        public int[] ThumbBbox { get; set; }
    }

    public class LotDetail
    {
        public int Id { get; set; }
        public List<Photo> Photos { get; set; } = new List<Photo>();
        public List<Bid> Bids { get; set; } = new List<Bid>();

        /// <summary>Certificates and letters shown with the lot, saved next to its photos.</summary>
        public List<LotDocument> Documents { get; set; } = new List<LotDocument>();
    }

    public class LotDocument
    {
        /// <summary>The site's file name, e.g. "136922_Gadda_cert.jpg".</summary>
        public string File { get; set; }

        /// <summary>Full-size image on images.tarisio.com (a signed link that expires a few days after the sale goes offline).</summary>
        public string Src { get; set; }
    }

    public class Photo
    {
        public string Filename { get; set; }
        public string Src { get; set; }
        public long ImgId { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
    }

    public class Bid
    {
        public string Bidder { get; set; }
        public double Amount { get; set; }
        public DateTime Date { get; set; }
    }
}
