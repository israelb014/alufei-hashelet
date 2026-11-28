using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace Alufei
{
    /// Run with -selftest on a computer build. A bot plays all 24 stages to the end through the same code the
    /// child uses, the controller is pulled out and put back mid-stage, and with -shots every screen is
    /// photographed. Writes CHECK lines to the log and exits with 1 if anything failed.
    public class SelfTest : MonoBehaviour
    {
        static SelfTest I;
        static int finished = -1, finishedStars;
        readonly StringBuilder report = new StringBuilder();
        bool failed;
        string shots;
        bool quick;
        static int[] quickStages = { 0, 4, 10, 13, 18, 22 };

        public static void StageDone(StageDef def, int stars) { finished = def.Id; finishedStars = stars; }

        void Start()
        {
            I = this;
            var args = Environment.GetCommandLineArgs();
            int k = Array.IndexOf(args, "-shots");
            if (k >= 0 && k + 1 < args.Length) shots = args[k + 1];
            if (shots != null) Directory.CreateDirectory(shots);
            quick = Array.IndexOf(args, "-quick") >= 0;
            int o = Array.IndexOf(args, "-stages");
            if (o >= 0 && o + 1 < args.Length) { quick = true; quickStages = Array.ConvertAll(args[o + 1].Split(','), int.Parse); }
#if UNITY_ANDROID && !UNITY_EDITOR
            quick = true;
#endif
            Pad.Virtual = new PadState();
            Pad.VirtualConnected = true;
            StartCoroutine(Run());
        }

        void Log(string s) { Debug.Log("CHECK " + s); report.AppendLine(s); }

        IEnumerator Shot(string name)
        {
            if (shots == null) yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(shots, name + ".png"));
            yield return null;
            yield return null;
        }

        IEnumerator Wait(float s) { float t = 0; while (t < s) { t += Time.unscaledDeltaTime; yield return null; } }

        IEnumerator Run()
        {
            yield return Wait(.5f);
            // screens
            App.I.Show<WhoScreen>(); yield return Wait(1.2f); yield return Shot("01_who");
            App.I.OpenConnect(true); Pad.VirtualConnected = false; yield return Wait(1.5f); yield return Shot("02_connect");
            Pad.VirtualConnected = true; yield return Wait(1.2f); yield return Shot("02b_connected");
            foreach (var l in UnityEngine.Object.FindObjectsByType<ConnectCard>(FindObjectsSortMode.None)) l.Back();
            yield return Wait(.6f);
            Save.Data.last = 0;
            App.I.Show<MeetScreen>(); yield return Wait(.8f);
            var demo = new PadState { north = true, ls = new Vector2(.7f, .7f), r2 = .7f };
            Pad.Virtual = demo; yield return Wait(.5f); Pad.Virtual = new PadState { rs = new Vector2(-.8f, .3f), r2 = .7f }; yield return Wait(.4f);
            Pad.Virtual = new PadState { east = true, rs = new Vector2(-.8f, .3f) }; yield return Wait(.3f);
            yield return Shot("03_meet");
            Pad.Virtual = new PadState();
            App.I.Show<MapScreen>(); yield return Wait(1.2f); yield return Shot("04_map_start");
            App.I.Show<PadTestScreen>(); yield return Wait(1); yield return Shot("08_padtest");

            // every stage, played by the bot, with a disconnect in the middle of one
            for (int id = 0; id < Stages.Count; id++)
            {
                if (quick && Array.IndexOf(quickStages, id) < 0) continue;
                var def = Stages.All[id];
                float fpsSum = 0; int fpsN = 0;
                if (def.track == 2)
                {
                    // balloon stages: ten seconds without touching anything must not pop a single balloon
                    var idle = App.I.Show<PlayScreen>(s => { s.def = def; s.Bot = false; });
                    Pad.Virtual = new PadState();
                    App.Speed = 3;
                    float w = 0;
                    while (w < 10) { w += Time.deltaTime; Pad.Virtual = new PadState(); yield return null; }
                    App.Speed = 1;
                    int pops = idle.world != null ? idle.world.done : -1;
                    Log("idle stage " + (def.track + 1) + "-" + (def.index + 1) + " pops=" + pops + (pops == 0 ? " OK" : " FAILED"));
                    if (pops != 0) failed = true;
                }
                finished = -1;
                var play = App.I.Show<PlayScreen>(s => { s.def = def; s.Bot = true; });
                App.Speed = 3;
                float t = 0, shotAt = shots != null ? 4 : 999;
                bool shot = false, unplugged = false;
                float checkAt = .5f; int checks = 0; string targetProblem = null;
                while (finished != id && t < 300)
                {
                    t += Time.deltaTime;
                    if (t > 2) { fpsSum += Time.unscaledDeltaTime; fpsN++; }
                    // every second: can every remaining target be seen and reached from the player's camera?
                    if (t >= checkAt && play != null && play.world != null && targetProblem == null)
                    {
                        checkAt = t + 1.5f; checks++;
                        targetProblem = play.world.CheckTargets();
                    }
                    if (!shot && t > shotAt) { shot = true; App.Speed = 1; yield return Wait(.6f); yield return Shot("05_stage_" + def.track + "_" + (def.index + 1)); App.Speed = 3; }
                    if (id == (quick ? 4 : 3) && !unplugged && t > 6)
                    {
                        unplugged = true;
                        Pad.VirtualConnected = false;
                        yield return Wait(1.5f);
                        bool paused = Time.timeScale == 0 && UnityEngine.Object.FindAnyObjectByType<ConnectCard>() != null;
                        if (shots != null) yield return Shot("02c_disconnected");
                        Pad.VirtualConnected = true;
                        yield return Wait(2.5f);
                        bool resumed = Time.timeScale > 0 && UnityEngine.Object.FindAnyObjectByType<ConnectCard>() == null;
                        Log("disconnect: paused=" + paused + " resumed=" + resumed);
                        if (!paused || !resumed) failed = true;
                    }
                    yield return null;
                }
                App.Speed = 1;
                bool ok = finished == id && targetProblem == null;
                if (targetProblem != null) Log("stage " + (def.track + 1) + "-" + (def.index + 1) + " TARGET PROBLEM: " + targetProblem);
                Log("stage " + (def.track + 1) + "-" + (def.index + 1) + " " + (ok ? "OK" : "FAILED") + " time=" + t.ToString("0.0") + "s stars=" + finishedStars + " goal=" + def.goal + " targetChecks=" + checks + " fps=" + (fpsN > 0 ? (fpsN / fpsSum).ToString("0.0") : "-") + " quality=" + (Quality.High ? "high" : "normal"));
                if (!ok) failed = true;
            }
            Pad.Virtual = new PadState();
            // the press effect, on the big gamepad and on the small one (stages 7-8), for the couch test
            foreach (var (st, name) in new[] { (0, "10_press_big"), (14, "10_press_small") })
            {
                var pp = App.I.Show<PlayScreen>(s => { s.def = Stages.All[st]; s.Bot = false; });
                Pad.Virtual = new PadState();
                yield return Wait(1.6f);
                Pad.Virtual = new PadState { north = true, east = true, r2 = 1, lsRaw = new Vector2(.6f, .6f), ls = new Vector2(.6f, .6f) };
                yield return Wait(.18f);
                yield return Shot(name);
                Pad.Virtual = new PadState();
                yield return Wait(.3f);
            }
            // calm views of each world with no input, for the comparison with the design pictures: the robot on its
            // path with the trail and the beam, the car driving itself under the arches, balloons in front of the eye
            foreach (var (st, name, wait) in new[] { (2, "11_walk", 2.2f), (9, "11_drive", 3.5f), (22, "11_aim", 2.6f) })
            {
                App.I.Show<PlayScreen>(s => { s.def = Stages.All[st]; s.Bot = false; });
                Pad.Virtual = new PadState();
                yield return Wait(wait);
                yield return Shot(name);
            }
            // finish screens with progress showing
            var p = Save.Data.profiles[0];
            for (int i = 0; i < 24; i++) p.stars[i] = i < 13 ? 1 + i % 3 : 0;
            for (int i = 13; i < 24; i++) p.stars[i] = 0;
            p.stars[8] = 3; p.stars[9] = 2; p.stars[16] = 3; p.stars[17] = 2; p.stars[18] = 1;
            for (int i = 3; i < 8; i++) p.stars[i] = i < 5 ? 2 : 0;
            App.I.Show<MapScreen>(); yield return Wait(1.3f); yield return Shot("04_map");
            App.I.Show<AlbumScreen>(); yield return Wait(1.2f); yield return Shot("07_album");
            App.I.Show<CompleteScreen>(c => { c.def = Stages.Get(1, 0); c.stars = 3; c.newSticker = true; }); yield return Wait(2.6f); yield return Shot("06_complete");
            App.I.Show<WhoScreen>(); yield return Wait(1); yield return Shot("01_who_progress");
            App.I.Card<AddProfileCard>(); yield return Wait(.8f); yield return Shot("09_add_profile");
            Log(failed ? "SELFTEST FAILED" : "SELFTEST PASSED");
            if (shots != null) File.WriteAllText(Path.Combine(shots, "report.txt"), report.ToString());
            yield return Wait(.5f);
            Application.Quit(failed ? 1 : 0);
        }
    }
}
