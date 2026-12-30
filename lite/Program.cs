using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WhatsApp4BusinessLite
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        public static string BaseAppDataDir { get; private set; }

        [STAThread]
        private static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }

            BaseAppDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WhatsApp4BusinessLite"
            );
            Directory.CreateDirectory(BaseAppDataDir);

            // 1. Hook AssemblyResolve BEFORE any method referencing WebView2 is JIT-compiled
            AppDomain.CurrentDomain.AssemblyResolve += OnResolveEmbeddedAssembly;

            // 2. Extract tiny native WebView2Loader.dll matching OS/process architecture
            string arch = Environment.Is64BitProcess ? "x64" : "x86";
            string loaderDir = Path.Combine(BaseAppDataDir, "native", arch);
            Directory.CreateDirectory(loaderDir);
            string loaderPath = Path.Combine(loaderDir, "WebView2Loader.dll");
            ExtractResourceIfMissing($"Embedded.WebView2Loader_{arch}.dll", loaderPath);

            bool selfTest = args != null && args.Length > 0 && args[0] == "--self-test";
            return LaunchWebView2App(loaderDir, selfTest);
        }

        private static Assembly OnResolveEmbeddedAssembly(object sender, ResolveEventArgs args)
        {
            string shortName = new AssemblyName(args.Name).Name;
            string resName = "Embedded." + shortName + ".dll";
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName))
            {
                if (stream == null) return null;
                byte[] buffer = new byte[stream.Length];
                int read = 0;
                while (read < buffer.Length)
                {
                    int n = stream.Read(buffer, read, buffer.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
                return Assembly.Load(buffer);
            }
        }

        private static void ExtractResourceIfMissing(string resourceName, string targetPath)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (stream == null) return;
                if (File.Exists(targetPath))
                {
                    FileInfo fi = new FileInfo(targetPath);
                    if (fi.Length == stream.Length) return;
                }
                try
                {
                    using (FileStream fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.Read))
                    {
                        stream.CopyTo(fs);
                    }
                }
                catch
                {
                    // Another instance may already hold WebView2Loader.dll loaded
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int LaunchWebView2App(string loaderDir, bool selfTest)
        {
            Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(loaderDir);

            string version = null;
            try
            {
                version = Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString();
            }
            catch
            {
                version = null;
            }

            if (selfTest)
            {
                File.WriteAllText(
                    Path.Combine(BaseAppDataDir, "selftest.txt"),
                    "SELF_TEST_OK: WebView2=" + (version ?? "NOT_INSTALLED")
                );
                return string.IsNullOrEmpty(version) ? 2 : 0;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (string.IsNullOrEmpty(version))
            {
                DialogResult dr = MessageBox.Show(
                    "محرك Microsoft Edge WebView2 الخفيف غير مثبت على هذه النسخة من ويندوز.\n\nهل تريد تحميله وتثبيته تلقائياً الآن (حجمه 1.7 ميجا فقط من مايكروسوفت) لتشغيل البرنامج بأقل استهلاك رام؟",
                    "WhatsApp 4 Business Lite",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information,
                    MessageBoxDefaultButton.Button1,
                    MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign
                );
                if (dr == DialogResult.Yes)
                {
                    try
                    {
                        string setupPath = Path.Combine(Path.GetTempPath(), "MicrosoftEdgeWebview2Setup.exe");
                        using (var wc = new System.Net.WebClient())
                        {
                            wc.DownloadFile("https://go.microsoft.com/fwlink/p/?LinkId=2124703", setupPath);
                        }
                        var p = Process.Start(new ProcessStartInfo(setupPath, "/install") { UseShellExecute = true });
                        if (p != null) p.WaitForExit();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("تعذر التحميل التلقائي: " + ex.Message);
                        return 1;
                    }
                }
                else
                {
                    return 0;
                }
            }

            Application.Run(new MainForm());
            return 0;
        }
    }
}
