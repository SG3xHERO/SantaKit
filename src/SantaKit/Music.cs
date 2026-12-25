using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SantaKit
{
    public enum SongFor { Match, Menu, Both }

    /// <summary>A song that joins the game's own. The game picks one at random for every round and for the menu.</summary>
    public class Song
    {
        public readonly string Id, Name, File;
        public readonly SongFor Where;
        public SantaMod Mod;
        internal AudioClipDefinition clip;

        /// <param name="file">Full path of an .ogg or a 16-bit .wav: Asset("music/song.ogg"). It should loop.</param>
        public Song(string id, string name, string file, SongFor where = SongFor.Both)
        {
            Id = id;
            Name = name;
            File = file;
            Where = where;
        }
    }

    public static class Music
    {
        static readonly List<Song> all = new List<Song>();
        static AudioClipDefinition[] match, menu;
        static bool picked;
        public static List<Song> All { get { return all; } }

        /// <summary>The song that plays now, or null for one of the game's own.</summary>
        public static Song Current
        {
            get
            {
                var a = AudioManager.Instance ? AudioManager.Instance.MusicAudioSource : null;
                return a && a.isPlaying ? all.Find(s => s.clip != null && s.clip.Clip == a.clip) : null;
            }
        }

        internal static void Add(Song s)
        {
            if (!System.IO.File.Exists(s.File)) throw new System.IO.FileNotFoundException("there is no file " + System.IO.Path.GetFileName(s.File));
            all.Add(s);
            Kit.Me.StartCoroutine(Load(s));
        }

        internal static void Remove(Song s)
        {
            bool playing = Current == s;
            all.Remove(s);
            Share();
            if (playing) Next();
            if (s.clip != null) UnityEngine.Object.Destroy(s.clip.Clip);
            s.clip = null;
        }

        static IEnumerator Load(Song s)
        {
            AudioClip c = null;
            string problem = null;
            if (s.File.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
            {
                using (var w = new WWW(new Uri(s.File).AbsoluteUri))
                {
                    yield return w;
                    problem = w.error;
                    if (string.IsNullOrEmpty(problem)) c = w.GetAudioClipCompressed(false, AudioType.OGGVORBIS);
                }
            }
            else
                try { c = Wav.Load(s.File); }
                catch (Exception e) { problem = e.Message; }
            while (c && c.loadState == AudioDataLoadState.Loading) yield return null;
            if (!c || c.length < 1)
            {
                Mods.Fault(s.Mod.Info, "music", new FormatException(s.Name + " cannot be played" + (string.IsNullOrEmpty(problem) ? "" : ": " + problem)));
                yield break;
            }
            while (!AudioLibrary.Instance || !AudioManager.Instance) yield return null;
            if (!all.Contains(s)) // switched off in the meantime
            {
                UnityEngine.Object.Destroy(c);
                yield break;
            }
            c.name = s.Name;
            s.clip = new AudioClipDefinition { Clip = c, MixerGroup = AudioManager.Instance.DefaultMusicMixerGroup };
            Share();
            // The game starts its menu song before any mod is there, so once, choose again.
            if (picked || !Session.InMainMenu || s.Where == SongFor.Match || all.Exists(x => x.clip == null)) yield break;
            picked = true;
            Next();
        }

        static void Share()
        {
            var l = AudioLibrary.Instance;
            if (!l) return;
            match = match ?? l.CombatMusic;
            menu = menu ?? l.MainMenuMusic;
            l.CombatMusic = With(match, SongFor.Menu);
            l.MainMenuMusic = With(menu, SongFor.Match);
        }

        static AudioClipDefinition[] With(AudioClipDefinition[] own, SongFor not)
        {
            var r = new List<AudioClipDefinition>(own);
            foreach (var s in all)
                if (s.clip != null && s.Where != not) r.Add(s.clip);
            return r.ToArray();
        }

        /// <summary>Starts another song.</summary>
        public static void Next()
        {
            var l = AudioLibrary.Instance;
            if (l && AudioManager.Instance) AudioManager.Instance.PlayMusicClip(Session.InMainMenu ? l.MainMenuMusic : l.CombatMusic);
        }

        /// <summary>Starts this song.</summary>
        public static void Play(Song s)
        {
            if (s.clip != null && AudioManager.Instance) AudioManager.Instance.PlayMusicClip(s.clip, true);
        }
    }
}
