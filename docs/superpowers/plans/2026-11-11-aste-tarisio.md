# Aste Tarisio Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A single small Windows exe (WPF, Italian UI) that turns a Tarisio catalog into Rob's old wiki text and downloads 1920 px photos of the lots he ticks, slowly and politely.

**Architecture:** One WinExe project. Pure logic lives in `src/AsteTarisio/Core/` (no WPF types, unit-tested); UI lives in `src/AsteTarisio/Ui/` and `MainWindow`. The test project references the exe project directly. Data comes from the catalog page's Next.js payload (one request) and `/api/lot/{sale}/{lot}` (one request per lot); photo URLs are computed with the site's own derivative formula.

**Tech Stack:** C# (LangVersion latest), WPF, .NET Framework 4.8 via `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3, xunit 2.9.2 + `xunit.runner.visualstudio` 2.8.2 + `Microsoft.NET.Test.Sdk` 17.11.1. No runtime NuGet packages.

**Spec:** `docs/superpowers/specs/2026-11-11-aste-tarisio-design.md`

## Global Constraints

- Target `net48`, `OutputType` `WinExe`, `UseWPF` true, `AssemblyName` `AsteTarisio`, root namespace `AsteTarisio`. No runtime dependency DLLs next to the exe. Do NOT reference `System.Web.Extensions` (breaks the XAML build, verified); JSON is parsed by our own `Core/Json.cs`.
- Everything the user sees is Italian. No English, no stack traces in the window.
- Output files: UTF-8 **without BOM**, `\n` line endings.
- Folders next to the exe (`AppDomain.CurrentDomain.BaseDirectory`): `Risultati\{saleId}\result.txt`, `Risultati\{saleId}\allret.txt`, `Risultati\log.txt`, `Foto\{saleId}\Lotto {lot}\{filename}`.
- One HTTP request at a time. Lot requests 3–5 s apart, photo requests 6–10 s apart (random). User-Agent `Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36`; `Referer` = catalog URL.
- Photos: always the w1920 jpg tier (quality 72), width capped at the bbox width. Never request other sizes.
- Maker casing copies the old `WordUtils.capitalizeFully`. Photo line lists each filename once.
- Machine is slow: plain unit tests; test command `dotnet test tests/AsteTarisio.Tests` (≈10 s); run a single class with `--filter FullyQualifiedName~ClassName`. Never two builds at once.
- Commit after every task; `git push` after Tasks 3, 6, 8, 10.

## Review Focus

1. **Catalog no longer online (404 / "Sale not available")**: Rob gets "Questo catalogo non è più online: Tarisio lo toglie circa un mese dopo l'asta." → test in Task 7 (`Runner` load maps 404 to `CatalogGoneException`).
2. **Input typed loosely** (spaces, `http://`, trailing slash, a lot URL `…/auctions/lot/3240/5`, just `3240`, garbage) → sale id or a friendly error. Test in Task 2.
3. **Site pushes back mid-run (429/503/timeout)**: wait and retry, then skip and continue; text still written with what was gathered; skipped list shown. Test in Task 6.
4. **Re-run after interruption**: photos already on disk are skipped without a request. Test in Task 7.
5. **Lot with odd data**: no photos, no bids, withdrawn, no "by " in the description, a description containing "for" inside the maker name, unsold with no bids. Tests in Task 4.

---

### Task 1: Solution skeleton + fixtures

**Files:**
- Create: `AsteTarisio.sln`, `src/AsteTarisio/AsteTarisio.csproj`, `src/AsteTarisio/App.xaml(.cs)`, `src/AsteTarisio/MainWindow.xaml(.cs)` (empty window titled "Aste Tarisio"), `tests/AsteTarisio.Tests/AsteTarisio.Tests.csproj`, `tests/AsteTarisio.Tests/SmokeTests.cs`
- Create fixtures in `tests/AsteTarisio.Tests/Fixtures/` (copied to output: `<None Include="Fixtures\**" CopyToOutputDirectory="PreserveNewest" />`): `catalog-3240.html`, `lot-3240-1.json`, `lot-3240-2.json`, `lot-3240-21.json`, `lot-3240-{n}.json` for one violin lot with ≥ 6 photos (pick from the catalog, prefer one whose `views` contains a `"whole":true` entry), `catalog-3253.html` (live sale, for the "active" case).
- Create: `tests/AsteTarisio.Tests/Fixtures/old-result.txt` (copy of `result/result.txt`, used only for reference lines in tests).

