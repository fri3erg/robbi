using System;
using System.IO;
using System.Text;

namespace AsteTarisio.Tests
{
    public static class TestFiles
    {
        public static string Read(string name) =>
            File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Fixtures", name), new UTF8Encoding(false));
    }
}
