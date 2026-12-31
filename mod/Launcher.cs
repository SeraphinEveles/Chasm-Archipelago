using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("Chasm AP")]
[assembly: AssemblyVersion("1.1.0.0")]
// Same target as Chasm.exe, so the .NET runtime treats the game exactly as it normally does.
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.0")]

namespace ChasmAP
{
    // Starts the untouched Chasm.exe inside this process, with the patches applied in memory only.
    static class Launcher
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int MessageBoxW(IntPtr h, string text, string caption, uint type);

        static void Main(string[] args)
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            try
            {
                Directory.SetCurrentDirectory(dir);
                Log.Open(dir);
                if (!File.Exists(Path.Combine(dir, "Chasm.exe")))
                    throw new FileNotFoundException("ChasmAP.exe has to sit in the same folder as Chasm.exe.");
                // Tells Steam which game this is, because Steam did not start it itself.
                Environment.SetEnvironmentVariable("SteamAppId", "312200");
                Environment.SetEnvironmentVariable("SteamGameId", "312200");
                Assembly game = Assembly.Load("Chasm");
                CheckVersion(game);
                ApClient client;
                var choice = ConnectDialog.Ask(dir, out client);
                Log.Write("Chosen: " + choice);
                if (choice == ConnectDialog.Choice.Quit) return;
                Prepare(client);
                var main = (Action<string[]>)Delegate.CreateDelegate(typeof(Action<string[]>), game.EntryPoint);
                Log.Write("Starting the game");
                main(args);
                Log.Write("Game closed");
            }
            catch (Exception e)
            {
                Log.Write("FATAL " + e);
                try { MessageBoxW(IntPtr.Zero, e.GetBaseException().Message + "\n\nDetails are in ChasmAP-log.txt. Your normal Chasm still starts from Steam.", "Chasm AP", 0x10); } catch { }
            }
        }

        static void CheckVersion(Assembly game)
        {
            var f = game.GetType("Chasm.Program").GetField("BuildNumber", BindingFlags.Public | BindingFlags.Static | BindingFlags.NonPublic);
            string v = f == null ? "unknown" : (string)f.GetRawConstantValue();
            Log.Write("Chasm version " + v);
            if (v != "1.113") Log.Write("WARNING: this build was made for 1.113");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Prepare(ApClient client) { ApGame.Client = client; ApGame.EffectFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ChasmAP-effects.txt"); Patches.Apply(); }
    }

    static class Log
    {
        static readonly object Gate = new object();
        static string path;

        public static void Open(string dir)
        {
            foreach (var d in new[] { dir, Environment.GetFolderPath(Environment.SpecialFolder.Personal) })
            {
                try
                {
                    string p = Path.Combine(d, "ChasmAP-log.txt");
                    File.WriteAllText(p, "");
                    path = p;
                    break;
                }
                catch { }
            }
            Write("Chasm AP 1.1.0 (build 30 Dec 2026 b), " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ", .NET " + Environment.Version);
        }

        public static void Write(string s)
        {
            if (path == null) return;
            lock (Gate) { try { File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss ") + s + "\r\n"); } catch { } }
        }
    }
}