**Interfaces:**
- Produces: `TestFiles.Read(string name) : string` in `tests/AsteTarisio.Tests/TestFiles.cs` (reads `Fixtures\{name}` as UTF-8 from the test output dir).

- [ ] **Step 1:** Create the projects as in the verified spike: exe csproj with `Microsoft.NETFramework.ReferenceAssemblies` (PrivateAssets all) and `<Reference Include="System.Net.Http" />`; test csproj net48 with the three test packages and `ProjectReference` to the exe project.
- [ ] **Step 2:** Fetch fixtures with curl, **sleeping 5 s between requests**, using the UA above: `https://tarisio.com/auctions/catalog/3240`, then `https://tarisio.com/api/lot/3240/{1,2,21,n}` and `https://tarisio.com/auctions/catalog/3253`. Sale 3240 disappears around late November 2026, so do this first. Lot 1 = sold, lot 2 = sold in Unsold Lots phase, lot 21 = unsold, 0 bids.
- [ ] **Step 3:** `SmokeTests.FixturesLoad`: assert `TestFiles.Read("catalog-3240.html")` contains `"saleId":3240`.
- [ ] **Step 4:** Run `dotnet test tests/AsteTarisio.Tests`. Expected: 1 passed.
- [ ] **Step 5:** Commit `chore: solution skeleton and Tarisio fixtures`.

### Task 2: JSON reader + catalog input

**Files:**
- Create: `src/AsteTarisio/Core/Json.cs`, `src/AsteTarisio/Core/CatalogInput.cs`
- Test: `tests/AsteTarisio.Tests/JsonTests.cs`, `tests/AsteTarisio.Tests/CatalogInputTests.cs`

**Interfaces:**
- Produces:
  - `static class Json { object Parse(string text); object ParseAt(string text, int start, out int end); }` → `Dictionary<string,object>`, `List<object>`, `string`, `double`, `bool`, `null`. Handles `\uXXXX` incl. surrogate pairs.
  - Extension helpers in `static class JsonExt` on `object`: `Obj(this object o, string key) : Dictionary<string,object>`, `Arr(...) : List<object>`, `Str(...) : string` (null-safe), `Int(...) : int?`, `Dbl(...) : double?`, `Bool(...) : bool` (missing → false).
  - `static class CatalogInput { bool TryParseSaleId(string input, out int saleId); string CatalogUrl(int saleId); }` → `https://tarisio.com/auctions/catalog/{id}`.

- [ ] **Step 1: Tests**
  - `Json_ParsesNestedAndUnicode`: `Json.Parse("{\"a\":[1,2.5,true,null,\"fr\\u00e8res\"]}")` → list `[1.0, 2.5, true, null, "frères"]`.
  - `Json_ParseAt_StopsAtEnd`: `Json.ParseAt("xx[1,{\"b\":2}]yy", 2, out end)` → list of 2, `end == 13`.
  - `TryParseSaleId` theory, all → 3240: `"3240"`, `" 3240 "`, `"https://tarisio.com/auctions/catalog/3240"`, `"http://tarisio.com/auctions/catalog/3240/"`, `"tarisio.com/auctions/catalog/3240?x=1"`, `"https://tarisio.com/auctions/lot/3240/5"`. Returns false for `""`, `"ciao"`, `"https://example.com/"`.
