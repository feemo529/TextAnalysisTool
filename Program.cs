using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace TextAnalysisTool.NET
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                {
                    string msg = "Unhandled exception: " + (e.ExceptionObject as Exception)?.ToString();
                    try { File.WriteAllText(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "crash.log"), msg); } catch { }
                    MessageBox.Show(msg, "TextAnalysisTool.NET Crash", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                Application.ThreadException += (s, e) =>
                {
                    string msg = "Thread exception: " + e.Exception.ToString();
                    try { File.WriteAllText(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "crash.log"), msg); } catch { }
                    MessageBox.Show(msg, "TextAnalysisTool.NET Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                Settings.Load();
                new CTextAnalysisTool().Run(args);
                Settings.Save();
            }
            catch (Exception ex)
            {
                string msg = "Fatal: " + ex.ToString();
                try { File.WriteAllText(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "crash.log"), msg); } catch { }
                MessageBox.Show(msg, "TextAnalysisTool.NET Fatal Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}