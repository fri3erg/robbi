using System;
using System.Windows;
using System.Windows.Threading;
using AsteTarisio.Core;

namespace AsteTarisio
{
    public partial class App : Application
    {
        /// <summary>Where Risultati, settings and photos live: next to the exe, or local app data if Windows refuses.</summary>
        public static readonly string DataDir;

        static App()
        {
            DataDir = DataFolder.Choose(AppDomain.CurrentDomain.BaseDirectory,
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbedded;
        }

        /// <summary>Loads libraries shipped inside the exe (PdfSharp), so the program stays a single file.</summary>
        private static System.Reflection.Assembly ResolveEmbedded(object sender, ResolveEventArgs args)
        {
            string name = new System.Reflection.AssemblyName(args.Name).Name;
            using (var stream = typeof(App).Assembly.GetManifestResourceStream("Embedded." + name + ".dll"))
            {
                if (stream == null) return null;
                var bytes = new byte[stream.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = stream.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
                return System.Reflection.Assembly.Load(bytes);
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += OnUnhandled;
            base.OnStartup(e);
        }

        private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Log.Write(DataDir, "Unhandled: " + e.Exception);
            MessageBox.Show("Si è verificato un problema imprevisto. Il programma resta aperto: puoi riprovare.",
                "Aste Tarisio", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
        }
    }
}