- [ ] **Step 2:** Run tests → compile failure (types missing).
- [ ] **Step 3:** Implement. `TryParseSaleId`: plain digits → id; else regex `/auctions/(?:catalog|lot)/(\d+)`.
- [ ] **Step 4:** Run tests → pass.
- [ ] **Step 5:** Commit `feat: json reader and catalog input parsing`.

### Task 3: Site data models + parsers

**Files:**
- Create: `src/AsteTarisio/Core/Models.cs`, `src/AsteTarisio/Core/CatalogParser.cs`, `src/AsteTarisio/Core/LotParser.cs`
- Test: `tests/AsteTarisio.Tests/CatalogParserTests.cs`, `tests/AsteTarisio.Tests/LotParserTests.cs`

**Interfaces:**
- Consumes: `Json`, `JsonExt`.
- Produces (`Models.cs`, plain classes with public get/set):
  - `Catalog { int SaleId; string Title; string CurrencySymbol; bool IsActive; List<CatalogLot> Lots; }`
  - `CatalogLot { int Lot; int Id; string Desc; int BidCount; double? Hammer; double? BuyerPremium; double? CurBid; double? OpeningBid; bool Unsold; bool Withdrawn; int NPhotos; }`
  - `LotDetail { int Id; List<string> PhotoFilenames; List<PhotoView> Views; List<Bid> Bids; }`
  - `PhotoView { string Part; string Src; int[] Bbox; bool Whole; long ImgId; }` (for whole views, `Part = "photo-" + imgId`, `Bbox = {0,0,width,height}`, `Src` = view `src`; for part views `Src` = `imguri`, `Bbox` parsed from `bbox`)
  - `Bid { string Bidder; double Amount; DateTime Date; }`
  - `static class CatalogParser { Catalog Parse(string html); string DecodeFlight(string html); }`
  - `static class LotParser { LotDetail Parse(string json); }`

- [ ] **Step 1: Tests**
  - `DecodeFlight_JoinsChunks`: on `catalog-3240.html`, result contains `"lots":[{"lot":1,`.
  - `Parse_3240`: `SaleId == 3240`; `Title == "October 2026 London Fine Instruments & Bows"` (from `<title>`: drop `Tarisio - `, join parts with spaces, HTML-decode); `CurrencySymbol == "£"` (sale-level, not the per-lot field); `IsActive == false`; `Lots.Count == 124`; lot 1: `Id 137653, BidCount 20, Hammer 650, BuyerPremium 130`; lot 2 `Unsold == true, Hammer 6500`; lot 21 `Unsold == true, Hammer == null, OpeningBid 18000`.
  - `Parse_3253_IsActive`: `IsActive == true` (`sale.state == "active"`), `Lots.Count == 184`, `CurrencySymbol == "$"`.
  - `LotParser_Lot1`: photo filenames equal the fixture's `photos[].filename` in order; `Bids` count equals the fixture's; first bid's `Date` parsed from `"yyyy-MM-dd HH:mm:ss"` (InvariantCulture).
  - `LotParser_WholeView`: on the violin fixture, a whole view has `Part == "photo-" + imgId` and `Bbox[2] == width`.
- [ ] **Step 2:** Run → compile failure.
- [ ] **Step 3:** Implement. Flight: regex `self\.__next_f\.push\(\[1,"(.*?)"\]\)</script>` (Singleline), each capture decoded with `Json.Parse("\"" + capture + "\"")`, concatenated. Lots: find `"lots":[{"lot":`, `Json.ParseAt` from the `[`. Sale: first `"sale":{"saleId":`, `ParseAt` from the `{`.
- [ ] **Step 4:** Run → pass.
- [ ] **Step 5:** Commit `feat: parse catalog payload and lot json`; `git push`.

### Task 4: Wiki text formatter

**Files:**
- Create: `src/AsteTarisio/Core/WikiFormatter.cs`
- Test: `tests/AsteTarisio.Tests/WikiFormatterTests.cs`

