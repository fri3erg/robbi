# Aste Tarisio: design

Date: 2026-11-11

## Why this exists

Rob is an elderly violin maker who keeps a personal wiki of Tarisio auction results. For years a small Java
program (in `Tarisio.zip`, source in `Tarisio/src/net/robi/`) turned a Tarisio auction page into a block of
wiki text: every lot with its maker, number of bids, hammer price, price with premium, the names of every
photo, and the full bid history. Tarisio rebuilt its site (Next.js, behind Cloudflare), the old program's
HTML scraping broke, and Rob lost his archiving routine. His letter explaining what he lost is in
`Tarisio/dev/email.txt` inside the zip.

This app replaces that Java program, and adds one feature: downloading the photos of lots he chooses, at the
best quality the public site offers, into a tidy folder tree.

Rob is not comfortable with technology. Success means: he double-clicks one file, pastes an address, ticks a
few lots, presses one button, waits, and pastes the text into his wiki exactly as before.

## Goals

- A single Windows `.exe`, no installer, nothing to install first. Copy the folder, double-click, it runs.
- Input: a Tarisio catalog URL such as `https://tarisio.com/auctions/catalog/3253`, or just the number `3253`.
- Output the wiki text in **the same format the old program produced** (see "Text output format" below), so
  Rob's wiki and habits keep working.
- Let Rob tick lots whose photos he wants, and download those photos at the largest public size, into
  `Foto\<catalog>\Lotto <n>\` next to the exe.
- Be gentle with the site: one request at a time, with pauses, and back off when the site pushes back.
- Everything Rob sees is in Italian.
- A violin-workshop look ("Bottega", details below) with an f-hole "varnish" progress loader.

## Non-goals

- No login, no account features, no access to anything beyond what an anonymous visitor sees. Rob asked
  whether the original full-resolution files could be obtained by pretending to be an admin; we said no and he
  knows. The public 1920 px derivative is the ceiling.
- No scraping of the whole archive or of many catalogs at once. One catalog per run.
- No automatic scheduling, no background service, no auto-update.
- No installer, no settings screen.

## Anti-goals (would be a failure even if it technically works)

- Hammering the site: parallel downloads, no pauses, or retry storms that get the IP or the program blocked.
- Changing the text format so that Rob's wiki pages come out differently from before.
- Anything that needs Rob to install a runtime, open a terminal, or read an English error message.
- Photo files named or nested differently from the agreed layout (Rob must be able to find lot 25 by eye).

## Constraints

- Target: Windows 10/11 (Rob has a new PC).
- Builder's machine has the .NET 9 SDK, no Visual Studio. The machine is slow; prefer plain unit tests over
  anything that needs the app running (see the user's global CLAUDE.md).
- Commit and push to `origin` (`github.com/fri3erg/robbi`) in batches as the work progresses.

## Decided: technology

- **C# + WPF (XAML)**, as the user asked.
- **My call:** target **.NET Framework 4.8**, which ships with Windows 10 (1903+) and 11. This gives a single
  small `.exe` that needs nothing installed. Build it with the .NET SDK using an SDK-style project and the
  `Microsoft.NETFramework.ReferenceAssemblies` package (build-time only). Avoid third-party runtime DLLs so the
  exe stays one file: JSON can be read with built-in `System.Runtime.Serialization.Json` /
  `System.Web.Extensions` `JavaScriptSerializer`, or with a small hand-written reader. `HttpClient` and `SHA256`
  are in the framework. If a dependency truly can't be avoided, embedding it in the exe is acceptable.
  (The fallback, if .NET Framework becomes a blocker: .NET 8/9 self-contained single-file, which is about 70 MB
  but also needs no install.)

## What the site looks like now (researched 2026-11-11)

All of this was verified with plain HTTP requests from a normal desktop browser User-Agent; Cloudflare did
not challenge them. No headless browser is needed.

### Catalog page: `https://tarisio.com/auctions/catalog/{saleId}`

- One HTML page lists **every** lot of the sale (184 for sale 3253, 124 for 3240).
- The data lives in the Next.js streamed payload: `<script>self.__next_f.push([1,"…"])</script>` chunks.
  Concatenate the string parts (each is a JSON string literal; unescape it) and the result contains JSON
  objects. The lots are an array under `"lots":[{"lot":1,"unnumbered":false,"id":137307,…}, …]`.
