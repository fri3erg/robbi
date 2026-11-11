using System;
using System.Windows;
using System.Windows.Threading;
using AsteTarisio.Core;

namespace AsteTarisio
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += OnUnhandled;
            base.OnStartup(e);
        }

        private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Log.Write(AppDomain.CurrentDomain.BaseDirectory, "Unhandled: " + e.Exception);
            MessageBox.Show("Si è verificato un problema imprevisto. Il programma resta aperto: puoi riprovare.",
                "Aste Tarisio", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
        }
    }
}