**Interfaces:**
- Consumes: `Catalog`, `CatalogLot`, `LotDetail`, `Bid`, `ImageUrls.ForView` (Task 5; for `allret` only, so write `FormatAllret` in Task 5).
- Produces: `static class WikiFormatter`:
  - `string CapitalizeFully(string s)`: lower-case all, then upper-case (`char.ToUpperInvariant`) the first char and every char after a whitespace char.
  - `string UpperDescription(string desc)`: `ToUpperInvariant`, then restore lower case for circa `C.` followed by space+digit (`\bC\. (?=\d)` → `c. `) and ordinal suffixes after digits (`(?<=\d)(ST|ND|RD|TH)\b` → lower).
  - `string ElaborateDescription(string upperDesc)`: exact port of old `Instrument.getElaboratedDescription()` (rules below).
  - `string LotDescription(CatalogLot lot)`: `UpperDescription(lot.Desc)` + (`lot.Unsold ? " (Unsold Lots)" : ""`), then `ElaborateDescription`.
  - `string FormatPrice(string symbol, double amount)` → symbol + `amount.ToString("#,0", InvariantCulture)`.
  - `string FormatBidDate(DateTime d)` → `d.ToString("MMM d HH:mm", InvariantCulture)`.
  - `string FormatLot(CatalogLot lot, LotDetail detail, string symbol)`
  - `string FormatResult(Catalog catalog, IDictionary<int, LotDetail> details)` (lots in lot order; a lot missing from `details` is written with an empty photo line `<br>` and no bid block)

Port of `getElaboratedDescription` (positions on the lower-cased string, cut on the original):
```
byIndex = lower.IndexOf("by ") + 3; pass = 3
if byIndex < pass: byIndex = lower.IndexOf("made for ") + 9; pass = 9
if byIndex > pass:
  end = lower.IndexOf(",", byIndex)
  if end <= 0: end = lower.IndexOf("for", byIndex) - 1
    if end <= 0: end = lower.IndexOf("(unsold", byIndex) - 1
      if end <= 0: end = len
  return d[0:byIndex] + "[[" + CapitalizeFully(d[byIndex:end]) + "]]" + d[end:]
return d
```

Lot block (old `Instrument.toString()` + `Result.toString()`):
```
"*{lot} {LotDescription}\t{bidCount}\t{price}\t{premium}\n"
photos? "{id}\t" + each filename + ";"  : ""
"<br>"
bids?  "\n{{Hidden|\nBID HISTORY:|\n<pre>\nDate & Time\tBidder ID\tAmount\n" + each "{date}\t{bidder}\t{amount}\n" + "</pre>\n}}\n"
then "\n"   (Result adds one newline after every lot)
```
Prices: hammer → `price = hammer`, `premium = hammer + buyerPremium`; else `price = curBid ?? openingBid` (empty string if both null), `premium = "-"`. Withdrawn: `"*{lot} WITHDRAWN\t0\t\t\n<br>\n"`. File = `"{Title}\n{CatalogUrl}\n"` + lot blocks.

