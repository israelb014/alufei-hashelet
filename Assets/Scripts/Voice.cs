using UnityEngine;

namespace Alufei
{
    /// Every instruction is spoken in Hebrew by the phone's own text to speech. Without a Hebrew voice the
    /// game shows the text only and everything else keeps working.
    public static class Voice
    {
        public static string Current = "";
        public static float SaidAt = -100;

        public static void Say(string text)
        {
            Current = text;
            SaidAt = Time.unscaledTime;
            Native.Speak(text);
        }

        public static void Repeat() { if (Current.Length > 0) Say(Current); }

        public static bool Available => Native.SpeechState != 2;

        /// Every line the voice can say, for the pronunciation check.
        public static System.Collections.Generic.List<string> AllLines()
        {
            var l = new System.Collections.Generic.List<string>
            {
                Stages.WalkForward, Stages.WalkAny, Stages.WalkPath, Stages.WalkAround, Stages.Look, Stages.WalkLook, Stages.Maze,
                Stages.Steer, Stages.StayOnRoad, Stages.Gas, Stages.Release, Stages.GasSteer, Stages.Brake, Stages.Aim, Stages.Shoot,
                Stages.AimShoot, Stages.AimWide, Stages.WalkToStand, Stages.WalkAim, Garden.TurnCorner, Garden.ToChest,
                "חברו את השלט", "השלט מחובר!", "בחרו מסלול", "לחצו על מה שבא לכם!", "כל הכבוד! קיבלתם מדבקה!", "הודיה! יאללה, משחקים!", "מתן! יאללה, משחקים!",
            };
            l.AddRange(Stages.Praise);
            foreach (var w in new[] { "קדימה", "אחורה", "ימינה", "שמאלה" }) l.Add("דחפו את האגודל השמאלי " + w + "!");
            return l;
        }

        /// adb shell am start ... --ez ttsdump true : writes every voice line to files/tts/NN.wav for checking.
        public static System.Collections.IEnumerator Dump()
        {
            float wait = 0;
            while (Native.SpeechState == 0 && wait < 30) { wait += Time.unscaledDeltaTime; yield return null; }
            var dir = System.IO.Path.Combine(Application.persistentDataPath, "tts");
            System.IO.Directory.CreateDirectory(dir);
            var lines = AllLines();
            var index = new System.Text.StringBuilder();
            for (int i = 0; i < lines.Count; i++)
            {
                string path = System.IO.Path.Combine(dir, i.ToString("00") + ".wav");
                bool ok = Native.Synth(lines[i], path);
                long last = -1; float t = 0, still = 0;
                while (ok && t < 10 && still < .6f)
                {
                    t += Time.unscaledDeltaTime;
                    long size = System.IO.File.Exists(path) ? new System.IO.FileInfo(path).Length : 0;
                    if (size > 0 && size == last) still += Time.unscaledDeltaTime; else still = 0;
                    last = size;
                    yield return null;
                }
                index.AppendLine(i.ToString("00") + "\t" + lines[i]);
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "index.txt"), index.ToString());
            Debug.Log("TTSDUMP DONE " + lines.Count + " state=" + Native.SpeechState);
        }
    }
}
