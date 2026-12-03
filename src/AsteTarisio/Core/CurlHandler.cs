using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AsteTarisio.Core
{
    /// <summary>
    /// Sends requests through Windows' built-in curl.exe (shipped with Windows 10 1803+ and 11).
    /// tarisio.com answers the .NET Framework web client with a Cloudflare challenge but serves curl normally.
    /// Pacing and retries stay in PoliteHttp; this only carries one request.
    /// </summary>
    public class CurlHandler : HttpMessageHandler
    {
        private readonly string _curlPath;

        public CurlHandler(string curlPath)
        {
            _curlPath = curlPath;
        }

        /// <summary>Windows' own curl.exe, or null if this Windows doesn't have it.</summary>
        public static string FindCurl()
        {
            string path = Path.Combine(Environment.SystemDirectory, "curl.exe");
            return File.Exists(path) ? path : null;
        }

        public static string BuildArguments(string url, string userAgent, string referer, string bodyPath, string headerPath)
        {
            foreach (var value in new[] { url, userAgent, referer, bodyPath, headerPath })
                if (value != null && value.IndexOf('"') >= 0) throw new ArgumentException("Quote character not allowed in curl argument");
            // Only web pages over https: never let a URL from page data make curl read local files or other protocols.
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || uri.Scheme != Uri.UriSchemeHttps)
                throw new ArgumentException("Only https addresses are fetched");

            var sb = new StringBuilder("-sS --compressed --max-time 300 --proto =https --proto-redir =https");
            sb.Append(" -A \"").Append(userAgent).Append('"');
            if (!string.IsNullOrEmpty(referer)) sb.Append(" -e \"").Append(referer).Append('"');
            sb.Append(" -o \"").Append(bodyPath).Append('"');
            sb.Append(" -D \"").Append(headerPath).Append('"');
            sb.Append(" -w \"%{http_code}\"");
            sb.Append(" \"").Append(url).Append('"');
            return sb.ToString();
        }

        /// <summary>Retry-After (in seconds) of the last response in a curl -D header dump.</summary>
        public static TimeSpan? ParseRetryAfter(string headerDump)
        {
            if (string.IsNullOrEmpty(headerDump)) return null;
            int last = headerDump.LastIndexOf("HTTP/", StringComparison.Ordinal);
            string block = last >= 0 ? headerDump.Substring(last) : headerDump;
            var m = Regex.Match(block, @"^retry-after:\s*(\d+)\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline);
            return m.Success ? (TimeSpan?)TimeSpan.FromSeconds(int.Parse(m.Groups[1].Value)) : null;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "AsteTarisio-" + Guid.NewGuid().ToString("N"));
            string bodyPath = tmp + ".body";
            string headerPath = tmp + ".head";
            try
            {
                string args = BuildArguments(request.RequestUri.AbsoluteUri, request.Headers.UserAgent.ToString(),
                    request.Headers.Referrer?.AbsoluteUri, bodyPath, headerPath);
                var psi = new ProcessStartInfo(_curlPath, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };

                using (var process = new Process { StartInfo = psi, EnableRaisingEvents = true })
                {
                    var exited = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    process.Exited += (s, e) => exited.TrySetResult(true);
                    process.Start();
                    Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                    Task<string> stderr = process.StandardError.ReadToEndAsync();

                    using (ct.Register(() => { try { if (!process.HasExited) process.Kill(); } catch { } exited.TrySetCanceled(); }))
                    {
                        await exited.Task.ConfigureAwait(false);
                    }
                    string output = await stdout.ConfigureAwait(false);
                    string error = await stderr.ConfigureAwait(false);
                    process.WaitForExit();

                    if (process.ExitCode == 28) throw new TaskCanceledException("curl timeout");
                    if (process.ExitCode != 0) throw new HttpRequestException("curl exit " + process.ExitCode + ": " + error.Trim());

                    if (!int.TryParse(output.Trim(), out int status) || status == 0)
                        throw new HttpRequestException("curl gave no status: " + output.Trim());

                    byte[] body = File.Exists(bodyPath) ? File.ReadAllBytes(bodyPath) : new byte[0];
                    var response = new HttpResponseMessage((HttpStatusCode)status)
                    {
                        Content = new ByteArrayContent(body),
                        RequestMessage = request,
                    };
                    var retryAfter = ParseRetryAfter(File.Exists(headerPath) ? File.ReadAllText(headerPath) : null);
                    if (retryAfter.HasValue) response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(retryAfter.Value);
                    return response;
                }
            }
            finally
            {
                TryDelete(bodyPath);
                TryDelete(headerPath);
            }
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }
}
