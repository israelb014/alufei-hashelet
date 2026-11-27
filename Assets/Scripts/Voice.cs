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
    }
}