- [ ] **Step 1: Tests** (values from `old-result.txt`)
  - `CapitalizeFully_MatchesOld`: `"ÉMILE-FRANÇOIS OUCHARD"` → `"Émile-françois Ouchard"`; `"CHARLES JEAN-BAPTISTE COLLIN-MÉZIN III"` → `"Charles Jean-baptiste Collin-mézin Iii"`.
  - `UpperDescription`: `"A cello by Johann Kulik, Prague, c. 1850"` → `"A CELLO BY JOHANN KULIK, PRAGUE, c. 1850"`; `"A violin, Paris, early 20th century, school of Paul Bailly"` → `"A VIOLIN, PARIS, EARLY 20th CENTURY, SCHOOL OF PAUL BAILLY"`.
  - `LotDescription` theory: unsold, `"A cello by Mario Bedocchi, Reggio Emilia, 1922"` → `"A CELLO BY [[Mario Bedocchi]], REGGIO EMILIA, 1922 (Unsold Lots)"`; unsold `"A 7/8 size cello bow by Victor François Fétique"` → `"A 7/8 SIZE CELLO BOW BY [[Victor François Fétique]] (Unsold Lots)"`; `"A violin bow made for Dodd"` with unsold → `"A VIOLIN BOW MADE FOR [[Dodd]] (Unsold Lots)"`; no maker: `"A violin bow, Adam workshop"` → `"A VIOLIN BOW, ADAM WORKSHOP"`.
  - `FormatBidDate`: 2026-11-04 11:55:54 → `"Nov 4 11:55"`. `FormatPrice("€", 3250)` → `"€3,250"`.
  - `FormatLot_SoldWithBids`: build a `CatalogLot` (lot 1, desc `"A cello bow by Richard Grünke"`, 16 bids, hammer 3250, premium 650) and a `LotDetail` (id 134070, filenames `l134070tip.jpg`,`l134070frog.jpg`, two bids) → exactly `"*1 A CELLO BOW BY [[Richard Grünke]]\t16\t€3,250\t€3,900\n134070\tl134070tip.jpg;l134070frog.jpg;<br>\n{{Hidden|\nBID HISTORY:|\n<pre>\nDate & Time\tBidder ID\tAmount\nSep 22 11:01\t111211\t€1,000\nSep 22 11:02\tmaire\t€1,100\n</pre>\n}}\n\n"`.
  - `FormatLot_UnsoldNoBids`: hammer null, curBid null, openingBid 8000, 0 bids → first line ends `"\t0\t€8,000\t-\n"`, block ends `"<br>\n"` (no Hidden block).
  - `FormatLot_ReserveNotMet`: hammer null, curBid 27500 → `"\t4\t€27,500\t-"`.
  - `FormatLot_Withdrawn` → `"*58 WITHDRAWN\t0\t\t\n<br>\n"`.
  - `FormatLot_NoPhotos` → second line is exactly `"<br>"`.
  - `FormatResult_3240_Smoke`: parse fixtures, `FormatResult` with details for lots 1, 2, 21 → starts `"October 2026 London Fine Instruments & Bows\nhttps://tarisio.com/auctions/catalog/3240\n*1 "`, contains no `"\r"`, and lot 21 line contains `"(Unsold Lots)\t0\t£18,000\t-"`.
- [ ] **Step 2:** Run → compile failure.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run → pass.
- [ ] **Step 5:** Commit `feat: wiki text formatter matching the old format`.

### Task 5: Photo URLs, file names, allret

**Files:**
- Create: `src/AsteTarisio/Core/ImageUrls.cs`, `src/AsteTarisio/Core/PhotoTargets.cs`; add `FormatAllret` to `WikiFormatter.cs`
- Test: `tests/AsteTarisio.Tests/ImageUrlsTests.cs`, `tests/AsteTarisio.Tests/PhotoTargetsTests.cs`

**Interfaces:**
- Produces:
  - `static class ImageUrls { string Derivative(int id, string part, string src, int[] bbox, int tierWidth = 1920, int quality = 72); string ForView(int id, PhotoView v); string Slug(string part); }` (formula in spec: `width = min(tierWidth, x2-x1)`; key `src|x1,y1,x2,y2|width|quality|jpg`; SHA-256, first 4 bytes lowercase hex; `https://images.tarisio.com/{id/1000}/{id}/{slug}-{width}-{hash}.jpg`)
  - `class PhotoTarget { string Url; string FilePath; }`; `static class PhotoTargets { List<PhotoTarget> For(string baseDir, int saleId, int lot, LotDetail d); }` → `{baseDir}\Foto\{saleId}\Lotto {lot}\{last path segment of view Src}`.
  - `WikiFormatter.FormatAllret(Catalog c, IDictionary<int, LotDetail> details) : string` → per lot (lot order), per view: `"{LotDescription} - {Title}: {ForView url}\n"`.

