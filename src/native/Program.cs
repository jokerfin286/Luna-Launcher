using System;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Windows.Forms;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

[assembly: AssemblyTitle("Luna Launcher")]
[assembly: AssemblyProduct("Luna Launcher")]
[assembly: AssemblyVersion("2.2.0.0")]

namespace Luna
{
    internal static class Program
    {
        internal static string Home, Tools;
        public static Stream Resource(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }
        static byte[] Bytes(string name)
        {
            using(var src=Resource(name))
            using(var copy=new MemoryStream()) {
                src.CopyTo(copy);
                return copy.ToArray();
            }
        }
        static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            string name=new AssemblyName(args.Name).Name;
            if(name!="Microsoft.Web.WebView2.Core" && name!="Microsoft.Web.WebView2.WinForms") return null;
            return Assembly.Load(Bytes(name+".dll"));
        }
        static void Extract(string file,string relative=null)
        {
            byte[] data=Bytes(file);
            string dest=Path.Combine(Tools,relative??file);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            using(var hash=SHA256.Create()) {
                if(File.Exists(dest)) {
                    using(var existing=File.OpenRead(dest)) {
                        if(Convert.ToBase64String(hash.ComputeHash(existing))==Convert.ToBase64String(hash.ComputeHash(data))) return;
                    }
                }
            }
            Json.Atomic(dest,data,false);
        }

        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindow(string className,string title);
        [DllImport("user32.dll")]
        static extern bool ShowWindowAsync(IntPtr window,int command);
        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr window);

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LunaLauncher");
            string mutexName="Local\\Luna_Launcher_01";
#if INSPECT
            Home=Path.GetFullPath(Environment.GetEnvironmentVariable("LUNA_TEST_HOME"));
            mutexName+="_Preview_"+Path.GetFileName(Home);
#endif
            using(var guard=new Mutex(false,mutexName)) {
                bool acquired;
                try { acquired=guard.WaitOne(0); } catch(AbandonedMutexException) { acquired=true; }
                if(!acquired) {
                    var handle=FindWindow(null,"Luna Launcher");
                    if(handle!=IntPtr.Zero) {
                        if(IsIconic(handle))ShowWindowAsync(handle,9);
                        SetForegroundWindow(handle);
                    } else MessageBox.Show("Окно Luna уже открывается.","Luna");
                    return;
                }
                try {
                    Tools=Path.Combine(Home,"bin","5.0.6-4402");
                    Directory.CreateDirectory(Tools);
                    Extract("WebView2Loader.dll"); Extract("portablemc.exe");
                    foreach(string name in Assembly.GetExecutingAssembly().GetManifestResourceNames())
                        if(name.StartsWith("ui/",StringComparison.Ordinal))Extract(name,"web220/"+name.Substring(3));
                    AppDomain.CurrentDomain.AssemblyResolve+=Resolve;
                    ShowWindow();
                } catch(Exception ex) {
#if INSPECT
                    File.WriteAllText(Path.Combine(Home,"error.txt"),ex.ToString());
#else
                    MessageBox.Show(ex is Rule ? ex.Message : "Не удалось запустить Luna. Проверьте WebView2 Runtime, .NET Framework 4.8 и доступ к папке данных. ("+ex.GetType().Name+")","Luna",MessageBoxButtons.OK,MessageBoxIcon.Error);
#endif
                } finally { guard.ReleaseMutex(); }
            }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ShowWindow()
        {
            Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(Tools);
            Application.Run(new Window());
        }
    }
}
