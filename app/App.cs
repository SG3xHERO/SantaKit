using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SantaKitApp
{
    /// <summary>The window. What it does to the game is in Game.cs.</summary>
    public class App
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Contains("--uninstall")) return Setup.Uninstall(args.Contains("--quiet"));
            bool first;
            using (var mutex = new Mutex(true, "SantaKit.App", out first))
            {
                if (args.Contains("--updated"))
                {
                    // The old version started this one and is closing.
                    try { first = first || mutex.WaitOne(10000); } catch (AbandonedMutexException) { first = true; }
                }
                if (!first && Tell(args.FirstOrDefault() ?? "")) return 0;
                Setup.CleanUp();
                var app = new Application();
                app.DispatcherUnhandledException += (s, e) =>
                {
                    MessageBox.Show(e.Exception.Message, "SantaKit", MessageBoxButton.OK, MessageBoxImage.Error);
                    e.Handled = true;
                };
                return app.Run(new App().Open(args.FirstOrDefault()));
            }
        }

        // ---- one window: a second start hands over what it was asked and closes ----
        static bool Tell(string what)
        {
            try
            {
                using (var p = new NamedPipeClientStream(".", "SantaKit.App", PipeDirection.Out))
                {
                    p.Connect(1500);
                    using (var w = new StreamWriter(p)) w.Write(what);
                    return true;
                }
            }
            catch (Exception) { return false; }
        }

        void Hear()
        {
            while (true)
            {
                try
                {
                    using (var p = new NamedPipeServerStream("SantaKit.App", PipeDirection.In))
                    {
                        p.WaitForConnection();
                        var what = new StreamReader(p).ReadToEnd();
                        window.Dispatcher.BeginInvoke((Action)(() =>
                        {
                            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                            window.Activate();
                            Asked(what);
                        }));
                    }
                }
                catch (IOException) { Thread.Sleep(500); }
            }
        }

        Window window;
        Game game;
        Release latest;
        StudioServer studio;
        bool busy, offline;
        Action go, other;

        T Find<T>(string name) where T : class { return (T)window.FindName(name); }
        Button Button(string name) { return Find<Button>(name); }

        public static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

        public Window Open(string arg)
        {
            window = (Window)XamlReader.Load(Resource("Window.xaml"));
            var icon = BitmapFrame.Create(Resource("icon.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            window.Icon = icon;
            Find<Image>("Picture").Source = BitmapFrame.Create(Resource("home.jpg"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Find<TextBlock>("About").Text = "SantaKit app " + Setup.Version + ". Free and open source, on GitHub. A fan-made add-on, not made by the game's developers.";
            foreach (var t in new[] { "Home", "Mods", "Get", "Settings" })
            {
                var tab = t;
                Find<RadioButton>("Tab" + t).Checked += (s, e) => Show(tab);
            }
            Button("Go").Click += (s, e) => go();
            Button("Other").Click += (s, e) => other();
            Button("Studio").Click += (s, e) => Studio(null);
            Button("Site").Click += (s, e) => Start(Web.Site + "/mods");
            Button("Choose").Click += (s, e) => Choose();
            Button("OpenMods").Click += (s, e) => { if (Need()) { Directory.CreateDirectory(game.ModsDir); Start(game.ModsDir); } };
            Button("AddZip").Click += (s, e) => AddZip();
            Button("Restart").Click += (s, e) => { Setup.StartNew(); window.Close(); };
            Find<CheckBox>("Auto").IsChecked = Setup.Auto;
            Find<CheckBox>("Auto").Click += async (s, e) => { Setup.Auto = Find<CheckBox>("Auto").IsChecked == true; await Updates(); };
            Button("RemoveKit").Click += (s, e) => RemoveKit();
            Button("RemoveApp").Click += (s, e) => { if (Ask("Uninstall this app? SantaKit stays in the game.")) { Setup.Uninstall(true); window.Close(); } };
            Find<CheckBox>("Enabled").Click += (s, e) => Try(() => game.On = Find<CheckBox>("Enabled").IsChecked == true);
            var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            wait.Tick += (s, e) => { wait.Stop(); LoadSite(); };
            Find<TextBox>("Search").TextChanged += (s, e) => { wait.Stop(); wait.Start(); };
            window.Activated += (s, e) => { if (!busy) Refresh(); };
            window.Closed += (s, e) => { if (studio != null) studio.Dispose(); };
            var folder = Setup.Folder;
            if (!Game.Is(folder)) folder = Game.Find();
            if (folder != null) game = new Game(folder);
            window.ContentRendered += async (s, e) =>
            {
                new Thread(Hear) { IsBackground = true }.Start();
                await Look();
                await Updates();
                Asked(arg);
                // People leave the app open, so it looks again now and then.
                var again = new DispatcherTimer { Interval = TimeSpan.FromHours(3) };
                again.Tick += async (x, y) => { if (!busy) { await Look(); await Updates(); } };
                again.Start();
            };
            Refresh();
            return window;
        }

        // ---- small things ----
        void Say(string text) { Find<TextBlock>("Status").Text = text; }
        bool Ask(string text) { return MessageBox.Show(window, text, "SantaKit", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes; }
        static void Start(string what) { Process.Start(new ProcessStartInfo(what) { UseShellExecute = true }); }

        bool Need()
        {
            if (game != null) return true;
            Say("Choose the game's folder in Settings first.");
            return false;
        }

        static string Plain(Exception e)
        {
            if (e is HttpRequestException || e is TaskCanceledException) return "No answer from the internet. Check your connection and try again.";
            if (e is UnauthorizedAccessException) return "Windows does not allow changes in the game's folder. Close the game, or start this app as administrator.";
            return e.Message;
        }

        void Try(Action a)
        {
            try { a(); } catch (Exception e) { Say(Plain(e)); }
            Refresh(false);
        }

        async Task Work(string text, Func<Task<string>> f)
        {
            if (busy) return;
            busy = true;
            Say(text);
            var bar = Find<ProgressBar>("Busy");
            bar.Visibility = Visibility.Visible;
            bar.IsIndeterminate = true;
            Refresh(false);
            string done;
            try { done = await f(); } catch (Exception e) { done = Plain(e); }
            busy = false;
            bar.Visibility = Visibility.Collapsed;
            Refresh(false);
            Say(done);
        }

        void Progress(double k)
        {
            var bar = Find<ProgressBar>("Busy");
            bar.IsIndeterminate = false;
            bar.Value = k * 100;
        }

        void Show(string tab)
        {
            foreach (var t in new[] { "Home", "Mods", "Get", "Settings" }) Find<FrameworkElement>(t).Visibility = t == tab ? Visibility.Visible : Visibility.Collapsed;
            if (tab == "Get") LoadSite();
            Refresh();
        }

        async Task Look()
        {
            await Work("Looking for updates", async () =>
            {
                try
                {
                    latest = await Web.Latest();
                    offline = false;
                    return latest == null ? "There is no release on GitHub yet." : "";
                }
                catch (Exception) { offline = true; throw; }
            });
        }

        // ---- updates ----
        string appReady;

        bool AppUpdate { get { return latest != null && latest.App != null && Game.Newer(latest.Version, appReady ?? Setup.Version); } }
        bool StudioUpdate { get { return latest != null && latest.Studio != null && Game.Newer(latest.Version, Setup.Version) && Game.Newer(latest.Version, Setup.StudioVersion); } }
        bool KitUpdate { get { return latest != null && latest.Kit != null && game != null && game.Installed && Game.Newer(latest.Version, game.Version); } }

        /// <summary>Brings the app, the Studio and SantaKit to the newest release on GitHub. A game that is running is left alone until the next look.</summary>
        async Task Updates()
        {
            if (!Setup.Auto || !Setup.Here) return;
            bool kit = KitUpdate && game.Version != "0.0.0" && !game.Running;
            if (!AppUpdate && !StudioUpdate && !kit) return;
            await Work("Updating to " + latest.Version, async () =>
            {
                if (StudioUpdate) await UpdateStudio();
                if (AppUpdate) await UpdateApp();
                if (kit) await UpdateKit();
                return appReady != null ? "Version " + latest.Version + " is ready. Restart the app to use it." : "Updated to " + latest.Version + ".";
            });
        }

        /// <summary>santakit://update, from the button in the game's menu. The game is closing at that moment.</summary>
        async Task UpdateNow()
        {
            Find<RadioButton>("TabHome").IsChecked = true;
            for (int i = 0; i < 120 && (busy || game != null && game.Running); i++)
            {
                if (!busy) Say("Waiting for the game to close");
                await Task.Delay(500);
            }
            await Look();
            if (offline || busy) return;
            if (!KitUpdate) { Say("You have the newest version."); return; }
            if (game.Running) { Say("Close the game first, then press Update."); return; }
            await Work("Updating to " + latest.Version, async () =>
            {
                await UpdateKit();
                if (Setup.Here && StudioUpdate) await UpdateStudio();
                if (Setup.Here && AppUpdate) await UpdateApp();
                return "Updated to " + latest.Version + ". Press Play.";
            });
        }

        async Task UpdateKit()
        {
            var zip = await Web.Download(latest.Kit.Url, latest.Kit.Sha256, Progress);
            await Task.Run(() => game.Install(zip, latest.Version));
        }

        async Task UpdateStudio()
        {
            var zip = await Web.Download(latest.Studio.Url, latest.Studio.Sha256, Progress);
            await Task.Run(() => Setup.InstallStudio(zip, latest.Version));
        }

        async Task UpdateApp()
        {
            var exe = await Web.Download(latest.App.Url, latest.App.Sha256, Progress);
            await Task.Run(() => Setup.Install(exe));
            appReady = latest.Version;
            Button("Restart").Visibility = Visibility.Visible;
        }

        // ---- home ----
        void Refresh(bool lists = true)
        {
            string title, text, button, second = "What is in it?";
            other = () => Start(Web.Site);
            bool can = !busy;
            var update = KitUpdate;
            if (game == null)
            {
                title = "Where is the game?";
                text = "Long Live Santa! is not in your Steam libraries. If you have it somewhere else, choose its folder. Right-click it in Steam and choose Manage, Browse local files to see where it is.";
                button = "Choose the folder";
                go = Choose;
                second = "Get it on Steam";
                other = () => Start("steam://store/" + Game.AppId);
            }
            else if (!game.Installed)
            {
                title = "Long Live Santa! just got a lot sillier";
                text = "Rocket sleighs, howitzers, skateparks, bots, dances and new game modes. Your original game stays as it is, and you can switch back at any time.";
                button = "Install SantaKit";
                go = Install;
                can &= latest != null && latest.Kit != null || offline;
            }
            else if (update)
            {
                title = "SantaKit " + latest.Version + " is here";
                text = game.Version == "0.0.0" ? "Update to the newest version." : "You have " + game.Version + ". Your own mods stay as they are. Everyone you play with needs the same version.";
                button = "Update";
                go = Install;
                second = "Play without updating";
                other = Play;
            }
            else
            {
                title = game.On ? "Ready to play" : "SantaKit is switched off";
                text = game.On ? "Host a game and choose which mods are on. Friends type your code and get the mods by themselves." : "Play starts the original game. Switch SantaKit on in Settings.";
                button = "Play";
                go = Play;
                second = "Get more mods";
                other = () => Find<RadioButton>("TabGet").IsChecked = true;
            }
            Find<TextBlock>("Title").Text = title;
            Find<TextBlock>("Text").Text = text;
            Button("Go").Content = button;
            Button("Go").IsEnabled = can;
            Button("Other").Content = second;
            Find<TextBox>("Folder").Text = game == null ? "" : game.Folder;
            Find<CheckBox>("Enabled").IsChecked = game != null && game.Installed && game.On;
            Find<CheckBox>("Enabled").IsEnabled = game != null && game.Installed && !busy;
            Button("RemoveKit").IsEnabled = game != null && game.Installed && !busy;
            if (lists && Find<FrameworkElement>("Mods").IsVisible) ListMods();
        }

        void Play()
        {
            Start("steam://rungameid/" + Game.AppId);
            Say("Steam is starting the game.");
        }

        async void Install()
        {
            if (latest == null || latest.Kit == null) { await Look(); if (latest == null || latest.Kit == null) return; }
            var had = game.Installed;
            await Work("Downloading SantaKit " + latest.Version, async () =>
            {
                if (game.Running) throw new InvalidOperationException("Close the game first.");
                await UpdateKit();
                Setup.Folder = game.Folder;
                if (AppUpdate) await UpdateApp();
                else if (!Setup.Here) await Task.Run(() => Setup.Install(null));
                return had ? "Updated to " + latest.Version + "." : "Installed. SantaKit is in your Start menu too.";
            });
        }

        void Choose()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose Long Live Santa.exe", Filter = "Long Live Santa!|" + Game.Exe, CheckFileExists = true };
            if (d.ShowDialog(window) != true) return;
            Setup.Folder = Path.GetDirectoryName(d.FileName);
            game = new Game(Setup.Folder);
            Refresh();
        }

        async void RemoveKit()
        {
            if (Ask("Remove SantaKit and its mods from the game? Mods you added yourself stay in the Mods folder.")) await Work("Removing", async () => { await Task.Run(() => game.Remove()); return "Removed. The game is the original again."; });
        }

        // ---- mods ----
        static TextBlock Line(string text, double size, string color, bool bold = false)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = (Brush)new BrushConverter().ConvertFrom(color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        }

        static Border Row(UIElement left, string name, string small, string text, params UIElement[] buttons)
        {
            var d = new DockPanel();
            if (left != null) { DockPanel.SetDock(left, Dock.Left); d.Children.Add(left); }
            var b = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            foreach (var x in buttons) { ((FrameworkElement)x).Margin = new Thickness(6, 0, 0, 0); b.Children.Add(x); }
            DockPanel.SetDock(b, Dock.Right);
            d.Children.Add(b);
            var s = new StackPanel();
            s.Children.Add(Line(name, 16, "#ECEFF7", true));
            s.Children.Add(Line(small, 12.5, "#FFC526"));
            if (!string.IsNullOrEmpty(text)) s.Children.Add(Line(text, 13.5, "#A3ADC6"));
            d.Children.Add(s);
            return new Border { Child = d, Background = (Brush)new BrushConverter().ConvertFrom("#1A1E2B"), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 12, 11), Margin = new Thickness(0, 0, 0, 7) };
        }

        Button Do(string text, Action a, bool main = false)
        {
            var b = new Button { Content = text };
            if (main) b.Style = (Style)window.FindResource("Main");
            b.Click += (s, e) => a();
            return b;
        }

        void ListMods()
        {
            var list = Find<StackPanel>("ModList");
            list.Children.Clear();
            var mods = game == null ? new List<InstalledMod>() : game.Mods();
            if (mods.Count == 0) list.Children.Add(Line(game == null || !game.Installed ? "Install SantaKit first, on the Home page." : "There are no mods yet.", 15, "#A3ADC6"));
            foreach (var one in mods)
            {
                var m = one;
                bool mine = !game.ComesWithKit(m.Id);
                var on = new CheckBox { IsChecked = m.On, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "On when you start the game" };
                System.Windows.Automation.AutomationProperties.SetName(on, m.Name);
                on.Click += (s, e) => Try(() => { game.Switch(m.Id, on.IsChecked == true); Say(m.Name + (on.IsChecked == true ? " is on." : " is off.")); });
                var buttons = new List<UIElement>();
                if (!m.Code) buttons.Add(Do("Open in Studio", () => Studio(m.Id)));
                if (mine) buttons.Add(Do("Delete", () => { if (Ask("Delete " + m.Name + "?")) { Try(() => game.Delete(m.Id)); ListMods(); } }));
                list.Children.Add(Row(on, m.Name, m.Category + "  " + m.Version + (mine ? m.Author == "" ? "" : "  by " + m.Author : "  comes with SantaKit"), m.Description, buttons.ToArray()));
            }
        }

        async void AddZip()
        {
            if (!Need()) return;
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a mod", Filter = "Mods|*.zip" };
            if (d.ShowDialog(window) == true) await Work("Adding", async () => { var id = await Task.Run(() => game.Add(File.ReadAllBytes(d.FileName), null)); return "Added " + id + "."; });
            ListMods();
        }

        int asked;

        async void LoadSite()
        {
            if (!Find<FrameworkElement>("Get").IsVisible) return;
            var list = Find<StackPanel>("GetList");
            int n = ++asked;
            List<SiteMod> mods;
            try { mods = await Web.Mods(Find<TextBox>("Search").Text); }
            catch (Exception e)
            {
                if (n == asked) { list.Children.Clear(); list.Children.Add(Line(Plain(e), 15, "#A3ADC6")); }
                return;
            }
            if (n != asked) return;
            list.Children.Clear();
            var have = game == null ? new Dictionary<string, InstalledMod>() : game.Mods().ToDictionary(m => m.Id);
            var shared = mods.Where(m => !m.Official).ToList();
            if (shared.Count == 0) list.Children.Add(Line("Nobody has shared a mod like that yet. Make one in the 3D Studio and be the first.", 15, "#A3ADC6"));
            foreach (var one in shared)
            {
                var m = one;
                InstalledMod mine;
                var got = have.TryGetValue(m.Id, out mine);
                var b = got && !Game.Newer(m.Version, mine.Version) ? new Button { Content = "Installed", IsEnabled = false } : Do(got ? "Update" : "Install", () => Get(m), true);
                list.Children.Add(Row(null, m.Name, m.Category + "  " + m.Version + "  by " + m.Author + (m.Code ? "  has code" : ""), m.Description, Do("Page", () => { if (m.Page.StartsWith("http")) Start(m.Page); }), b));
            }
        }

        /// <summary>Installs a mod from the website, with the mods it needs.</summary>
        async void Get(SiteMod m)
        {
            if (!Need()) return;
            if (!game.Installed) { Say("Install SantaKit first, on the Home page."); return; }
            var all = (await Web.Mods("")).ToDictionary(x => x.Id);
            var todo = new List<SiteMod>();
            var have = game.Mods().ToDictionary(x => x.Id);
            Action<SiteMod> add = null;
            add = x =>
            {
                if (todo.Contains(x)) return;
                foreach (var r in x.Requires ?? new string[0]) if (!have.ContainsKey(r)) { SiteMod y; if (all.TryGetValue(r, out y)) add(y); }
                if (!todo.Contains(x)) todo.Add(x);
            };
            add(m);
            var code = todo.Where(x => x.Code).Select(x => x.Name + " by " + x.Author).ToList();
            var text = "Install " + string.Join(" and ", todo.Select(x => x.Name)) + "?\n\n" + (code.Count == 0 ? "No code inside, only shapes and numbers." : "This runs its own code on your PC: " + string.Join(", ", code) + ". Only install it if you trust its maker.");
            if (!Ask(text)) return;
            await Work("Downloading " + m.Name, async () =>
            {
                foreach (var x in todo)
                {
                    var zip = await Web.Download(x.Download, x.Sha256, Progress);
                    await Task.Run(() => game.Add(zip, x.Id));
                }
                return m.Name + " is installed. Switch it on when you host.";
            });
            LoadSite();
        }

        /// <summary>santakit://install/some-mod, from the website. It always asks first, because any page could open it.</summary>
        async void Asked(string arg)
        {
            if (Regex.IsMatch(arg ?? "", "^santakit:/*update/?$")) { await UpdateNow(); return; }
            var m = Regex.Match(arg ?? "", "^santakit:/*install/([a-z0-9-]{1,60})/?$");
            if (!m.Success) return;
            Find<RadioButton>("TabGet").IsChecked = true;
            try
            {
                var mod = (await Web.Mods("")).FirstOrDefault(x => x.Id == m.Groups[1].Value);
                if (mod == null) Say("That mod is not on the site any more."); else Get(mod);
            }
            catch (Exception e) { Say(Plain(e)); }
        }

        // ---- studio ----
        void Studio(string id)
        {
            Try(() =>
            {
                if (studio == null) studio = new StudioServer(() => game != null && game.Installed ? game : null);
                var url = studio.Address(id);
                // Edge can show a page as a window of its own.
                var edge = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe", "", null) as string;
                if (edge != null && File.Exists(edge)) Process.Start(edge, "--app=\"" + url + "\"");
                else Start(url);
                Say("The Studio is open. Keep this app open while you use it.");
            });
        }
    }
}
