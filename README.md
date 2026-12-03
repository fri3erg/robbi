# Aste Tarisio

Programmino per raccogliere le offerte e le fotografie dei lotti di un catalogo Tarisio.

1. Copia `AsteTarisio.exe` in una cartella a tua scelta e fai doppio clic. Non serve installare nulla.
2. Incolla l'indirizzo del catalogo (per esempio `https://tarisio.com/auctions/catalog/3253`, oppure per le aste T2 `https://tarisio.com/auctions/catalog-t2/3247`) oppure solo il numero, e premi **Carica catalogo**.
3. Spunta i lotti di cui vuoi le foto e premi **Avvia**. Va con calma: ci vogliono alcuni minuti.
4. Premi **Copia testo** e incollalo nel wiki. Il testo è anche in `Risultati\<numero>\result.txt`.
5. **Apri cartella foto** mostra le foto, in `Foto\<numero>\Lotto <n>\`.

Usalo poco dopo la fine dell'asta: Tarisio toglie il catalogo dal sito dopo circa un mese (le aste T2 dopo circa 10 giorni).
Gli indirizzi si trovano su tarisio.com, nel calendario delle aste (Auction calendar).

Per gli sviluppatori: `dotnet test tests/AsteTarisio.Tests` per i test, `dotnet build src/AsteTarisio -c Release` per l'exe
(`src/AsteTarisio/bin/Release/net48/AsteTarisio.exe`). Il progetto è descritto in `docs/superpowers/specs/`.