- [ ] **Step 1: Tests**
  - `Derivative_MatchesSite` theory on id 137307, bbox `{0,0,2300,690}`: (`tip`, `/photos/137/137307/l137307tip.jpg`, 1920, 72) → `https://images.tarisio.com/137/137307/tip-1920-b117259b.jpg`; (tip, same src, 960, 82) → `…/tip-960-7e10b6e3.jpg`; (`frog`, `/photos/137/137307/l137307frog.jpg`, 1920, 72) → `…/frog-1920-cecc638e.jpg`.
  - `Derivative_NarrowOriginal_UsesBboxWidth`: bbox `{0,0,1200,800}` → URL contains `-1200-`.
  - `Slug`: `"photo-453656"` → same; `"F 2"` → `"f-2"`; `""` → `"photo"`.
  - `PhotoTargets_Paths`: lot 2, sale 3240, a view with Src `/photos/135/135450/l135450fb.jpg` → `FilePath == Path.Combine(base, "Foto", "3240", "Lotto 2", "l135450fb.jpg")`.
- [ ] **Step 2:** Run → compile failure.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run → pass.
- [ ] **Step 5:** Commit `feat: photo derivative urls, targets and allret`.

### Task 6: Polite HTTP client

**Files:**
- Create: `src/AsteTarisio/Core/PoliteHttp.cs`
- Test: `tests/AsteTarisio.Tests/PoliteHttpTests.cs`

**Interfaces:**
- Produces:
  - `class PoliteHttp { PoliteHttp(HttpMessageHandler handler, Func<TimeSpan, CancellationToken, Task> delay, Random random, Action<string> status); Task<string> GetStringAsync(string url, string referer, PaceKind pace, CancellationToken ct); Task<byte[]> GetBytesAsync(string url, string referer, PaceKind pace, CancellationToken ct); }`
  - `enum PaceKind { Page, Lot, Photo }` (Page: no wait before first request; Lot: 3–5 s; Photo: 6–10 s, wait applied before each request except the very first of the run).
  - `class HttpGoneException : Exception` (HTTP 404), `class HttpGaveUpException : Exception` (after retries).
  - Retry: on 429, 5xx, timeout (`TaskCanceledException` not from `ct`), `HttpRequestException`: wait 60 s, 120 s, 240 s (3 retries), calling `status("Il sito chiede una pausa, riprovo tra {n} secondi")` before each; then throw `HttpGaveUpException`. 404 → `HttpGoneException` immediately. Respect `Retry-After` seconds if larger.
  - Production ctor helper: `static PoliteHttp CreateDefault(Action<string> status)` (HttpClientHandler with GZip|Deflate, `Task.Delay`, timeout 60 s, UA from Global Constraints).

- [ ] **Step 1: Tests** (fake handler returning queued responses; `delay` records requested waits and returns immediately)
  - `Retries503ThenSucceeds`: 503, 503, 200 "ok" → returns "ok"; recorded waits include 60 s and 120 s; status called twice.
  - `GivesUpAfterThreeRetries`: four 503s → `HttpGaveUpException`.
  - `NotFound_ThrowsGone`: 404 → `HttpGoneException`, no retry.
  - `PhotoPacing`: two Photo requests → second preceded by a wait in [6 s, 10 s].
  - `SendsUserAgentAndReferer`: request has the UA and given referer.
- [ ] **Step 2:** Run → compile failure.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run → pass.
- [ ] **Step 5:** Commit `feat: polite http client with pacing and backoff`; `git push`.

### Task 7: Runner (orchestration)

**Files:**
- Create: `src/AsteTarisio/Core/Runner.cs`, `src/AsteTarisio/Core/Log.cs`
- Test: `tests/AsteTarisio.Tests/RunnerTests.cs`

