using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using AsteTarisio.Core;
using AsteTarisio.Ui;

namespace AsteTarisio
{
    public partial class MainWindow : Window
    {
        private readonly string _baseDir = App.DataDir;
        private readonly ObservableCollection<LotRow> _rows = new ObservableCollection<LotRow>();
        private readonly Runner _runner;
        private readonly AppSettings _settings;
        private Catalog _catalog;
        private CancellationTokenSource _cts;
        private string _resultText;
        private bool _busy;

        public MainWindow()
        {
            InitializeComponent();
            LotGrid.ItemsSource = _rows;
            var http = PoliteHttp.CreateDefault(status => Dispatcher.BeginInvoke(new Action(() => StatusText.Text = status)));
            var docs = new DocumentTools(Path.Combine(_baseDir, "Risultati", "browser"));
            _runner = new Runner(http, _baseDir, docs);
            _settings = AppSettings.Load(_baseDir);
            _runner.PhotoRoot = _settings.PhotoFolder;
            ShowPhotoFolder();
            UpdateButtons();
            UrlBox.Focus();
            if (!PathsEqual(_baseDir, AppDomain.CurrentDomain.BaseDirectory))
            {
                Log.Write(_baseDir, "Cannot write next to the exe (" + AppDomain.CurrentDomain.BaseDirectory + "); using " + _baseDir);
                StatusText.Text = "Windows non mi lascia scrivere nella cartella del programma, quindi salvo i risultati in "
                                  + Path.Combine(_baseDir, "Risultati") + ".";
            }
        }

        /// <summary>"Risultati\3254" when next to the exe, else the full path so Rob can find it.</summary>
        private string ShortFolder(string dir) =>
            PathsEqual(_baseDir, AppDomain.CurrentDomain.BaseDirectory) && dir.StartsWith(_baseDir, StringComparison.OrdinalIgnoreCase)
                ? dir.Substring(_baseDir.Length).TrimStart('\\')
                : dir;

