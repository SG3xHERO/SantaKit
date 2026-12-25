using System;
using System.Collections;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using UnityEngine;
using UnityEngine.Networking;

namespace SantaKit
{
    /// <summary>Asks GitHub once per start whether there is a newer SantaKit. The Windows app does the updating.</summary>
    static class Updates
    {
        const string Site = "https://santakit.projectnetworks.co.uk";

        /// <summary>The newer version, or null.</summary>
        public static string Ready { get; private set; }

        public static IEnumerator Look()
        {
            string test = Environment.GetEnvironmentVariable("SANTAKIT_RELEASES");
            if (Dev.Active && test == null) yield break;
            using (var w = UnityWebRequest.Get(test ?? "https://api.github.com/repos/SG3xHERO/SantaKit/releases/latest"))
            {
                yield return w.Send();
                if (w.isError || w.responseCode != 200)
                {
                    Kit.Log.LogInfo("Could not look for updates: " + (w.isError ? w.error : "answer " + w.responseCode));
                    yield break;
                }
                var m = Regex.Match(w.downloadHandler.text, "\"tag_name\"\\s*:\\s*\"v?(\\d+\\.\\d+\\.\\d+)\"");
                if (m.Success && new Version(m.Groups[1].Value) > new Version(Kit.Version)) Ready = m.Groups[1].Value;
                Kit.Log.LogInfo(Ready != null ? "SantaKit " + Ready + " is out" : "SantaKit is up to date");
            }
        }

        static bool HasApp
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\santakit\shell\open\command")) return k != null; }
                catch (Exception) { return false; }
            }
        }

        /// <summary>Closes the game and lets the app update it, or opens the download page for people without the app.</summary>
        public static void Start()
        {
            Application.OpenURL(HasApp ? "santakit://update" : Site + "/download");
            Application.Quit();
        }
    }
}