**Interfaces:**
- Consumes: everything above.
- Produces:
  - `class RunStatus { double Fraction; string Message; }`
  - `class RunResult { string ResultText; string ResultPath; List<string> Skipped; int PhotosSaved; bool Cancelled; }`
  - `class CatalogGoneException : Exception`
  - `class Runner { Runner(PoliteHttp http, string baseDir); Task<Catalog> LoadCatalogAsync(string input, CancellationToken ct); Task<RunResult> RunAsync(Catalog c, ISet<int> photoLots, IProgress<RunStatus> progress, CancellationToken ct); }`
  - `static class Log { void Write(string baseDir, string message); }` → appends timestamped line to `Risultati\log.txt`.
  - Behaviour: `LoadCatalogAsync` throws `ArgumentException` (Italian message "Indirizzo non riconosciuto…") on bad input, `CatalogGoneException` on `HttpGoneException`. `RunAsync` stage 1 fetches `/api/lot/{sale}/{lot}` for every non-withdrawn lot (PaceKind.Lot), failures → `Skipped` ("Lotto {n}: dati non scaricati") and continue; writes `result.txt` + `allret.txt` (UTF-8 no BOM) and sets `ResultText` **before** stage 2. Stage 2: for `photoLots`, each `PhotoTarget` whose file doesn't exist → download (PaceKind.Photo), write to a `.part` file then rename. Progress fraction = done / (non-withdrawn lots + Σ NPhotos of ticked lots). Messages Italian: "Dati del lotto {n} ({i} di {total})", "Foto {i} di {total} (lotto {n})". Cancellation: stop, return `Cancelled = true` with whatever was written. Every exception detail goes to `Log`.

- [ ] **Step 1: Tests** (fake handler serving fixtures by URL; zero delays; temp dir as baseDir)
  - `Run_WritesResultBeforePhotos`: catalog from `catalog-3240.html` trimmed to lots 1, 2, 21 (construct `Catalog` with those three); handler serves the three lot fixtures and any `images.tarisio.com` URL as 3 bytes → `result.txt` exists, starts with the title line, has no BOM (first byte `'O'`); `ResultText` equals file content.
  - `Run_DownloadsOnlyTickedLots`: tick lot 2 → files only under `Foto\3240\Lotto 2\`, count = lot 2 views.
  - `Run_SkipsExistingPhotos`: pre-create one target file → handler never asked for that URL.
  - `Run_LotFailureIsSkippedNotFatal`: handler returns 404 for lot 21 → `Skipped` contains "Lotto 21", result still written.
  - `Load_404_ThrowsCatalogGone`.
  - `Load_BadInput_ThrowsArgument`.
- [ ] **Step 2:** Run → compile failure.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run → pass.
- [ ] **Step 5:** Commit `feat: runner for text and photo stages`.

### Task 8: Bottega theme + Vernice f-hole loader

**Files:**
- Create: `src/AsteTarisio/Ui/Bottega.xaml` (ResourceDictionary merged in `App.xaml`), `src/AsteTarisio/Ui/FHoleLoader.xaml(.cs)` (UserControl)
- Test: none automated (visual); checked in Task 10.

**Interfaces:**
- Produces: `FHoleLoader` with dependency property `double Progress` (0–1) and `bool IsRunning` (surface wave animates only while running). Brushes/styles keys: `ParchmentBrush` (`#F4EAD6`→`#EFE2C6` vertical gradient), `InkBrush #3B2414`, `TitleBrush #7A3B12`, `AmberBrush #D68A2C`, `MapleBrush #E7CFA3`, styles `PrimaryButton` (gradient `#A0521D`→`#7A3B12`, cream text, rounded 6), `SecondaryButton` (cream, `#B88A5A` border), `LotGridStyle` (alternating rows amber 7%). Font: Georgia, base size 15.