        private static bool PathsEqual(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        private void ShowPhotoFolder()
        {
            PhotoFolderText.Text = "Foto e PDF del catalogo vanno in: " + _runner.PhotoRoot;
            PhotoFolderText.ToolTip = _runner.PhotoRoot;
        }

        private void PhotoFolder_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Scegli la cartella dove salvare le foto e i PDF del catalogo",
                SelectedPath = Directory.Exists(_runner.PhotoRoot) ? _runner.PhotoRoot : _baseDir,
                ShowNewFolderButton = true,
            })
            {
                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath)) return;
                _runner.PhotoRoot = dialog.SelectedPath;
                _settings.PhotoFolder = dialog.SelectedPath;
                try
                {
                    _settings.Save();
                }
                catch (Exception ex)
                {
                    Log.Write(_baseDir, "Settings not saved: " + ex);
                }
                ShowPhotoFolder();
                StatusText.Text = "D'ora in poi foto e PDF vanno in " + dialog.SelectedPath + ".";
            }
        }

        private void UpdateButtons()
        {
            LoadButton.IsEnabled = !_busy;
            UrlBox.IsEnabled = !_busy;
            StartButton.IsEnabled = !_busy && _catalog != null;
            SelectAllButton.IsEnabled = !_busy && _catalog != null;
            SelectNoneButton.IsEnabled = !_busy && _catalog != null;
            LotGrid.IsEnabled = !_busy;
            StopButton.IsEnabled = _busy && _cts != null;
            PhotoFolderButton.IsEnabled = !_busy;
            CopyButton.IsEnabled = _resultText != null;
            SaveTextButton.IsEnabled = _resultText != null;
            SaveXmlButton.IsEnabled = _resultText != null && _catalog != null;
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            Loader.IsRunning = busy;
            Mouse.OverrideCursor = null;
            UpdateButtons();
        }

        private void UrlBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && LoadButton.IsEnabled) LoadButton_Click(sender, e);
        }

        private async void LoadButton_Click(object sender, RoutedEventArgs e)
        {
            _cts = new CancellationTokenSource();
            SetBusy(true);
            _resultText = null;
            Loader.Progress = 0;
            PercentText.Text = "";
            StatusText.Text = "Carico il catalogo…";
            try
            {
                var catalog = await _runner.LoadCatalogAsync(UrlBox.Text, _cts.Token);
                _catalog = catalog;
                _rows.Clear();
                foreach (var lot in catalog.Lots)
                {
                    _rows.Add(new LotRow
                    {
                        Lot = lot.Lot,
                        Description = lot.Withdrawn ? "Ritirato" : lot.Desc,
                        Bids = lot.BidCount,
                        Price = PriceFor(lot, catalog.CurrencySymbol),
                        Photos = lot.NPhotos,
                    });
                }
                SaleHeading.Text = catalog.Title + " · " + catalog.Lots.Count + " lotti";
                ActiveBanner.Visibility = catalog.IsActive ? Visibility.Visible : Visibility.Collapsed;
                StatusText.Text = "Catalogo caricato. Spunta i lotti di cui vuoi le foto, poi premi «Avvia».";
            }
            catch (ArgumentException ex)
            {
                StatusText.Text = ex.Message;
            }
            catch (CatalogGoneException)
            {
                StatusText.Text = "Questo catalogo non è più online: Tarisio lo toglie circa un mese dopo l'asta.";
            }
            catch (OperationCanceledException)
            {
                StatusText.Text = "Caricamento fermato.";
            }
            catch (Exception ex)
            {
                Log.Write(_baseDir, "Load failed: " + ex);
                StatusText.Text = "Non riesco a leggere il catalogo. Controlla la connessione a internet e riprova.";
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
                SetBusy(false);
            }
        }

        private static string PriceFor(CatalogLot lot, string symbol)
        {
            if (lot.Withdrawn) return "";
            if (lot.Hammer.HasValue) return WikiFormatter.FormatPrice(symbol, lot.Hammer.Value);
            if (lot.CurBid.HasValue) return WikiFormatter.FormatPrice(symbol, lot.CurBid.Value);
            return "non venduto";
        }

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var r in _rows) r.Selected = true;
        }

        private void SelectNone_Click(object sender, RoutedEventArgs e)
        {
            foreach (var r in _rows) r.Selected = false;
        }

        private async void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (_catalog == null) return;
            var ticked = new HashSet<int>(_rows.Where(r => r.Selected).Select(r => r.Lot));
            _cts = new CancellationTokenSource();
            _resultText = null;
            SetBusy(true);
            Loader.Progress = 0;
            PercentText.Text = "0%";
            HintText.Text = "Si va con calma, una richiesta alla volta, per non disturbare il sito. Puoi lasciare il computer acceso e tornare più tardi.";

            var progress = new Progress<RunStatus>(s =>
            {
                Loader.Progress = s.Fraction;
                PercentText.Text = Math.Round(s.Fraction * 100).ToString(CultureInfo.InvariantCulture) + "%";
                StatusText.Text = s.Message;
                if (s.ResultText != null)
                {
                    _resultText = s.ResultText;
                    UpdateButtons();
                }
            });

            try
            {
                var result = await _runner.RunAsync(_catalog, ticked, progress, _cts.Token);
                _resultText = result.ResultText;
                // Where the text is: the sale folder, or only in the window when Windows refused to save it.
                string where = result.ResultPath != null
                    ? "è in " + ShortFolder(Path.GetDirectoryName(result.ResultPath))
                    : "è pronto da copiare con «Copia testo» (non salvato su disco)";
                string message;
                if (result.SiteBlocked)
                {
                    message = "Il sito non risponde più e mi sono fermato per non disturbarlo. Il testo raccolto finora "
                              + where + ". Riprova più tardi con «Avvia»: riprendo da dove mi sono fermato.";
                }
                else if (result.Cancelled)
                {
                    message = "Fermato. Il testo raccolto finora " + where + ". " + result.PhotosSaved + " foto salvate.";
                }
                else
                {
                    Loader.Progress = 1;
                    PercentText.Text = "100%";
                    message = "Fatto! Il testo " + where + ". " + result.PhotosSaved + " foto salvate.";
                }
                if (result.Skipped.Count > 0)
                {
                    message += "\nNon sono riuscito a fare: " + string.Join("; ", result.Skipped.Take(10))
                               + (result.Skipped.Count > 10 ? " e altri " + (result.Skipped.Count - 10) + "." : ".")
                               + " Puoi premere di nuovo «Avvia» più tardi: le foto già salvate non vengono riscaricate.";
                }
                StatusText.Text = message;
                HintText.Text = "Premi «Copia testo» e incollalo nel wiki.";
            }
            catch (Exception ex)
            {
                Log.Write(_baseDir, "Run failed: " + ex);
                StatusText.Text = "Qualcosa è andato storto (" + ex.Message + "). Riprova tra qualche minuto. "
                                  + "Se si ripete, manda il file " + Path.Combine(_baseDir, "Risultati", "log.txt") + ".";
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
                SetBusy(false);
            }
        }

        /// <summary>
        /// Windows often reports a clipboard error even though the text did arrive (another program, such as the
        /// clipboard history or a cloud sync tool, is reading it at that moment). So: try a few times, and after an
        /// error check whether the clipboard already holds the text before saying it failed.
        /// </summary>
        private void CopyButton_Click(object sender, RoutedEventArgs e)
        {
            string text = _resultText;
            if (text == null) return;
            Exception last = null;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    Clipboard.SetDataObject(text, true);
                    StatusText.Text = "Testo copiato: ora puoi incollarlo nel wiki.";
                    return;
                }
                catch (Exception ex)
                {
                    last = ex;
                    if (ClipboardHolds(text))
                    {
                        StatusText.Text = "Testo copiato: ora puoi incollarlo nel wiki.";
                        return;
                    }
                    Thread.Sleep(150);
                }
            }
            Log.Write(_baseDir, "Copy failed: " + last);
            StatusText.Text = "Non riesco a copiare il testo: un altro programma tiene occupati gli appunti. Usa «Salva testo…» oppure riprova tra un attimo.";
        }

        private static bool ClipboardHolds(string text)
        {
            try
            {
                return Clipboard.ContainsText() && Clipboard.GetText() == text;
            }
            catch
            {
                return false;
            }
        }

        private void SaveTextButton_Click(object sender, RoutedEventArgs e)
        {
            if (_resultText == null || _catalog == null) return;
            SaveAs("Salva il testo per il wiki", ".txt", "File di testo (*.txt)|*.txt", _resultText, "Testo");
        }

        private void SaveXmlButton_Click(object sender, RoutedEventArgs e)
        {
            if (_resultText == null || _catalog == null) return;
            SaveAs("Salva l'XML da importare nel wiki", ".xml", "File XML (*.xml)|*.xml",
                WikiXml.Build(_catalog, _resultText, DateTime.Now), "XML");
        }

        private void SaveAs(string title, string extension, string filter, string content, string what)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = title,
                FileName = ResultFiles.SuggestedName(_catalog, extension),
                DefaultExt = extension,
                Filter = filter,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                OverwritePrompt = true,
            };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                File.WriteAllText(dialog.FileName, content, new System.Text.UTF8Encoding(false));
                StatusText.Text = what + " salvato in " + dialog.FileName;
            }
            catch (Exception ex)
            {
                Log.Write(_baseDir, "Save " + what + " failed: " + ex);
                StatusText.Text = "Non riesco a salvare il file. Prova un'altra cartella.";
            }
        }

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string folder = _runner.PhotoRoot;
                if (_catalog != null)
                {
                    string saleFolder = Path.Combine(folder, _catalog.SaleId.ToString(CultureInfo.InvariantCulture));
                    if (Directory.Exists(saleFolder)) folder = saleFolder;
                }
                Directory.CreateDirectory(folder);
                Process.Start("explorer.exe", "\"" + folder + "\"");
            }
            catch (Exception ex)
            {
                Log.Write(_baseDir, "Open folder failed: " + ex);
                StatusText.Text = "Non riesco ad aprire la cartella delle foto.";
            }
        }

        private void StopButton_Click(object sender, RoutedEventArgs e)
        {
            _cts?.Cancel();
            StopButton.IsEnabled = false;
            StatusText.Text = "Mi fermo…";
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_busy) return;
            var answer = MessageBox.Show(this, "Il lavoro è ancora in corso. Vuoi davvero chiudere?", "Aste Tarisio",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) e.Cancel = true;
            else _cts?.Cancel();
        }
    }
}
