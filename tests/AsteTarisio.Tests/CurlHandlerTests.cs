using System;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class CurlHandlerTests
    {
        [Fact]
        public void BuildArguments_QuotesAndIncludesEverything()
        {
            string args = CurlHandler.BuildArguments(
                "https://tarisio.com/api/lot/3240/3", "Mozilla/5.0 (X)", "https://tarisio.com/auctions/catalog/3240",
                @"C:\t\body", @"C:\t\head");
            Assert.Equal(
                "-sS --compressed --max-time 300 --proto =https --proto-redir =https " +
                "-A \"Mozilla/5.0 (X)\" -e \"https://tarisio.com/auctions/catalog/3240\" " +
                "-o \"C:\\t\\body\" -D \"C:\\t\\head\" -w \"%{http_code}\" \"https://tarisio.com/api/lot/3240/3\"",
                args);
        }

        [Fact]
        public void BuildArguments_NoReferer()
        {
            string args = CurlHandler.BuildArguments("https://x/", "UA", null, "b", "h");
            Assert.DoesNotContain(" -e ", args);
        }

        [Fact]
        public void BuildArguments_RejectsQuotesInUrl()
        {
            Assert.Throws<ArgumentException>(() => CurlHandler.BuildArguments("https://x/\"a", "UA", null, "b", "h"));
        }

        [Theory]
        [InlineData("file:///C:/Windows/win.ini")]
        [InlineData("http://tarisio.com/")]
        [InlineData("ftp://tarisio.com/x")]
        public void BuildArguments_RejectsAnythingButHttps(string url)
        {
            Assert.Throws<ArgumentException>(() => CurlHandler.BuildArguments(url, "UA", null, "b", "h"));
        }

        [Fact]
        public void ParseRetryAfter_ReadsSecondsFromLastResponse()
        {
            string headers = "HTTP/1.1 301 Moved\r\nRetry-After: 5\r\n\r\nHTTP/1.1 429 Too Many Requests\r\nretry-after: 300\r\nServer: cloudflare\r\n\r\n";
            Assert.Equal(TimeSpan.FromSeconds(300), CurlHandler.ParseRetryAfter(headers));
        }

        [Fact]
        public void ParseRetryAfter_None()
        {
            Assert.Null(CurlHandler.ParseRetryAfter("HTTP/1.1 200 OK\r\nServer: cloudflare\r\n\r\n"));
        }
    }
}
