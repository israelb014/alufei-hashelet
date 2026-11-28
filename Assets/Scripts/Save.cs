using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Alufei
{
    [Serializable]
    public class Profile
    {
        public string name;
        public string avatar;
        /// Has met the gamepad in free play (the first step before the map).
        public bool metPad;
        /// Stars per stage, 0 = not finished yet. Index = track * 8 + stage.
        public int[] stars = new int[Stages.Count];

        public bool Done(int track, int stage) => stars[track * 8 + stage] > 0;
        public int TrackDone(int track) { int n = 0; for (int i = 0; i < 8; i++) if (Done(track, i)) n++; return n; }
        public int TotalStars { get { int n = 0; foreach (int s in stars) n += s; return n; } }
        public int Stickers { get { int n = 0; foreach (int s in stars) if (s > 0) n++; return n; } }

        public bool TrackOpen(int track) => track == 0 || Done(0, 1);

        public bool Open(int track, int stage) => TrackOpen(track) && (stage == 0 || Done(track, stage - 1));

        /// The first stage of the track not finished yet, or the last one when all are done.
        public int Current(int track)
        {
            for (int i = 0; i < 8; i++) if (!Done(track, i)) return i;
            return 7;
        }
    }

    /// Profiles in a JSON file in the app's own folder. An update keeps the folder, so progress survives updates.
    [Serializable]
    public class Save
    {
        public int version = 1;
        public List<Profile> profiles = new List<Profile>();
        public int last = -1;
        public float music = .45f, sfx = 1f;
        public bool graphicsHigh = true;
        public bool musicOn = true, sfxOn = true;

        public static Save Data;
        public static string Folder;   // tests point this somewhere else, so they never touch the real save
        static string PathNow => System.IO.Path.Combine(Folder ?? Application.persistentDataPath, "profiles.json");

        public static void Load()
        {
            try
            {
                if (File.Exists(PathNow)) Data = JsonUtility.FromJson<Save>(File.ReadAllText(PathNow));
            }
            catch (Exception e) { Debug.LogWarning("save unreadable: " + e.Message); }
            if (Data == null || Data.profiles == null || Data.profiles.Count == 0)
            {
                Data = new Save();
                Data.profiles.Add(new Profile { name = "הודיה", avatar = "girl" });
                Data.profiles.Add(new Profile { name = "מתן", avatar = "boy" });
            }
            foreach (var p in Data.profiles)
                if (p.stars == null || p.stars.Length != Stages.Count)
                {
                    var s = new int[Stages.Count];
                    if (p.stars != null) Array.Copy(p.stars, s, Math.Min(s.Length, p.stars.Length));
                    p.stars = s;
                }
        }

        public static void Write()
        {
            try
            {
                string tmp = PathNow + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data, true));
                if (File.Exists(PathNow)) File.Delete(PathNow);
                File.Move(tmp, PathNow);
            }
            catch (Exception e) { Debug.LogWarning("save failed: " + e.Message); }
        }

        public static Profile Player => Data.last >= 0 && Data.last < Data.profiles.Count ? Data.profiles[Data.last] : null;
    }
}
