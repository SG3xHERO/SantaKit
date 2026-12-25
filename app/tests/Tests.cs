using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SantaKitApp
{
    /// <summary>santa test. Works on a made-up game folder, never on the real one.</summary>
    public static class Tests
    {
        static int bad;
        static void Is(bool ok, string what)
        {
            Console.WriteLine((ok ? "ok    " : "WRONG ") + what);
            if (!ok) bad++;
        }

        static void Fails(Action a, string what)
        {
            try { a(); Is(false, what); } catch (Exception) { Is(true, what); }
        }

        static byte[] Zip(params string[] files)
        {
            var m = new MemoryStream();
            using (var z = new ZipArchive(m, ZipArchiveMode.Create, true))
                for (int i = 0; i < files.Length; i += 2)
                    using (var w = new StreamWriter(z.CreateEntry(files[i]).Open())) w.Write(files[i + 1]);
            return m.ToArray();
        }

        static string Mod(string id, string more) { return "{ // a comment\n \"id\": \"" + id + "\", \"name\": \"" + id + "\", \"version\": \"1.0.0\", \"category\": \"Weapons\"," + more + " }"; }

        [STAThread]
        public static int Main(string[] args)
        {
            var dir = Path.Combine(Path.GetTempPath(), "santakit-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllText(Path.Combine(dir, Game.Exe), "");
                Folder(dir);
                Studio(dir);
                Releases();
                if (args.Length > 0) Pictures(dir, args[0]);
            }
            finally { Directory.Delete(dir, true); }
            return bad;
        }

        static void Folder(string dir)
        {
            var g = new Game(dir);
            Func<string, string> at = f => Path.Combine(dir, f);
            Is(Game.Is(dir) && !Game.Is(dir + "x") && !g.Installed && g.Version == null, "an empty game");
            Is(Game.Libraries("\"path\"\t\t\"D:\\\\Steam Games\"").Single() == @"D:\Steam Games", "Steam's library list");
            Fails(() => g.Install(Zip("a.txt", "a"), "1.0.0"), "refuses a zip that is not SantaKit");

            g.Install(Zip("winhttp.dll", "w", "BepInEx/plugins/SantaKit.dll", "1", "Mods/old/mod.json", Mod("old", ""), "Mods/gun/mod.json", Mod("gun", "\"entry\":\"Gun.dll\",")), "1.0.0");
            Is(g.Installed && g.On && g.Version == "1.0.0" && g.Mods().Count == 2 && g.ComesWithKit("gun"), "installs");
            Is(g.Mods().Single(m => m.Id == "gun").Code && !g.Mods().Single(m => m.Id == "old").Code, "knows which mods have code");

            Is(g.Add(Zip("mine/mod.json", Mod("mine", ""), "mine/weapons/a.json", "{}", "mine/b.txt", "b"), null) == "mine" && !g.ComesWithKit("mine"), "adds a mod");
            g.Add(Zip("mine/mod.json", Mod("mine", ""), "mine/weapons/a.json", "{ }"), "mine");
            Is(File.ReadAllText(at(@"Mods\mine\weapons\a.json")) == "{ }" && !File.Exists(at(@"Mods\mine\b.txt")), "updates a mod and drops its old files");
            Fails(() => g.Add(Zip("mine/mod.json", Mod("mine", "")), "other"), "refuses another mod than the one asked for");
            Fails(() => g.Add(Zip("../../evil.txt", "x", "mine/mod.json", Mod("mine", "")), null), "refuses files outside the folder");
            Fails(() => g.Add(Zip("x/mod.json", Mod("..", "")), null), "refuses a bad id");
            Fails(() => g.Delete(".."), "does not delete by a bad id");

            g.Switch("gun", false);
            Is(!g.Mods().Single(m => m.Id == "gun").On && g.Mods().Count(m => m.On) == 2, "switches a mod off");
            g.On = false;
            Is(!g.On && !File.Exists(at("winhttp.dll")), "switches SantaKit off");
            g.Install(Zip("winhttp.dll", "w2", "BepInEx/plugins/SantaKit.dll", "2", "Mods/gun/mod.json", Mod("gun", "")), "1.1.0");
            Is(g.Version == "1.1.0" && !g.On && File.ReadAllText(at("winhttp.dll.off")) == "w2", "an update stays switched off");
            Is(!Directory.Exists(at(@"Mods\old")) && g.Mods().Any(m => m.Id == "mine") && !g.Mods().Single(m => m.Id == "gun").On, "an update keeps your mods and settings");
            g.On = true;
            g.Remove();
            Is(!g.Installed && !File.Exists(at("winhttp.dll")) && !Directory.Exists(at(@"Mods\gun")) && g.Mods().Single().Id == "mine" && Game.Is(dir), "removes only what it installed");
        }

        static string Ask(string url, string key, string method, byte[] body)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.Method = method;
            if (key != null) r.Headers["X-SantaKit"] = key;
            if (body != null) using (var s = r.GetRequestStream()) s.Write(body, 0, body.Length);
            try { using (var a = (HttpWebResponse)r.GetResponse()) return (int)a.StatusCode + new StreamReader(a.GetResponseStream()).ReadToEnd(); }
            catch (WebException e) { using (var a = (HttpWebResponse)e.Response) return ((int)a.StatusCode).ToString(); }
        }

        static void Studio(string dir)
        {
            using (var s = new StudioServer(() => new Game(dir)))
            {
                var key = s.Address(null).Split('=')[1];
                Is(Ask(s.Url, null, "GET", null).Contains("<html"), "serves the Studio");
                Is(Ask(s.Url + "app.js", null, "GET", null).Length > 1000 && Ask(s.Url + "nope.js", null, "GET", null) == "404", "serves its files and nothing else");
                Is(Ask(s.Url + "api/mods", null, "GET", null) == "403" && Ask(s.Url + "api/mods", "wrong", "GET", null) == "403", "needs the key");
                Is(Ask(s.Url + "api/mods", key, "GET", null).Contains("\"mine\""), "lists mods");
                Is(Ask(s.Url + "api/mod?id=fresh&new=1", key, "POST", Zip("fresh/mod.json", Mod("fresh", ""))) == "200" && File.Exists(Path.Combine(dir, @"Mods\fresh\mod.json")), "saves a mod into the game");
                Is(Ask(s.Url + "api/mod?id=fresh&new=1", key, "POST", Zip("fresh/mod.json", Mod("fresh", ""))) == "400", "does not write over another mod");
                Is(Ask(s.Url + "api/mod?id=..", key, "GET", null) == "400", "does not read outside Mods");
            }
        }

        static void Releases()
        {
            Is(Game.Newer("1.10.0", "1.9.0") && !Game.Newer("1.0.0", "1.0.0") && Game.Newer("1.0.0", "0.0.0") && !Game.Newer("junk", "1.0.0"), "compares versions");
            var r = Web.ReadRelease("{\"tag_name\":\"v1.2.0\",\"assets\":[" + string.Join(",", new[] { "SantaKit-1.2.0.zip", "SantaKit-Setup.exe", "SantaKit-Studio.zip", "SHA256SUMS.txt" }.Select(n => "{\"name\":\"" + n + "\",\"size\":5,\"digest\":\"sha256:ab\",\"browser_download_url\":\"https://x/" + n + "\"}")) + "]}");
            Is(r.Version == "1.2.0" && r.Kit.Url.EndsWith("1.2.0.zip") && r.App.Sha256 == "ab" && r.Studio.Url.EndsWith("Studio.zip"), "reads a GitHub release");
            var system = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            Is(Signature.Valid(Path.Combine(system, "explorer.exe")) || Signature.Valid(typeof(object).Assembly.Location), "accepts a signed file");
            Is(!Signature.Valid(typeof(Tests).Assembly.Location), "refuses an unsigned file");
            string signed = typeof(object).Assembly.Location, same = typeof(Uri).Assembly.Location, unsigned = typeof(Tests).Assembly.Location;
            Fails(() => Signature.SamePublisher(signed, unsigned), "a signed app refuses an unsigned update");
            Signature.SamePublisher(signed, same);
            Signature.SamePublisher(unsigned, unsigned);
            Is(true, "takes an update from the same publisher");
        }

        // The real window, drawn off the screen.
        static void Pictures(string dir, string to)
        {
            new Application();
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            Directory.CreateDirectory(to);
            var w = new App().Open(null);
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.Left = -6000;
            w.ShowActivated = false;
            w.ShowInTaskbar = false;
            w.Show();
            foreach (var tab in new[] { "Home", "Mods", "Get", "Settings" })
            {
                ((RadioButton)w.FindName("Tab" + tab)).IsChecked = true;
                var wait = new DispatcherFrame();
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                t.Tick += (s, e) => { t.Stop(); wait.Continue = false; };
                t.Start();
                Dispatcher.PushFrame(wait);
                var root = (FrameworkElement)w.Content;
                var b = new RenderTargetBitmap((int)root.ActualWidth * 2, (int)root.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32);
                var back = new DrawingVisual();
                using (var d = back.RenderOpen()) d.DrawRectangle(w.Background, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                b.Render(back);
                b.Render(root);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(b));
                using (var f = File.Create(Path.Combine(to, tab + ".png"))) png.Save(f);
            }
            w.Close();
        }
    }
}
