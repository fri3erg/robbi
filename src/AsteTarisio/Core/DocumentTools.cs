using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Windows.Media.Imaging;
using PdfSharp.Pdf.IO;

namespace AsteTarisio.Core
{
    /// <summary>
    /// The real document tools: Edge or Chrome in headless mode to photograph the saved catalog page and to print
    /// the lot page, PdfSharp (embedded in the exe) to join PDFs.
    /// </summary>
    public class DocumentTools : IDocumentTools
    {
        private static readonly TimeSpan BrowserTimeout = TimeSpan.FromMinutes(3);
        private readonly string _browserProfile;

        /// <param name="browserProfile">A private browser profile folder, so Rob's own browser is never touched.</param>
        public DocumentTools(string browserProfile) => _browserProfile = browserProfile;

        public async Task ScreenshotAsync(string htmlPath, string jpgPath, CancellationToken ct)
        {
            string png = Path.GetFullPath(jpgPath) + ".png";
            if (File.Exists(png)) File.Delete(png);
            await RunBrowserAsync(htmlPath, new[]
            {
                "--hide-scrollbars", "--window-size=1280,1000", "--virtual-time-budget=15000",
                "--screenshot=" + Quote(png),
            }, ct).ConfigureAwait(false);
            if (!File.Exists(png) || new FileInfo(png).Length < 100)
                throw new IOException("The browser wrote no screenshot");
            byte[] jpg;
            using (var input = File.OpenRead(png))
            {
                var frame = BitmapDecoder.Create(input, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
                var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
                encoder.Frames.Add(BitmapFrame.Create(frame));
                using (var output = new MemoryStream())
                {
                    encoder.Save(output);
                    jpg = output.ToArray();
                }
            }
            File.Delete(png);
            WriteAtomic(jpgPath, jpg);
        }

        public async Task PrintToPdfAsync(string htmlPath, string pdfPath, CancellationToken ct)
        {
            await RunBrowserAsync(htmlPath, new[]
            {
                "--no-pdf-header-footer", "--virtual-time-budget=30000",
                "--print-to-pdf=" + Quote(Path.GetFullPath(pdfPath)),
            }, ct).ConfigureAwait(false);
            if (!File.Exists(pdfPath) || new FileInfo(pdfPath).Length < 100)
                throw new IOException("The browser wrote no PDF");
        }

        /// <summary>Opens a local page in headless Edge/Chrome with a private profile and waits for it to finish.</summary>
        private async Task RunBrowserAsync(string htmlPath, string[] extra, CancellationToken ct)
        {
            string browser = FindBrowser() ?? throw new BrowserMissingException();
            Directory.CreateDirectory(_browserProfile);
            string url = new Uri(Path.GetFullPath(htmlPath)).AbsoluteUri;
            var args = string.Join(" ", new[]
            {
                "--headless", "--disable-gpu", "--no-first-run", "--no-default-browser-check", "--disable-extensions",
                "--user-data-dir=" + Quote(_browserProfile),
            }.Concat(extra).Concat(new[] { Quote(url) }));
            var psi = new ProcessStartInfo(browser, args) { UseShellExecute = false, CreateNoWindow = true };
            using (var process = Process.Start(psi))
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeout.CancelAfter(BrowserTimeout);
                try
                {
                    await Task.Run(() => { while (!process.WaitForExit(250)) timeout.Token.ThrowIfCancellationRequested(); }, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    try { process.Kill(); } catch { }
                    ct.ThrowIfCancellationRequested();
                    throw new TimeoutException("The browser did not finish within " + BrowserTimeout.TotalMinutes + " minutes");
                }
            }
        }

        public void MergePdfs(IList<string> parts, string outputPath)
        {
            using (var output = new PdfSharp.Pdf.PdfDocument())
            {
                foreach (string part in parts)
                    using (var input = PdfReader.Open(part, PdfDocumentOpenMode.Import))
                        for (int i = 0; i < input.PageCount; i++)
                            output.AddPage(input.Pages[i]);
                string temp = outputPath + ".part";
                output.Save(temp);
                if (File.Exists(outputPath)) File.Delete(outputPath);
                File.Move(temp, outputPath);
            }
        }

        /// <summary>Microsoft Edge (on every Windows 10/11 unless removed), else Google Chrome.</summary>
        public static string FindBrowser()
        {
            foreach (string exe in new[] { "msedge.exe", "chrome.exe" })
            {
                foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
                {
                    try
                    {
                        using (var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe))
                            if (key?.GetValue(null) is string path && File.Exists(path.Trim('"'))) return path.Trim('"');
                    }
                    catch { }
                }
                string sub = exe == "msedge.exe" ? @"Microsoft\Edge\Application\msedge.exe" : @"Google\Chrome\Application\chrome.exe";
                foreach (var root in new[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                }.Where(r => !string.IsNullOrEmpty(r)))
                {
                    string path = Path.Combine(root, sub);
                    if (File.Exists(path)) return path;
                }
            }
            return null;
        }

        private static string Quote(string s) => "\"" + s + "\"";

        private static void WriteAtomic(string path, byte[] bytes)
        {
            string temp = path + ".part";
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }
    }
}
