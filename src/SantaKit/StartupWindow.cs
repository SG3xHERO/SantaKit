using System;
using System.IO;
using UnityEngine;

namespace SantaKit
{
    /// <summary>
    /// Unity asks for a resolution in a window of its own before the game starts. SantaKit has those settings in its menu, so it turns the window off.
    /// One byte in the game's data decides. It is found by the numbers in front of it, never by its position, so a game version we do not know is left alone.
    /// </summary>
    static class StartupWindow
    {
        static readonly int[] before = { 1024, 768, 960, 600, 0, 0, 1, 6, 1, 1, 1, 1, 1, 1, -1, -1, -1, 0 };

        /// <summary>Works from the next start on. Steam brings the window back when it verifies the game, and this takes it away again.</summary>
        public static void TurnOff()
        {
            try
            {
                string file = Path.Combine(Application.dataPath, "globalgamemanagers");
                var data = File.ReadAllBytes(file);
                int at = Find(data);
                if (at < 0 || data[at] != 1) return;
                if (!File.Exists(file + ".original")) File.Copy(file, file + ".original");
                using (var f = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                {
                    f.Position = at;
                    f.WriteByte(0);
                }
                Kit.Log.LogInfo("Unity's settings window will not show again");
            }
            catch (Exception e) { Kit.Log.LogInfo("Unity's settings window stays: " + e.Message); }
        }

        static int Find(byte[] data)
        {
            var want = new byte[before.Length * 4];
            for (int i = 0; i < before.Length; i++) BitConverter.GetBytes(before[i]).CopyTo(want, i * 4);
            for (int i = 0; i < data.Length - want.Length; i++)
            {
                int k = 0;
                while (k < want.Length && data[i + k] == want[k]) k++;
                if (k == want.Length) return i + k;
            }
            return -1;
        }
    }
}
