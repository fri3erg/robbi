using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using PdfSharp.Pdf.IO;

namespace AsteTarisio.Core
{
    /// <summary>
    /// The real document tools: Windows' built-in PDF renderer (Windows.Data.Pdf) for the cover picture,
    /// Edge or Chrome in headless mode to print the lot page, PdfSharp (embedded in the exe) to join PDFs.
    /// </summary>
    public class DocumentTools : IDocumentTools
    {
        private static readonly TimeSpan PrintTimeout = TimeSpan.FromMinutes(3);
        private readonly string _browserProfile;

        /// <param name="browserProfile">A private browser profile folder, so Rob's own browser is never touched.</param>
        public DocumentTools(string browserProfile) => _browserProfile = browserProfile;

        public Task RenderCoverAsync(string pdfPath, string jpgPath, CancellationToken ct) =>
            Task.Run(async () =>
            {
                var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(Path.GetFullPath(pdfPath)).AsTask(ct).ConfigureAwait(false);
                var doc = await Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(file).AsTask(ct).ConfigureAwait(false);
                using (var page = doc.GetPage(0))
                using (var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream())
                {
                    var options = new Windows.Data.Pdf.PdfPageRenderOptions
                    {
                        DestinationWidth = 800,
                        BitmapEncoderId = Windows.Graphics.Imaging.BitmapEncoder.JpegEncoderId,
                    };
                    await page.RenderToStreamAsync(stream, options).AsTask(ct).ConfigureAwait(false);
                    var bytes = new byte[stream.Size];
                    using (var s = stream.AsStreamForRead())
                    {
                        int read = 0;
                        while (read < bytes.Length)
                        {
                            int n = s.Read(bytes, read, bytes.Length - read);
                            if (n <= 0) break;
                            read += n;
                        }
                    }
                    WriteAtomic(jpgPath, bytes);
                }
            }, ct);

        public async Task PrintToPdfAsync(string htmlPath, string pdfPath, CancellationToken ct)
        {
            string browser = FindBrowser() ?? throw new BrowserMissingException();
            Directory.CreateDirectory(_browserProfile);
            string url = new Uri(Path.GetFullPath(htmlPath)).AbsoluteUri;
            var args = string.Join(" ", new[]
            {
                "--headless", "--disable-gpu", "--no-first-run", "--no-default-browser-check", "--disable-extensions",
                "--user-data-dir=" + Quote(_browserProfile), "--no-pdf-header-footer", "--virtual-time-budget=30000",
                "--print-to-pdf=" + Quote(Path.GetFullPath(pdfPath)), Quote(url),
            });
            var psi = new ProcessStartInfo(browser, args) { UseShellExecute = false, CreateNoWindow = true };
            using (var process = Process.Start(psi))
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeout.CancelAfter(PrintTimeout);
                try
                {
                    await Task.Run(() => { while (!process.WaitForExit(250)) timeout.Token.ThrowIfCancellationRequested(); }, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    try { process.Kill(); } catch { }
                    ct.ThrowIfCancellationRequested();
                    throw new TimeoutException("The browser did not finish printing within " + PrintTimeout.TotalMinutes + " minutes");
                }
            }
            if (!File.Exists(pdfPath) || new FileInfo(pdfPath).Length < 100)
                throw new IOException("The browser wrote no PDF");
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
