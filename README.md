# Aste Tarisio

Programmino per raccogliere le offerte e le fotografie dei lotti di un catalogo Tarisio.

1. Copia `AsteTarisio.exe` in una cartella a tua scelta e fai doppio clic. Non serve installare nulla.
2. Incolla l'indirizzo del catalogo (per esempio `https://tarisio.com/auctions/catalog/3253`, oppure per le aste T2 `https://tarisio.com/auctions/catalog-t2/3247`) oppure solo il numero, e premi **Carica catalogo**.
3. Spunta i lotti di cui vuoi le foto e premi **Avvia**. Va con calma: ci vogliono alcuni minuti.
   Con **Cartella foto…** scegli dove salvare foto e PDF (il programma se lo ricorda).
4. Premi **Copia testo** e incollalo nel wiki, oppure **Salva testo…** per un file .txt e **Salva XML…** per il file
   da importare nel wiki. Il testo è anche in `Risultati\<numero>\result.txt`.
5. **Apri cartella foto** mostra le foto e i certificati dei lotti spuntati, in `<cartella foto>\Tarisio <asta>\Lotto <n>\` (per esempio `Tarisio T2 December 2026 New York`). Nella cartella dell'asta ci sono anche
   il PDF del catalogo, le correzioni, l'immagine della pagina del catalogo sul sito (`…_all.jpg`) la pagina con tutti i lotti, prezzi e immagini (`…_results.pdf`) e il PDF unico (`…_all.pdf`) con catalogo,
   correzioni e una pagina con tutti i lotti. Per l'immagine e quella pagina serve Edge o Chrome sul computer.

Se Windows o l'antivirus non lasciano scrivere nella cartella del programma, i risultati vanno in
%LOCALAPPDATA%\AsteTarisio (il programma lo dice all'avvio).

Usalo poco dopo la fine dell'asta: Tarisio toglie il catalogo dal sito dopo circa un mese (le aste T2 dopo circa 10 giorni).
Gli indirizzi si trovano su tarisio.com, nel calendario delle aste (Auction calendar).

Per gli sviluppatori: `dotnet test tests/AsteTarisio.Tests` per i test, `dotnet build src/AsteTarisio -c Release` per l'exe
(`src/AsteTarisio/bin/Release/net48/AsteTarisio.exe`). Il progetto è descritto in `docs/superpowers/specs/`.
