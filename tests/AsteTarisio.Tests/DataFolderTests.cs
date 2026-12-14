using System;
using System.IO;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class DataFolderTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "AsteTarisioData-" + Guid.NewGuid().ToString("N"));

        public DataFolderTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        [Fact]
        public void Choose_KeepsTheExeFolderWhenWritable()
        {
            string exeDir = Path.Combine(_dir, "exe");
            Directory.CreateDirectory(exeDir);
            Assert.Equal(exeDir, DataFolder.Choose(exeDir, Path.Combine(_dir, "local")));
            Assert.Empty(Directory.GetFiles(exeDir, "*", SearchOption.AllDirectories)); // the probe is cleaned up
        }

        [Fact]
        public void Choose_FallsBackWhenTheExeFolderRefusesWrites()
        {
            // "Risultati" is a file, so nothing can be written under it.
            string exeDir = Path.Combine(_dir, "exe");
            Directory.CreateDirectory(exeDir);
            File.WriteAllText(Path.Combine(exeDir, "Risultati"), "");
            string local = Path.Combine(_dir, "local");

            string chosen = DataFolder.Choose(exeDir, local);

            Assert.Equal(Path.Combine(local, "AsteTarisio"), chosen);
            Assert.True(Directory.Exists(chosen));
        }
    }
}
