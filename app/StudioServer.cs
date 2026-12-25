using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace SantaKitApp
{
    /// <summary>Serves the 3D Studio to this PC only, and lets it read and save mods in the game. Every request needs the key that the app put in the address.</summary>
    public class StudioServer : IDisposable
    {
        readonly HttpListener http = new HttpListener();
        readonly Func<Game> game;
        readonly string key;
        public readonly string Url;

        public StudioServer(Func<Game> game)
        {
            this.game = game;
            var b = new byte[24];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
            key = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
            // A fixed place first, so that the browser remembers the Studio's settings.
            foreach (var port in Enumerable.Range(47630, 20))
            {
                try
                {
                    http.Prefixes.Clear();
                    http.Prefixes.Add("http://localhost:" + port + "/");
                    http.Start();
                    Url = "http://localhost:" + port + "/";
                    break;
                }
                catch (HttpListenerException) { }
            }
            if (Url == null) throw new InvalidOperationException("The Studio could not start.");
            new Thread(Listen) { IsBackground = true }.Start();
        }

        public string Address(string open) { return Url + "?app=" + key + (open == null ? "" : "&open=" + Uri.EscapeDataString(open)); }

        void Listen()
        {
            while (http.IsListening)
            {
                HttpListenerContext c;
                try { c = http.GetContext(); } catch (Exception) { return; }
                ThreadPool.QueueUserWorkItem(_ => Handle(c));
            }
        }

        void Handle(HttpListenerContext c)
        {
            try
            {
                c.Response.Headers["Cache-Control"] = "no-store";
                c.Response.Headers["X-Content-Type-Options"] = "nosniff";
                c.Response.Headers["Referrer-Policy"] = "no-referrer";
                c.Response.Headers["X-Frame-Options"] = "DENY";
                var path = c.Request.Url.AbsolutePath;
                if (path.StartsWith("/api/")) Api(c, path.Substring(5));
                else File(c, path == "/" ? "index.html" : path.Substring(1));
            }
            catch (Exception e)
            {
                try { Send(c, e is FileNotFoundException ? 404 : 400, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(e.Message)); } catch (Exception) { }
            }
        }

        void Api(HttpListenerContext c, string what)
        {
            if (c.Request.Headers["X-SantaKit"] != key) { Send(c, 403, "text/plain", Encoding.UTF8.GetBytes("Open the Studio from the SantaKit app.")); return; }
            var g = game();
            if (g == null) throw new InvalidOperationException("The app has not found the game yet.");
            var id = c.Request.QueryString["id"];
            if (what == "mods" && c.Request.HttpMethod == "GET")
                Send(c, 200, "application/json", Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(g.Mods().Select(m => new { id = m.Id, name = m.Name }).ToArray())));
            else if (what == "mod" && c.Request.HttpMethod == "GET") Send(c, 200, "application/zip", g.Zip(id));
            else if (what == "mod" && c.Request.HttpMethod == "POST")
            {
                if (c.Request.ContentLength64 > 60 << 20) throw new InvalidDataException("That mod is too large.");
                if (c.Request.QueryString["new"] == "1" && g.Mods().Any(m => m.Id == id)) throw new InvalidOperationException("You already have a mod with the id " + id + ". Change it under About the mod.");
                using (var m = new MemoryStream())
                {
                    c.Request.InputStream.CopyTo(m);
                    g.Add(m.ToArray(), id);
                }
                Send(c, 200, "text/plain", new byte[0]);
            }
            else Send(c, 404, "text/plain", new byte[0]);
        }

        static void File(HttpListenerContext c, string name)
        {
            // A newer Studio than the one inside this program may have been downloaded.
            var newer = Setup.StudioFile(name);
            using (var s = newer != null ? System.IO.File.OpenRead(newer) : Assembly.GetExecutingAssembly().GetManifestResourceStream("studio/" + name))
            {
                if (s == null) throw new FileNotFoundException("Not found");
                var b = new byte[s.Length];
                for (int at = 0, n; at < b.Length && (n = s.Read(b, at, b.Length - at)) > 0; at += n) { }
                var ext = Path.GetExtension(name);
                Send(c, 200, ext == ".html" ? "text/html; charset=utf-8" : ext == ".css" ? "text/css; charset=utf-8" : ext == ".js" ? "text/javascript; charset=utf-8" : ext == ".svg" ? "image/svg+xml" : "application/json", b);
            }
        }

        static void Send(HttpListenerContext c, int status, string type, byte[] b)
        {
            c.Response.StatusCode = status;
            c.Response.ContentType = type;
            c.Response.ContentLength64 = b.Length;
            c.Response.OutputStream.Write(b, 0, b.Length);
            c.Response.Close();
        }

        public void Dispose() { http.Close(); }
    }
}
