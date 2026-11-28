using System.Collections.Generic;
using UnityEngine;

namespace Alufei
{
    /// Effects (Kenney CC0, a few variations of each, picked at random so they do not get tiring), quiet music
    /// (OpenGameArt CC0, a different track per world, ducked while the voice speaks), the rising tone of a trigger
    /// and the car engine. Music and effects can each be switched off in the pause card.
    public static class Sound
    {
        public static readonly string[] Effects = { "click", "tick", "press", "pop", "collect", "sparkle", "success", "coin", "whoosh", "star", "confetti", "boing", "tone", "chest", "bump", "ding", "puff", "connect", "sticker", "engine" };
        public static readonly string[] Tracks = { "m_menu", "m_garden", "m_road", "m_fair" };

        static Dictionary<string, List<AudioClip>> clips;
        static readonly Dictionary<string, AudioClip> last = new Dictionary<string, AudioClip>();
        static AudioSource music, tone, engine;
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static GameObject host;
        static string playing;
        static float duck = 1, fade = 1;
        const float MusicLevel = .32f;   // quieter than 1.1

        public static void Init(GameObject on)
        {
            host = on;
            // Without a listener Unity plays everything into silence and reports no error (lesson from Kfitsa Gdola 1.2.1)
            if (Object.FindAnyObjectByType<AudioListener>() == null) on.AddComponent<AudioListener>();
            music = on.AddComponent<AudioSource>();
            music.loop = true; music.playOnAwake = false;
            tone = on.AddComponent<AudioSource>();
            tone.loop = true; tone.playOnAwake = false; tone.clip = Clip("tone"); tone.volume = 0;
            for (int i = 0; i < 10; i++) { var s = on.AddComponent<AudioSource>(); s.playOnAwake = false; pool.Add(s); }
        }

        /// All clips, grouped by name: "pop", "pop_2", "pop_3" are three takes of "pop".
        static void Load()
        {
            if (clips != null) return;
            clips = new Dictionary<string, List<AudioClip>>();
            foreach (var c in Resources.LoadAll<AudioClip>("Audio"))
            {
                string n = c.name;
                int u = n.LastIndexOf('_');
                if (u > 0 && int.TryParse(n.Substring(u + 1), out _)) n = n.Substring(0, u);
                if (!clips.TryGetValue(n, out var list)) clips[n] = list = new List<AudioClip>();
                list.Add(c);
            }
        }

        /// One take of a sound, never the same one twice in a row when there are more.
        static AudioClip Clip(string name)
        {
            Load();
            if (!clips.TryGetValue(name, out var list) || list.Count == 0) { Debug.LogWarning("Missing sound " + name); return null; }
            if (list.Count == 1) return list[0];
            last.TryGetValue(name, out var prev);
            AudioClip pick;
            do pick = list[Random.Range(0, list.Count)]; while (pick == prev);
            last[name] = pick;
            return pick;
        }

        public static bool MusicOn => Save.Data.musicOn;
        public static bool SfxOn => Save.Data.sfxOn;

        public static void Play(string name, float volume = 1, float pitch = 1)
        {
            if (host == null || !SfxOn) return;
            var c = Clip(name);
            if (c == null) return;
            AudioSource free = null;
            foreach (var s in pool) if (!s.isPlaying) { free = s; break; }
            free ??= pool[0];
            free.clip = c; free.pitch = pitch * Random.Range(.97f, 1.03f); free.volume = volume * .8f * Save.Data.sfx;
            free.Play();
        }

        public static void Music(string name)
        {
            if (music == null || playing == name) return;
            playing = name;
            Ui.Tween(.5f, t => fade = 1 - t, () =>
            {
                music.clip = Clip(name);
                music.Play();
                Ui.Tween(.8f, t => fade = t);
            });
        }

        /// The rising sound of a trigger being squeezed, 0 = silent.
        public static void Tone(float amount)
        {
            if (tone == null) return;
            bool on = amount > .02f && SfxOn;
            if (on && !tone.isPlaying) tone.Play();
            tone.volume = Mathf.MoveTowards(tone.volume, on ? .22f * Save.Data.sfx : 0, Time.unscaledDeltaTime * 4);
            tone.pitch = .7f + amount * .9f;
            if (tone.volume <= 0 && tone.isPlaying) tone.Stop();
        }

        /// The car's engine: a soft hum whose pitch climbs with speed.
        public static void Engine(float speed, bool on)
        {
            if (host == null) return;
            if (engine == null) { engine = host.AddComponent<AudioSource>(); engine.loop = true; engine.playOnAwake = false; engine.clip = Clip("engine"); engine.volume = 0; }
            on &= SfxOn;
            if (on && !engine.isPlaying) engine.Play();
            engine.volume = Mathf.MoveTowards(engine.volume, on ? (.1f + .14f * speed) * Save.Data.sfx : 0, Time.deltaTime * 2);
            engine.pitch = .75f + speed * 1.05f;
            engine.mute = Time.timeScale == 0;
        }

        public static void StopEngine() { if (engine != null) engine.Stop(); }

        public static void Tick(bool speaking)
        {
            if (music == null) return;
            duck = Mathf.MoveTowards(duck, speaking ? .3f : 1, Time.unscaledDeltaTime * 3);
            music.volume = MusicOn ? Save.Data.music * MusicLevel * duck * fade : 0;
        }
    }
}
