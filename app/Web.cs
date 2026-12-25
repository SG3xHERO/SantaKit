using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace SantaKitApp
{
    public class SiteMod
    {
        public string Id, Name, Author, Version, Category, Description, Sha256, Download, Page;
        public bool Official, Code;
        public int Downloads;
        public string[] Requires;
    }

    public class ReleaseFile
    {
        public string Url, Sha256;
        public long Size;
    }

    public class Release
    {
        public string Version;
        public ReleaseFile Kit, App, Studio;
    }

    /// <summary>The releases on GitHub and the mods on the website.</summary>
    public static class Web
    {
        // The two addresses can be changed to test against a copy.
        public static readonly string Site = (Environment.GetEnvironmentVariable("SANTAKIT_SITE") ?? "https://santakit.projectnetworks.co.uk").TrimEnd('/');
        public static readonly string Releases = Environment.GetEnvironmentVariable("SANTAKIT_RELEASES") ?? "https://api.github.com/repos/SG3xHERO/SantaKit/releases/latest";
        static readonly HttpClient http = Client();

        static HttpClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            c.DefaultRequestHeaders.Add("User-Agent", "SantaKit");
            return c;
        }

        static T Get<T>(Dictionary<string, object> j, string k) { object v; return j.TryGetValue(k, out v) && v is T ? (T)v : default(T); }

        public static async Task<Release> Latest()
        {
            using (var r = await http.GetAsync(Releases))
            {
                if (r.StatusCode == HttpStatusCode.NotFound) return null;
                r.EnsureSuccessStatusCode();
                return ReadRelease(await r.Content.ReadAsStringAsync());
            }
        }

        public static Release ReadRelease(string json)
        {
            var j = new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.Deserialize<Dictionary<string, object>>(json);
            var o = new Release { Version = Get<string>(j, "tag_name").TrimStart('v') };
            foreach (var a in ((System.Collections.ArrayList)j["assets"]).Cast<Dictionary<string, object>>())
            {
                var f = new ReleaseFile { Url = Get<string>(a, "browser_download_url"), Size = Convert.ToInt64(a["size"]), Sha256 = (Get<string>(a, "digest") ?? "").Replace("sha256:", "") };
                var name = Get<string>(a, "name");
                if (name == "SantaKit-" + o.Version + ".zip") o.Kit = f;
                if (name == "SantaKit-Setup.exe") o.App = f;
                if (name == "SantaKit-Studio.zip") o.Studio = f;
            }
            return o;
        }

        public static async Task<List<SiteMod>> Mods(string search)
        {
            var text = await http.GetStringAsync(Site + "/api/mods?q=" + Uri.EscapeDataString(search ?? ""));
            return new JavaScriptSerializer { MaxJsonLength = 1 << 26 }.Deserialize<List<SiteMod>>(text);
        }

        /// <summary>Downloads a file and checks that it is the one that was promised.</summary>
        public static async Task<byte[]> Download(string url, string sha256, Action<double> progress)
        {
            using (var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                r.EnsureSuccessStatusCode();
                var all = r.Content.Headers.ContentLength ?? 0;
                using (var s = await r.Content.ReadAsStreamAsync())
                using (var m = new MemoryStream())
                {
                    var b = new byte[1 << 16];
                    int n;
                    while ((n = await s.ReadAsync(b, 0, b.Length)) > 0)
                    {
                        m.Write(b, 0, n);
                        if (all > 0) progress(m.Length / (double)all);
                    }
                    var data = m.ToArray();
                    if (!string.IsNullOrEmpty(sha256) && Game.Sha256(data) != sha256.ToLowerInvariant()) throw new InvalidDataException("The download is damaged. Try again.");
                    return data;
                }
            }
        }
    }
}
