using System;
using System.Windows.Forms;

namespace BeneflexConnect
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetHighDpiMode(HighDpiMode.SystemAware);   // sharp on tablets with high-DPI screens

            // watches mouse / keyboard activity for the automatic lock (problem C)
            Application.AddMessageFilter(IdleWatcher.Instance);

            // load settings, then the (encrypted) data file
            Database.LoadSettings();
            Database.Initialize();

            Application.Run(new LoginForm());
        }
    }
}