- [ ] **Step 1:** Draw the f-hole as a single `Path` geometry: round upper eye, long S-shaped stem, round lower eye, the two small nicks at mid-height, inside a rounded maple tile (~90×220). Varnish = amber rectangle clipped by that geometry, height bound to `Progress`, with a wave-shaped top edge whose `TranslateTransform.X` loops (≈2.4 s, linear) while `IsRunning`. No vibration or bouncing.
- [ ] **Step 2:** Build: `dotnet build src/AsteTarisio` → 0 errors.
- [ ] **Step 3:** Commit `feat: bottega theme and f-hole varnish loader`; `git push`.

### Task 9: Main window

**Files:**
- Modify: `src/AsteTarisio/MainWindow.xaml(.cs)`
- Create: `src/AsteTarisio/Ui/LotRow.cs` (INotifyPropertyChanged: `bool Selected`, `int Lot`, `string Description`, `int Bids`, `string Price`, `int Photos`)

**Interfaces:**
- Consumes: `Runner`, `PoliteHttp.CreateDefault`, `Catalog`, `FHoleLoader`, `WikiFormatter.FormatPrice`.

- [ ] **Step 1:** Layout per spec, Italian copy exactly: title "Aste Tarisio" with a 𝄞, subtitle "Raccolta offerte e fotografie dei lotti"; label "Indirizzo del catalogo (o solo il numero)"; buttons "Carica catalogo", "Seleziona tutti", "Nessuno", hint "Spunta i lotti di cui vuoi le foto", "Avvia", "Copia testo", "Apri cartella foto", "Ferma"; sale heading `"{Title} · {Lots.Count} lotti"`; DataGrid columns "Foto" (checkbox), "Lotto", "Descrizione", "Offerte", "Aggiudicazione", "N. foto". Loader + percentage + status text at the bottom. Min window 900×650, resizable.
- [ ] **Step 2:** Behaviour: Carica → `LoadCatalogAsync` (button disabled during), errors shown as Italian `MessageBox`/status (`CatalogGoneException` → "Questo catalogo non è più online: Tarisio lo toglie circa un mese dopo l'asta."; other → "Non riesco a leggere il catalogo. Controlla la connessione e riprova."). If `IsActive`: banner "Asta ancora aperta: i prezzi non sono definitivi". Avvia → `RunAsync` with `Progress<RunStatus>`; inputs disabled during the run; "Ferma" cancels. After stage 1 "Copia testo" enables (`Clipboard.SetText(ResultText)`, status "Testo copiato: ora puoi incollarlo nel wiki"). Finish message: "Fatto! Testo salvato in Risultati\{id}. {n} foto salvate." plus skipped list if any. "Apri cartella foto" → `Process.Start("explorer.exe", folder)` (`Foto\{id}` if exists, else `Foto`, created). Unhandled exceptions (`DispatcherUnhandledException`) → `Log` + Italian message, app stays open.
- [ ] **Step 3:** Build → 0 errors.
- [ ] **Step 4:** Commit `feat: main window wired to runner`.

### Task 10: Release build + real-world check

**Files:**
- Modify: `src/AsteTarisio/AsteTarisio.csproj` (Release: `DebugType none`, `GenerateDocumentationFile false`; optional `ApplicationIcon` `Ui\violino.ico` if one is made)
- Create: `README.md` (Italian, 10 lines max: copy the folder, double-click, run within a month of the auction)

- [ ] **Step 1:** `dotnet test tests/AsteTarisio.Tests` → all pass (full suite once, before the batch push).
- [ ] **Step 2:** `dotnet build src/AsteTarisio -c Release` → copy only `AsteTarisio.exe` to a fresh temp folder.
- [ ] **Step 3:** Manual end-to-end from that folder on catalog `3240`: load, tick two lots with few photos, Avvia; let it finish (~10 min). Check: `result.txt` opens in Notepad with correct accents, lot lines look like `old-result.txt`, `Foto\3240\Lotto N\` has 1920 px JPEGs named like the wiki line, f-hole fills, Ferma works on a second run, re-run skips existing photos. Ask the user to look at the window and the loader.
- [ ] **Step 4:** Commit `chore: release settings and readme`; `git push`.