- Useful lot fields: `lot` (lot number), `id` (property id, used in photo paths), `desc` (e.g. "A cello bow by
  Louis Morizot frères"), `title` ("by Louis Morizot frères"), `bidCount`, `hammer` (number or null),
  `buyerPremium` (number or null), `curBid`, `status` ("open", "sold", …), `unsold` (true for lots sold in the
  post-auction "Unsold Lots" phase), `withdrawn`, `nPhotos`, `lowEst`/`highEst`, `currency`.
- The page `<title>` is e.g. `Tarisio - October 2026 - London - Fine Instruments &amp; Bows`.
- An unknown sale id returns HTTP 404 with title "Tarisio - Sale not available".
- **Catalogs disappear after the post-view period** (`sale.postviewDays` = 30, `sale.postviewEnd`). The
  October 2026 Berlin sale that produced `result/result.txt` (ended 1 Oct) already returns 404, so it can't be
  used as a byte-for-byte golden test. Use sale 3240 (London, available until about late November 2026) for
  fixtures, and save them into the repo early. In the app, a 404 gets a plain Italian message saying the
  catalog is no longer online (Tarisio removes it about a month after the auction), so Rob knows to run the app
  within that month.

### Lot data: `https://tarisio.com/api/lot/{saleId}/{lotNo}`

The site's own lot page calls this. It returns clean JSON (one request per lot) with keys
`parts, views, provenanceOwners, certImages, vatLegend, prevLot, nextLot, unsoldOnly, renderedAt, sale, lot,
photos, maker, record, documents, dendro, bidProxyRecorded, bids`.

- `sale`: `saleId, name ("November 2026"), city ("New York"), typeName ("Fine"), currency, currencySymbol ("$"),
  timezone, state ("active"…), lotCount, …`. Note: per-lot `currencySymbol` in the catalog shows "$$" for USD;
  use the sale-level symbol.
- `photos`: `[{part:"tip", label:"Tip", filename:"l137259tip.jpg", src:"/photos/137/137259/l137259tip.jpg",
  img_id, width:2300, height:690, standard:true}, …]`. **`filename` is the old-style photo name** Rob's wiki
  uses.
- `views`: what the gallery shows. Two kinds:
  - part views: `{partId, part:"tip", imguri:"/photos/…/l137259tip.jpg", bbox:"0,0,2300,690", whole:false}`
  - whole views: `{whole:true, imgId, src, width, height, …}`
- `bids`: `[{bidder:"Krish", proxy:false, amount:2000, date:"2026-11-03 23:14:23", postUnsold:false}, …]` in
  chronological order.

### Photo URLs (public derivatives on `images.tarisio.com`)

The old `tarisio.com/photos/...` paths now return 404. The browser builds derivative URLs itself; the logic is
in the site's JS (chunk `2288-…js`, module "TarisioDerivatives"). Reimplemented and checked against three real
URLs:

```
srcsetFor(id, part, src, bbox):
  bboxWidth = x2 - x1                       (bbox "x1,y1,x2,y2")
  tiers     = thumb 152/q74, card 340/q74, w960 960/q82, w1920 1920/q72   (jpg quality)
  width     = min(tierWidth, bboxWidth)
  key       = sha256( src + "|" + "x1,y1,x2,y2" + "|" + width + "|" + quality + "|" + "jpg" )
  hash      = first 4 bytes of key as lowercase hex (8 chars)
  slug      = part lowercased, runs of non [a-z0-9] → "-", trimmed of "-" (empty → "photo")
  url       = https://images.tarisio.com/{floor(id/1000)}/{id}/{slug}-{width}-{hash}.jpg
```

- Part views: `part` = the view's `part`, `src` = `imguri`, bbox = the view's `bbox`.
- Whole views: `part` = `"photo-" + imgId`, `src` = the view's `src`, bbox = `0,0,width,height`.
- Example: `/photos/137/137307/l137307tip.jpg|0,0,2300,690|1920|72|jpg` → `b117259b` →
  `https://images.tarisio.com/137/137307/tip-1920-b117259b.jpg` (verified, downloads a 1920×576 JPEG).
- **The largest public size is the 1920 tier.** A computed URL for full width (2300) returned 403. Always
  download the w1920 jpg (which is smaller when the original is narrower than 1920).

## Text output format (must match the old program)

Reference: `result/result.txt` and `example.txt` (old output for an October 2026 Berlin sale) and
`Instrument.toString()` / `Result.toString()` in the old Java source. UTF-8 without BOM, `\n` line endings,
tabs as shown.

```
{auction title}
{catalog URL}
*{lot} {DESCRIPTION WITH [[Maker Name]]}\t{bidCount}\t{hammer}\t{hammer incl. premium}
{property id}\t{filename};{filename};…;<br>
{{Hidden|
BID HISTORY:|
<pre>
Date & Time\tBidder ID\tAmount
{Mon d HH:mm}\t{bidder}\t{amount}
…
</pre>
}}
(blank line)
```

Details:

- **Auction title:** like the old `October 2026 Berlin Fine Instruments & Bows`, i.e. `{sale name} {city}
  {typeName} Instruments & Bows`. Take it from the page title minus the "Tarisio - " prefix and the " - "
  separators, HTML-decoded.
- **Second line:** the catalog URL Rob entered, normalized to `https://tarisio.com/auctions/catalog/{saleId}`.
- **Description:** the old site gave upper-case descriptions and the old code wrapped the maker in `[[…]]`,
  e.g. `A CELLO BY [[Mario Bedocchi]], REGGIO EMILIA, 1922`. Produce the same: upper-case the description, find
  the maker with the old rule (`Instrument.getElaboratedDescription()`: text after "by " or "made for " up to
  the next comma, else " for", else "(unsold", else end), and **case the maker exactly as the old code did**:
  Apache `WordUtils.capitalizeFully` on the upper-cased name (split on whitespace only; first letter of each
  word upper, rest lower). Decided by the user so existing wiki links keep matching, quirks included:
  `[[Émile-françois Ouchard]]`, `[[Charles Jean-baptiste Collin-mézin Iii]]`, `[[Louis Morizot Frères]]`.
  Don't use `maker.name`'s casing.
- **Unsold-phase lots:** when `unsold` is true, append ` (Unsold Lots)` to the description, as the old output
  did (`*25 A VIOLA BY [[Paul Blanchard]], LYON, 1883 (Unsold Lots)`). Checked on sale 3240: `unsold` is true
  for *every* lot that went to the Unsold Lots phase, both those sold there (`status:"sold"`, hammer set; 16
  lots) and those that never sold (`status:"unsold"`, hammer null; 22 lots). Both get the suffix, which matches
  the old output (it has the suffix on 0-bid lots with `-` premium).
- **Prices:** sale currency symbol + thousands separators, e.g. `€3,250`. Hammer = `hammer`; incl. premium =
  `hammer + buyerPremium`. When there is no hammer, print `curBid` if set (highest bid, reserve not met: old
  lot 30, `4\t€27,500\t-`), else `openingBid` (old lot 12, `0\t€8,000\t-`), and `-` for the premium column.
  This rule is inferred from the old output; the site itself no longer shows a price on unsold cards.
- **Withdrawn lots:** copy the old output's shape (`*58 WITHDRAWN\t0\t\t` then a lone `<br>`).
- **Bids:** include every bid the API returns, proxy bids too, in the order given (the old history did).
- **Photo line:** the property `id`, a tab, then each `photos[].filename` followed by `;`, then `<br>`. If a
  lot has no photos, the line is just `<br>` (as in the old code). **Each filename once.** The old program
  listed every name twice because of a scraping bug; the user decided to drop the duplication (same for
  `allret.txt`: one line per photo).
- **Bid dates:** `2026-11-04 11:55:54` → `Nov 4 11:55` (English month abbreviation, day without leading zero,
  24-hour time), matching the old `Sep 22 11:01`. Keep the site's time zone as given; don't convert.
- **No bids:** omit the whole `{{Hidden|…}}` block, as the old code did.
- Lots in lot-number order.

`allret.txt` (old "allret" file): one line per photo of every lot,
`{DESCRIPTION WITH [[Maker]]} - {auction title}: {1920 image URL}`.

## The app (Italian UI)

### Window, top to bottom

1. Title "Aste Tarisio" with a small subtitle "Raccolta offerte e fotografie dei lotti".
2. Text box for the catalog address (accepts a full URL or just the number) and a **Carica catalogo** button.
3. Sale heading, e.g. "October 2026 · London · 124 lotti".
4. **Seleziona tutti / Nessuno** buttons and a hint "Spunta i lotti di cui vuoi le foto".
5. A list/table of lots: checkbox (photos wanted), Lotto, Descrizione, Offerte, Aggiudicazione, number of
   photos. Nothing ticked at the start.
6. Buttons: **Avvia** (create text + download photos), **Copia testo**, **Apri cartella foto**, **Ferma**
   (stops the run; disabled when idle).
7. The progress area: the f-hole loader, percentage, and a plain Italian status line, e.g. "Foto 19 di 50
   (lotto 2) · prossima tra 7 secondi".

### Flow

1. **Carica catalogo:** one request for the catalog page, fills the lot list.
2. **Avvia:**
   - Stage 1, text: one `/api/lot/{sale}/{lot}` request per lot, for all lots, paced (see below). When it's
     done, write `Risultati\{saleId}\result.txt` and `allret.txt`, and enable **Copia testo** (copies
     `result.txt` to the clipboard). Keep the lot JSON in memory for stage 2.
   - Stage 2, photos: for ticked lots only, download each lot's views at the 1920 tier to
     `Foto\{saleId}\Lotto {n}\{filename}`, where `filename` is the matching `photos[].filename` (so the files
     match the names in the wiki line). If a view has no matching filename, my call: name it from the URL's last
     segment.
   - Rob can start with nothing ticked; then only stage 1 runs.
3. **Apri cartella foto:** opens `Foto\{saleId}` (or `Foto\` if it doesn't exist yet) in Explorer.

All folders are next to the exe (`AppDomain.CurrentDomain.BaseDirectory`), created as needed.

### Pacing and politeness

- Strictly one request at a time.
- My call: lot data requests 3–5 s apart (random); photos 6–10 s apart (random). A 184-lot catalog's text then
  takes around 12 minutes; that's fine, Rob runs it after the auction closes and is in no hurry.
- On 429/503/other 5xx or a timeout: wait (start at ~60 s, grow), retry a few times, and say so in Italian
  ("Il sito chiede una pausa, riprovo tra un minuto"). On repeated failure, skip that lot or photo, carry on,
  and list what was skipped at the end.
- Send a normal desktop browser User-Agent and a `Referer` of the catalog/lot page, as a browser would.

### Rob-proofing (my calls)

- Re-running the same catalog skips photos already on disk, so an interrupted run picks up where it stopped.
- If the catalog is still live (`sale.state` = "active"), hammer will be null. Rob runs it after close, so
  just write the current bid and add a one-line Italian warning in the app ("Asta ancora aperta: i prezzi non
  sono definitivi"). Don't change the file format.
- Errors appear as short Italian messages in the window, never stack traces or English text. Log technical
  details to `Risultati\log.txt` for us.
- Window is resizable; text is large enough for an older reader (≥ 14 px body).

## Look: "Bottega" (chosen from mockups)

- Warm varnished maple and amber: cream parchment background (`#f4ead6`–`#efe2c6`), dark brown text
  (`#3b2414`), title colour `#7a3b12`, primary buttons a brown-amber gradient (`#a0521d` → `#7a3b12`) with cream
  text, secondary buttons cream with a brown border. Serif type (Georgia or similar). A treble clef or similar
  small musical mark next to the title.
- Alternating lot rows lightly tinted amber.
- **Loader "Vernice":** a tall violin f-hole cut out of light maple; amber varnish (`#d68a2c`) rises inside it
  with a gently moving surface; the fill level = overall progress. Calm, nothing vibrating. Shown next to the
  percentage and status line. The mockup's f-hole shape was rough; the builder should draw a proper f-hole
  (upper and lower round eyes, the long S body, the two nicks in the middle) as a WPF path.
- Mockups: `.superpowers/brainstorm/*/content/look.html` (option A) and `loader-v2.html` (option 3). They're
  local and not committed.

## Testing

- Plain unit tests (no network, no running app) for: catalog payload parsing, lot JSON parsing, description
  upper-casing and `[[maker]]` wrapping, price and date formatting, the full `result.txt` rendering, the image
  URL/hash function (use the three verified examples: `tip-1920-b117259b`, `tip-960-7e10b6e3`,
  `frog-1920-cecc638e` for id 137307, bbox `0,0,2300,690`), and the folder/file naming.
- Use saved copies of a real catalog page and a few real `/api/lot` responses as test fixtures (fetch them
  once, slowly, during the build: at least one finished sale such as 3240, including a sold lot, an
  unsold-phase lot, and a lot with no bids if one exists).
- A single manual end-to-end check on a real finished catalog at the end, with photos for one or two lots.

## Left to the builder

- Project layout, how to split logic from UI, JSON parsing approach, test framework (it must run on this
  machine via `dotnet test`).
- Exact pacing numbers within the stated spirit, retry counts.
- Exact visual details within the Bottega description; the exe icon (a violin or f-hole).
