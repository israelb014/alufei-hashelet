using System.Collections.Generic;
using UnityEngine;

namespace Alufei
{
    /// Effects, background music (quiet, ducked while the voice speaks) and the rising tone of a trigger.
    public static class Sound
    {
        public static readonly string[] Effects = { "click", "tick", "pop", "collect", "sparkle", "success", "coin", "whoosh", "star", "confetti", "boing", "tone", "chest", "bump", "ding", "puff", "connect", "sticker", "engine" };
        public static readonly string[] Tracks = { "m_menu", "m_garden", "m_road", "m_fair" };

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static AudioSource music, tone;
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static GameObject host;
        static string playing;
        static float duck = 1, fade = 1;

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

        static AudioClip Clip(string name)
        {
            if (!clips.TryGetValue(name, out var c)) clips[name] = c = Resources.Load<AudioClip>("Audio/" + name);
            if (c == null) Debug.LogWarning("Missing sound " + name);
            return c;
        }

        public static void Play(string name, float volume = 1, float pitch = 1)
        {
            if (host == null) return;
            var c = Clip(name);
            if (c == null) return;
            AudioSource free = null;
            foreach (var s in pool) if (!s.isPlaying) { free = s; break; }
            free ??= pool[0];
            free.clip = c; free.pitch = pitch; free.volume = volume * Save.Data.sfx;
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
            if (amount > .02f && !tone.isPlaying) tone.Play();
            tone.volume = Mathf.MoveTowards(tone.volume, amount > .02f ? .35f * Save.Data.sfx : 0, Time.unscaledDeltaTime * 4);
            tone.pitch = .7f + amount * .9f;
            if (tone.volume <= 0 && tone.isPlaying) tone.Stop();
        }

        static AudioSource engine;
        /// The car's engine: a soft hum whose pitch climbs with speed.
        public static void Engine(float speed, bool on)
        {
            if (host == null) return;
            if (engine == null) { engine = host.AddComponent<AudioSource>(); engine.loop = true; engine.playOnAwake = false; engine.clip = Clip("engine"); engine.volume = 0; }
            if (on && !engine.isPlaying) engine.Play();
            engine.volume = Mathf.MoveTowards(engine.volume, on ? (.12f + .16f * speed) * Save.Data.sfx : 0, Time.deltaTime * 2);
            engine.pitch = .75f + speed * 1.05f;
            engine.mute = Time.timeScale == 0;
        }

        public static void StopEngine() { if (engine != null) engine.Stop(); }

        public static void Tick(bool speaking)
        {
            if (music == null) return;
            duck = Mathf.MoveTowards(duck, speaking ? .35f : 1, Time.unscaledDeltaTime * 3);
            music.volume = Save.Data.music * .55f * duck * fade;
        }
    }
}
