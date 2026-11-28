using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Alufei
{
    /// Shared bits of the screens.
    public static class Kit
    {
        /// The safe area inside the 5% overscan margins of a TV.
        public static RectTransform Safe(RectTransform parent)
        {
            var s = Ui.Node(parent, "safe");
            s.anchorMin = new Vector2(.05f, .05f); s.anchorMax = new Vector2(.95f, .95f);
            s.offsetMin = s.offsetMax = Vector2.zero;
            return s;
        }

        public static TextMeshProUGUI Title(RectTransform safe, string text, float ax = .5f, float size = 110)
        {
            var t = Ui.Text(safe, text, size, Ui.Cream, Vector2.zero, new Vector2(1300, 150));
            var r = t.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(ax, 1);
            r.pivot = new Vector2(ax, 1);
            r.anchoredPosition = new Vector2(0, 0);
            t.alignment = ax > .9f ? TextAlignmentOptions.Right : ax < .1f ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            return t;
        }

        public static Btn Corner(RectTransform safe, string icon, float ax, System.Action tap, float size = 130)
        {
            var b = Ui.RoundButton(safe, icon, Vector2.zero, size, tap);
            var r = (RectTransform)b.transform;
            r.anchorMin = r.anchorMax = new Vector2(ax, 1);
            r.anchoredPosition = new Vector2(ax < .5f ? size / 2 : -size / 2, -size / 2);
            return b;
        }

        /// The hidden parent check: hold this corner for three seconds.
        public static void HiddenCorner(RectTransform parent)
        {
            var r = Ui.Node(parent, "hiddenCorner");
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.sizeDelta = new Vector2(240, 240);
            r.anchoredPosition = Vector2.zero;
            var i = r.gameObject.AddComponent<Image>();
            i.color = new Color(0, 0, 0, 0);
            r.gameObject.AddComponent<HoldCorner>();
        }

        public static string Avatar(string a) => "avatar_" + (string.IsNullOrEmpty(a) ? "girl" : a);
        public static readonly string[] Avatars = { "girl", "boy", "girl2", "boy2", "bear", "bunny" };
    }

    public class HoldCorner : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        float held = -1;
        Image ring;

        public void OnPointerDown(PointerEventData e) => held = 0;
        public void OnPointerUp(PointerEventData e) => held = -1;
        public void OnPointerExit(PointerEventData e) => held = -1;

        void Update()
        {
            if (held < 0) { if (ring != null) ring.fillAmount = 0; return; }
            held += Time.unscaledDeltaTime;
            if (held > 1 && ring == null)
            {
                ring = Ui.Img(transform, "ring", Color.white.A(.5f), new Vector2(120, -120) - new Vector2(120, -120) + new Vector2(0, 0), new Vector2(110, 110));
                ring.rectTransform.anchoredPosition = Vector2.zero;
                ring.type = Image.Type.Filled; ring.fillMethod = Image.FillMethod.Radial360;
            }
            if (ring != null) ring.fillAmount = Mathf.Clamp01((held - 1) / 2);
            if (held >= 3) { held = -1; App.I.OpenPadTest(); }
        }
    }

    /// Paper confetti falling over a screen.
    public class Confetti : MonoBehaviour
    {
        class Bit { public Image i; public Vector2 v; public float spin, sway, phase; }
        readonly List<Bit> bits = new List<Bit>();
        static readonly Color[] colors = { Ui.Hex("#F43F5E"), Ui.Hex("#FACC15"), Ui.Hex("#22C55E"), Ui.Hex("#3B82F6"), Ui.Hex("#A855F7"), Ui.Hex("#FB923C"), Ui.Hex("#2DD4BF") };
        public float rain;   // seconds of continuous rain left

        public static Confetti On(RectTransform parent)
        {
            var r = Ui.Fill(Ui.Node(parent, "confetti"));
            return r.gameObject.AddComponent<Confetti>();
        }

        public void Burst(Vector2 at, int count, float speed = 900)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(20f, 160f) * Mathf.Deg2Rad;
                Add(at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(speed * .4f, speed));
            }
        }

        void Add(Vector2 at, Vector2 v)
        {
            var img = Ui.Img(transform, "confetti", colors[Random.Range(0, colors.Length)], at, new Vector2(18, 28) * Random.Range(.8f, 1.5f));
            bits.Add(new Bit { i = img, v = v, spin = Random.Range(-400, 400), sway = Random.Range(40, 120), phase = Random.value * 6 });
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var size = ((RectTransform)transform).rect.size;
            if (rain > 0)
            {
                rain -= dt;
                for (int k = 0; k < 3; k++) if (Random.value < .7f) Add(new Vector2(Random.Range(-size.x / 2, size.x / 2), size.y / 2 + 30), new Vector2(0, -Random.Range(120, 260)));
            }
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.v.y -= 700 * dt;
                b.v.y = Mathf.Max(b.v.y, -330);
                b.v.x *= Mathf.Exp(-dt * 1.5f);
                var r = b.i.rectTransform;
                b.phase += dt * 3;
                r.anchoredPosition += (b.v + new Vector2(Mathf.Sin(b.phase) * b.sway, 0)) * dt;
                r.localRotation = Quaternion.Euler(Mathf.Sin(b.phase * 1.3f) * 60, 0, r.localEulerAngles.z + b.spin * dt);
                if (r.anchoredPosition.y < -size.y / 2 - 60) { Destroy(b.i.gameObject); bits.RemoveAt(i); }
            }
        }
    }

    // ==================================================================== 1. who is playing
    public class WhoScreen : Scr
    {
        public override void Build()
        {
            Ui.Background(r, new Vector2(0, -60));
            var safe = Kit.Safe(r);
            // the game's name, only here on the first screen
            Kit.Title(safe, "אלופי השלט", .5f, 128);
            var sub = Kit.Title(safe, "מי משחק?", .5f, 76);
            sub.rectTransform.anchoredPosition = new Vector2(0, -138);
            sub.color = Color.white;
            var rv = RobotView.Make(r, new Vector2(-App.I.Width / 2 + 200, -215), new Vector2(360, 480));
            rv.robot.loopAct = true; rv.robot.Wave(); rv.yaw = 22;
            var ps = Save.Data.profiles;
            int n = ps.Count;
            float w = n <= 3 ? 400 : n == 4 ? 340 : 280, h = w * 1.1f, gap = 50;
            float total = n * w + (n - 1) * gap;
            for (int i = 0; i < n; i++)
            {
                int k = i;
                float x = total / 2 - w / 2 - i * (w + gap);   // first profile on the right
                var b = Btn.Make(r, new Vector2(x, 0), new Vector2(w, h), () => Choose(k));
                var face = Ui.GlassCard(b.transform, Vector2.zero, new Vector2(w, h), Color.white, Ui.Radius, .35f);
                b.face = face.rectTransform;
                float ring = w * .68f;
                Ui.Img(face.transform, "disc", Ui.Hex("#EFE3D0"), new Vector2(0, h * .1f), Vector2.one * ring);
                Ui.AnimatedRing(face.transform, new Vector2(0, h * .1f), ring, Ui.Hex("#FFB547"), Ui.Hex("#FFB547").A(.18f), Mathf.Max(.04f, ps[i].TotalStars / 72f), .3f + .1f * i);
                Ui.Img(face.transform, Kit.Avatar(ps[i].avatar), Color.white, new Vector2(0, h * .1f), Vector2.one * ring * .82f);
                for (int s = -1; s <= 1; s++)
                    Ui.Img(face.transform, "star_gold", Color.white, new Vector2(s * ring * .3f, h * .1f - ring * .42f + (s == 0 ? -8 : 6)), Vector2.one * (s == 0 ? 64 : 46));
                Ui.Text(face.transform, ps[i].name, w * .18f, Ui.Ink, new Vector2(0, -h * .36f), new Vector2(w - 40, 100));
                Ui.PopIn(b.transform, .05f * i);
                if (i == (Save.Data.last >= 0 ? Save.Data.last : 0)) layer.first = b;
            }
            var add = Btn.Make(r, new Vector2(0, -h / 2 - 120), new Vector2(220, 170), () => App.I.Card<AddProfileCard>());
            var af = Ui.GlassCard(add.transform, Vector2.zero, new Vector2(220, 170), Ui.Hex("#3D6FD8"), Ui.Radius, .4f);
            add.face = af.rectTransform;
            Ui.Icon(af.transform, "ic_plus", Ui.Cream, Vector2.zero, 90);
            Kit.HiddenCorner(r);
        }

        void Choose(int i)
        {
            Save.Data.last = i;
            Save.Write();
            Voice.Say(Save.Player.name + "! " + "יאללה, משחקים!");
            if (!Save.Player.metPad) App.I.Show<MeetScreen>();
            else App.I.Show<MapScreen>();
        }
    }

    // ==================================================================== new profile, typed by a parent
    public class AddProfileCard : Scr
    {
        public static bool Open;
        public override bool NeedsPad => false;
        string name = "";
        int avatar = 2;
        TextMeshProUGUI field;
        readonly List<Image> marks = new List<Image>();
        TouchScreenKeyboard kb;

        public override void Build()
        {
            Open = true;
            Ui.Fill(Ui.Img(r, null, new Color(0, 0, 0, .6f), Vector2.zero, Vector2.zero, true).rectTransform);
            var card = Ui.ShadowCard(r, Vector2.zero, new Vector2(1300, 860), Ui.Navy2);
            Ui.Text(card.transform, "שחקן חדש", 90, Ui.Cream, new Vector2(0, 330), new Vector2(1000, 120));
            var fb = Btn.Make(card.transform, new Vector2(0, 180), new Vector2(900, 130), OpenKeyboard);
            fb.focusable = false;
            Ui.Card(fb.transform, Vector2.zero, new Vector2(900, 130), Ui.Cream, 40);
            field = Ui.Text(fb.transform, "", 70, Ui.Ink, new Vector2(0, 4), new Vector2(840, 120));
            for (int i = 0; i < 6; i++)
            {
                int k = i;
                float x = 2.5f * 175 - i * 175;
                var b = Btn.Make(card.transform, new Vector2(x, -30), new Vector2(150, 150), () => { avatar = k; Mark(); });
                var m = Ui.Img(b.transform, "ring", Ui.Gold, Vector2.zero, new Vector2(170, 170));
                marks.Add(m);
                var face = Ui.Img(b.transform, Kit.Avatar(Kit.Avatars[i]), Color.white, Vector2.zero, new Vector2(140, 140));
                b.face = face.rectTransform;
            }
            Mark();
            layer.first = Ui.Button(card.transform, "שמירה", Ui.Green, new Vector2(230, -280), new Vector2(380, 130), Done);
            Ui.Button(card.transform, "ביטול", Ui.Purple, new Vector2(-230, -280), new Vector2(380, 130), Back);
            OpenKeyboard();
#if !UNITY_ANDROID || UNITY_EDITOR
            if (Keyboard.current != null) Keyboard.current.onTextInput += Typed;
#endif
        }

        void Mark() { for (int i = 0; i < marks.Count; i++) marks[i].color = i == avatar ? Ui.Gold : Color.clear; }

        void OpenKeyboard()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            kb = TouchScreenKeyboard.Open(name, TouchScreenKeyboardType.Default, false, false, false, false, "שם");
#endif
        }

        void Typed(char c)
        {
            if (c == '\b') { if (name.Length > 0) name = name.Substring(0, name.Length - 1); }
            else if (!char.IsControl(c) && name.Length < 12) name += c;
        }

        void Update()
        {
            if (kb != null && kb.status == TouchScreenKeyboard.Status.Visible) name = kb.text.Length > 12 ? kb.text.Substring(0, 12) : kb.text;
            bool caret = Mathf.Repeat(Time.unscaledTime, 1) < .5f;
            Ui.Set(field, name.Length == 0 ? (caret ? "|" : " ") : name + (caret ? "|" : " "));
        }

        void Done()
        {
            string n = name.Trim();
            if (n.Length == 0) n = "שחקן";
            Save.Data.profiles.Add(new Profile { name = n, avatar = Kit.Avatars[avatar] });
            Save.Write();
            Close();
            App.I.Show<WhoScreen>();
        }

        public override void Back() => Close();

        void Close()
        {
            Open = false;
            if (kb != null) kb.active = false;
#if !UNITY_ANDROID || UNITY_EDITOR
            if (Keyboard.current != null) Keyboard.current.onTextInput -= Typed;
#endif
            App.I.Close(this);
        }

        void OnDestroy() { Open = false; }
    }

    // ==================================================================== 2. connect the gamepad
    public class ConnectCard : Scr
    {
        public bool first;
        MirrorPad pad;
        RectTransform connected, waiting;
        bool was;
        float since;

        public override bool NeedsPad => false;

        public override void Build()
        {
            Ui.Background(r, new Vector2(0, 40));
            var safe = Kit.Safe(r);
            Kit.Title(safe, "חברו את השלט", .5f, 110);
            pad = MirrorPad.Make(r, Vector2.zero, .4f);
            pad.Fit(new Vector2(0, 70), new Vector2(700, 470));
            pad.live = false; pad.connectDemo = true; pad.dim = false;
            // bluetooth wave to a phone
            var ph = Ui.Node(r, "phone", new Vector2(470, 260), Vector2.zero);
            Ui.Icon(ph, "ic_phone", Ui.Hex("#BFD3FF"), new Vector2(70, 0), 150);
            Ui.Icon(ph, "ic_bluetooth", Ui.Hex("#BFD3FF"), new Vector2(70, 8), 60);
            for (int i = 0; i < 3; i++) Ui.Img(ph, "ic_wave", Ui.Hex("#BFD3FF"), new Vector2(-30, -10), new Vector2(110, 110)).name = "wave" + i;

            waiting = Ui.Node(r, "waiting", new Vector2(0, -350), Vector2.zero);
            Ui.GlassCard(waiting, new Vector2(0, 40), new Vector2(1560, 92), Ui.Hex("#1A2138"), 40, 0);
            Ui.Text(waiting, "לחצו יחד על הכפתור הקטן ועל הכפתור העגול, עד שהאור מהבהב בכחול", 46, Ui.Cream.A(.9f), new Vector2(0, 40), new Vector2(1500, 70), TextAlignmentOptions.Center, false);
            layer.first = Ui.Button(waiting, "פתחו הגדרות בלוטות'", Ui.Hex("#3D7BFF"), new Vector2(0, -70), new Vector2(760, 116), Native.OpenBluetoothSettings, "ic_bluetooth", 54);

            connected = Ui.Node(r, "connected", new Vector2(0, -300), Vector2.zero);
            Ui.ShadowCard(connected, new Vector2(0, 40), new Vector2(520, 120), Color.white, 36);
            Ui.Text(connected, "השלט מחובר!", 56, Ui.Ink, new Vector2(0, 32), new Vector2(480, 100));
            Ui.Img(connected, "disc", Ui.Green, new Vector2(0, 110), new Vector2(100, 100));
            Ui.Icon(connected, "ic_check", Color.white, new Vector2(0, 110), 64);
            if (first) Ui.Button(connected, "יאללה!", Ui.Green, new Vector2(0, -90), new Vector2(560, 120), Go);
            connected.gameObject.SetActive(false);
            Kit.HiddenCorner(r);
            Voice.Say("חברו את השלט");
        }

        void Update()
        {
            float now = Time.unscaledTime;
            pad.lightbar = Mathf.Repeat(now, .6f) < .3f ? 1 : 0;
            for (int i = 0; i < 3; i++)
            {
                var w = transform.Find("phone/wave" + i);
                if (w == null) continue;
                float k = Mathf.Repeat(now * .8f + i / 3f, 1);
                w.localScale = Vector3.one * (.5f + k);
                w.GetComponent<Image>().color = Ui.Hex("#BFD3FF").A(1 - k);
            }
            bool on = Pad.Connected;
            if (on != was)
            {
                was = on; since = 0;
                connected.gameObject.SetActive(on); waiting.gameObject.SetActive(!on);
                pad.connectDemo = !on; pad.live = on;
                if (on) { Sound.Play("connect"); Ui.PopIn(connected); Voice.Say("השלט מחובר!"); if (first) layer.first = connected.GetComponentInChildren<Btn>(); }
            }
            since += Time.unscaledDeltaTime;
            // after a disconnect in the middle of play, carry on by itself once the controller is back
            if (on && !first && since > 1.4f) Go();
        }

        void Go()
        {
            App.I.ConnectClosed();
            App.I.Close(this);
        }

        public override void Back() { if (Pad.Connected) Go(); }
    }

    // ==================================================================== 3. meet your gamepad (free play)
    public class MeetScreen : Scr
    {
        MirrorPad pad;
        RectTransform fx;
        Confetti confetti;
        Image exitRing;
        float optionsHeld;
        readonly List<(Image i, Vector2 v, float life, float phase)> floaters = new List<(Image, Vector2, float, float)>();

        public override void Build()
        {
            Ui.Background(r);
            // soft coloured shapes floating in the background, as in the mockup
            var shapes = new[] { "balloon_triangle", "balloon_circle", "balloon_cross", "balloon_square" };
            for (int i = 0; i < 12; i++)
            {
                var b = Ui.Img(r, shapes[i % 4], Color.white.A(.35f), new Vector2(Random.Range(-900, 900), Random.Range(-450, 450)), new Vector2(120, 160));
                b.name = "bg";
            }
            var safe = Kit.Safe(r);
            Kit.Title(safe, "לחצו על מה שבא לכם!", .5f, 100);
            pad = MirrorPad.Make(r, Vector2.zero, .5f);
            pad.Fit(new Vector2(-80, -135), new Vector2(1300, 790));
            // the robot peeks in from the corner
            var rv = RobotView.Make(r, new Vector2(App.I.Width / 2 - 170, -370), new Vector2(360, 480));
            rv.robot.loopAct = true; rv.robot.Do(Robot.Act.Peek, 3); rv.robot.eyes = Robot.Eyes.Excited; rv.yaw = -30;
            pad.dim = false; pad.freePlay = true;
            fx = Ui.Fill(Ui.Node(r, "fx"));
            confetti = Confetti.On(r);
            var exit = Kit.Corner(safe, "ic_close", 0, Exit, 150);
            exitRing = Ui.Img(exit.transform, "ring", Ui.Gold, Vector2.zero, new Vector2(170, 170));
            exitRing.type = Image.Type.Filled; exitRing.fillMethod = Image.FillMethod.Radial360; exitRing.fillAmount = 0;
            layer.back = null;   // circle launches a balloon here
            Voice.Say("לחצו על מה שבא לכם!");
            Sound.Music("m_menu");
        }

        Vector2 PadToFx(Part p)
        {
            Vector2 local = pad.PartPos(p);
            Vector3 world = pad.Root.TransformPoint(local);
            return fx.InverseTransformPoint(world);
        }

        void Update()
        {
            var s = Pad.Now; var o = Pad.Prev;
            void Balloon(bool now, bool before, Part p, string kind)
            {
                if (!now || before) return;
                var i = Ui.Img(fx, "balloon_" + kind, Color.white, PadToFx(p), new Vector2(160, 218));
                floaters.Add((i, new Vector2(Random.Range(-80, 80), 260), 3.2f, Random.value * 6));
                Sound.Play("boing", .8f, Random.Range(.9f, 1.2f));
                pad.Burst(p, null, 8);
            }
            Balloon(s.north, o.north, Part.North, "triangle");
            Balloon(s.east, o.east, Part.East, "circle");
            Balloon(s.south, o.south, Part.South, "cross");
            Balloon(s.west, o.west, Part.West, "square");
            if (s.touchpad && !o.touchpad) { confetti.Burst(PadToFx(Part.Touchpad), 60, 1100); Sound.Play("confetti"); }
            void Spark(bool now, bool before, Part p) { if (now && !before) { pad.Burst(p, null, 10); Sound.Play("sparkle", .7f); } }
            Spark(s.l1, o.l1, Part.L1); Spark(s.r1, o.r1, Part.R1); Spark(s.create, o.create, Part.Create);
            Spark(s.home, o.home, Part.Home); Spark(s.l3, o.l3, Part.LS); Spark(s.r3, o.r3, Part.RS);
            Spark(s.dpad.sqrMagnitude > .25f, o.dpad.sqrMagnitude > .25f, Part.Dpad);
            Spark(s.options && optionsHeld < .1f, o.options, Part.Options);
            Sound.Tone(Mathf.Max(s.l2, s.r2));
            // glowing trails behind the sticks
            if (s.ls.sqrMagnitude > .04f) Trail(Part.LS, Ui.Green);
            if (s.rs.sqrMagnitude > .04f) Trail(Part.RS, Ui.Hex("#B98CFF"));
            // holding options leaves: a ring fills round the exit button
            optionsHeld = s.options ? optionsHeld + Time.unscaledDeltaTime : 0;
            exitRing.fillAmount = Mathf.Clamp01((optionsHeld - .3f) / 1.2f);
            if (optionsHeld > 1.5f) { optionsHeld = -100; Exit(); }

            float dt = Time.unscaledDeltaTime;
            for (int k = floaters.Count - 1; k >= 0; k--)
            {
                var f = floaters[k];
                f.life -= dt; f.phase += dt * 2.5f;
                if (f.i == null) { floaters.RemoveAt(k); continue; }
                var rt = f.i.rectTransform;
                rt.anchoredPosition += new Vector2(f.v.x + Mathf.Sin(f.phase) * 60, f.v.y) * dt;
                rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(f.phase) * 10);
                f.i.color = Color.white.A(Mathf.Clamp01(f.life));
                if (f.life <= 0) { Destroy(f.i.gameObject); floaters.RemoveAt(k); }
                else floaters[k] = f;
            }
        }

        float trailClock;
        void Trail(Part p, Color c)
        {
            trailClock += Time.unscaledDeltaTime;
            var g = Ui.Glow(fx, c, PadToFx(p), 120);
            var go = g.gameObject;
            Ui.Tween(.7f, t => { if (g != null) { g.color = c.A(.8f * (1 - t)); g.rectTransform.localScale = Vector3.one * (1 - .5f * t); } }, () => Destroy(go));
        }

        void Exit()
        {
            Sound.Tone(0);
            if (Save.Player != null) { Save.Player.metPad = true; Save.Write(); }
            App.I.Show<MapScreen>();
        }

        void OnDestroy() => Sound.Tone(0);
    }

    // ==================================================================== 4. track map
    public class MapScreen : Scr
    {
        public override void Build()
        {
            Ui.Background(r, new Vector2(0, -40));
            var safe = Kit.Safe(r);
            Kit.Title(safe, "בחרו מסלול", .5f, 110);
            var p = Save.Player;
            Kit.Corner(safe, "ic_back", 0, Back, 120);
            var album = Kit.Corner(safe, "ic_album", 1, () => App.I.Show<AlbumScreen>(), 120);
            // a small avatar of who is playing, beside the album
            var av = Ui.Img(safe, Kit.Avatar(p.avatar), Color.white, Vector2.zero, new Vector2(110, 110));
            av.rectTransform.anchorMin = av.rectTransform.anchorMax = new Vector2(1, 1);
            av.rectTransform.anchoredPosition = new Vector2(-210, -60);

            float W = App.I.Width * .9f;
            float cw = Mathf.Min(420, (W - 300 - 230) / 3), ch = 780, gap = 34;
            float total = 3 * cw + 290 + 3 * gap;
            float x = total / 2 - 70;
            Btn firstNode = null;
            for (int t = 0; t < 3; t++)
            {
                float cx = x - cw / 2;
                var n = TrackCard(t, new Vector2(cx, -70), new Vector2(cw, ch));
                if (firstNode == null) firstNode = n;
                x -= cw + gap;
            }
            // the fourth card: free play
            var meet = Btn.Make(r, new Vector2(x - 145, -70), new Vector2(290, ch), () => App.I.Show<MeetScreen>());
            var mf = Ui.GlassCard(meet.transform, Vector2.zero, new Vector2(290, ch), Ui.Hex("#3D6FD8"), Ui.Radius, .4f);
            meet.face = mf.rectTransform;
            var mp = MirrorPad.Make(mf.transform, Vector2.zero, .18f);
            mp.Fit(new Vector2(0, 90), new Vector2(250, 260));
            mp.dim = false; mp.freePlay = true;
            Ui.Icon(mf.transform, "ic_hand", Ui.Gold, new Vector2(0, -150), 110);
            Ui.Text(mf.transform, "היכרות", 64, Ui.Cream, new Vector2(0, 280), new Vector2(260, 90));
            layer.first = firstNode;
            // the robot waves beside the cards
            var rv = RobotView.Make(r, new Vector2(App.I.Width / 2 - 130, -290), new Vector2(300, 420));
            rv.robot.loopAct = true; rv.robot.Wave(); rv.yaw = -25;
            Sound.Music("m_menu");
            Voice.Say("בחרו מסלול");
        }

        static readonly Vector2[] path = MakePath();
        static Vector2[] MakePath()
        {
            var v = new Vector2[8];
            for (int i = 0; i < 8; i++) v[i] = new Vector2(40 + 80 * Mathf.Sin(i * 1.05f + .4f), -150 + i * 58);
            return v;
        }

        Btn TrackCard(int t, Vector2 pos, Vector2 size)
        {
            var p = Save.Player;
            bool open = p.TrackOpen(t);
            Color c = Stages.TrackColors[t], d = Stages.TrackDark[t];
            if (!open) { c = Color.Lerp(c, Ui.Navy3, .6f); d = Color.Lerp(d, Ui.Navy3, .6f); }
            var card = Ui.Node(r, "track" + t, pos, size);
            Ui.GlassCard(card, Vector2.zero, size, Color.Lerp(c, Color.white, .25f), Ui.Radius, open ? .5f : .15f);
            // the name on a glossy pill in the track colour
            var pill = Ui.Card(card, new Vector2(0, size.y / 2 - 70), new Vector2(size.x - 40, 104), d, 52);
            var ps2 = Ui.Img(pill.transform, "card_shine", Color.white, Vector2.zero, new Vector2(size.x - 40, 104)); ps2.pixelsPerUnitMultiplier = 64f / 52;
            Ui.Text(card, Stages.TrackNames[t], 54, Color.white, new Vector2(12, size.y / 2 - 66), new Vector2(190, 90), TextAlignmentOptions.Right);
            Ui.Icon(card, Stages.Icons[t], Color.white, new Vector2(size.x / 2 - 70, size.y / 2 - 70), 76);
            var mini = MirrorPad.Make(card, Vector2.zero, .1f);
            mini.Fit(new Vector2(-size.x / 2 + 62, size.y / 2 - 44), new Vector2(130, 115));
            mini.active = Stages.TrackParts[t]; mini.accent = Stages.TrackColors[t]; mini.boost = .7f; mini.insets = false;

            // winding path of 8 stage nodes
            for (int i = 0; i < 7; i++)
            {
                Vector2 a = path[i], b = path[i + 1];
                int dots = 4;
                for (int k = 1; k < dots; k++) Ui.Img(card, "disc", Color.white.A(.85f), Vector2.Lerp(a, b, k / (float)dots) + new Vector2(0, -40), new Vector2(12, 12));
            }
            int done = p.TrackDone(t), cur = p.Current(t);
            Btn first = null;
            for (int i = 0; i < 8; i++)
            {
                int k = i;
                bool ok = p.Open(t, i), isDone = p.Done(t, i), isCur = ok && i == cur && !isDone;
                Vector2 at = path[i] + new Vector2(0, -40);
                float s = isCur ? 96 : 76;
                if (ok)
                {
                    var b = Btn.Make(card, at, new Vector2(s, s), () => Play(t, k));
                    if (isCur) { var g = Ui.Glow(b.transform, Color.white, Vector2.zero, 220); b.gameObject.AddComponent<Pulse>().target = g; }
                    Ui.Img(b.transform, "disc", Color.black.A(.25f), new Vector2(0, -6), new Vector2(s, s));
                    var f = Ui.Img(b.transform, "disc", d, Vector2.zero, new Vector2(s, s));
                    Ui.Img(f.transform, "disc_shine", Color.white, Vector2.zero, new Vector2(s, s));
                    Ui.Img(f.transform, "ring", Color.white.A(.85f), Vector2.zero, new Vector2(s, s) * .96f);
                    if (isDone || isCur) Ui.Img(f.transform, "star_gold", Color.white, Vector2.zero, new Vector2(s, s) * .55f);
                    b.face = f.rectTransform;
                    int st = p.stars[t * 8 + i];
                    for (int q = 0; q < st; q++) Ui.Img(b.transform, "star_gold", Color.white, new Vector2((q - (st - 1) / 2f) * 26 - s / 2 - 6, 6 + (q == 1 && st == 3 ? 7 : 0)), new Vector2(30, 30));
                    if (isCur || (first == null && i == 7)) first = b;
                }
                else
                {
                    Ui.Img(card, "disc", Color.black.A(.25f), at + new Vector2(0, -6), new Vector2(s, s));
                    Ui.Img(card, "disc", d, at, new Vector2(s, s));
                    Ui.Icon(card, "ic_lock", Color.white.A(.8f), at, 40);
                }
            }
            // progress ring
            var ringAt = new Vector2(0, -size.y / 2 + 92);
            Ui.Img(card, "disc", Color.white.A(.55f), ringAt, new Vector2(140, 140));
            Ui.AnimatedRing(card, ringAt, 140, d, d.A(.2f), done / 8f, .35f + .1f * t);
            Ui.Text(card, done + "/8", 44, d, ringAt + new Vector2(0, 2), new Vector2(120, 60));
            if (!open)
            {
                Ui.Img(card, "disc", Ui.Navy.A(.7f), new Vector2(0, -40), new Vector2(200, 200));
                Ui.Icon(card, "ic_lock", Color.white, new Vector2(0, -40), 110);
            }
            Ui.PopIn(card, .08f * t);
            return first;
        }

        void Play(int t, int i) => App.I.Show<PlayScreen>(s => s.def = Stages.Get(t, i));

        public override void Back() => App.I.Show<WhoScreen>();
    }

    public class Pulse : MonoBehaviour
    {
        public Image target;
        void Update()
        {
            if (target == null) return;
            float k = .5f + .5f * Mathf.Sin(Time.unscaledTime * 4);
            target.color = Color.white.A(.25f + .45f * k);
            target.rectTransform.localScale = Vector3.one * (.9f + .2f * k);
        }
    }

    // ==================================================================== 7. sticker album
    public class AlbumScreen : Scr
    {
        int tab;
        RectTransform grid;
        readonly List<Image> tabs = new List<Image>();
        static string[] names;

        public static string Sticker(int id)
        {
            names ??= Resources.Load<TextAsset>("Art/stickers").text.Split('\n');
            return "st_" + names[id].Trim();
        }

        public override void Build()
        {
            Ui.Background(r);
            var safe = Kit.Safe(r);
            Kit.Title(safe, "האלבום שלי", 1, 110);
            Kit.Corner(safe, "ic_back", 0, Back, 120);
            var p = Save.Player;
            Ui.AnimatedRing(r, new Vector2(0, 370), 150, Ui.Gold, Ui.Gold.A(.2f), p.Stickers / 24f);
            Ui.Text(r, p.Stickers + "/24", 46, Ui.Cream, new Vector2(0, 374), new Vector2(140, 60));
            Ui.Text(r, "מדבקות", 40, Ui.Cream.A(.8f), new Vector2(0, 270), new Vector2(300, 60), TextAlignmentOptions.Center, false);
            for (int t = 0; t < 3; t++)
            {
                int k = t;
                var b = Btn.Make(r, new Vector2(330 - t * 330, 170), new Vector2(300, 100), () => { tab = k; Fill(); });
                var f = Ui.Card(b.transform, Vector2.zero, new Vector2(300, 100), Stages.TrackColors[t], 50);
                b.face = f.rectTransform;
                Ui.Icon(f.transform, Stages.Icons[t], Color.white, new Vector2(100, 0), 60);
                Ui.Text(f.transform, Stages.TrackNames[t], 50, Color.white, new Vector2(-30, 3), new Vector2(180, 80));
                tabs.Add(f);
                if (t == 0) layer.first = b;
            }
            grid = Ui.Node(r, "grid", new Vector2(0, -170), Vector2.zero);
            Fill();
        }

        void Fill()
        {
            for (int i = grid.childCount - 1; i >= 0; i--) Destroy(grid.GetChild(i).gameObject);
            for (int t = 0; t < 3; t++)
            {
                tabs[t].rectTransform.localScale = Vector3.one * (t == tab ? 1.08f : .92f);
                tabs[t].color = t == tab ? Stages.TrackColors[t] : Color.Lerp(Stages.TrackColors[t], Ui.Navy, .45f);
            }
            var p = Save.Player;
            for (int i = 0; i < 8; i++)
            {
                int id = tab * 8 + i;
                float x = 1.5f * 250 - (i % 4) * 250, y = i < 4 ? 125 : -125;
                bool got = p.stars[id] > 0;
                var cell = Ui.Node(grid, "cell" + i, new Vector2(x, y), new Vector2(220, 220));
                Ui.ShadowCard(cell, Vector2.zero, new Vector2(220, 220), got ? Ui.Cream : Ui.Navy3, 44);
                var st = Ui.Img(cell, Sticker(id), got ? Color.white : new Color(0, 0, 0, .55f), Vector2.zero, new Vector2(190, 190));
                if (got) { var sp = Ui.Img(cell, "sparkle", Color.white.A(.9f), new Vector2(70, 70), new Vector2(40, 40)); sp.gameObject.AddComponent<Twinkle>(); }
                else Ui.Icon(cell, "ic_lock", Color.white.A(.85f), Vector2.zero, 70);
                Ui.PopIn(cell, .03f * i, .3f);
            }
        }

        public override void Back() => App.I.Show<MapScreen>();
    }

    public class Twinkle : MonoBehaviour
    {
        float phase = Random.value * 6;
        void Update()
        {
            phase += Time.unscaledDeltaTime * 2.5f;
            float k = Mathf.Max(0, Mathf.Sin(phase));
            transform.localScale = Vector3.one * k;
            transform.localRotation = Quaternion.Euler(0, 0, phase * 40);
        }
    }

    /// A string that sways a little (the hanging stars).
    public class Swing : MonoBehaviour
    {
        public float phase;
        void Update() => transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * 1.6f + phase) * 2.5f);
    }

    /// Fireworks bursting high on both sides: rings of glowing sparks that spread and fade.
    public class Fireworks : MonoBehaviour
    {
        float next = .4f;
        static readonly Color[] cols = { Ui.Hex("#FF9FD6"), Ui.Hex("#FFE38A"), Ui.Hex("#8CF0FF"), Ui.Hex("#C7A6FF"), Ui.Hex("#FFFFFF") };
        void Update()
        {
            next -= Time.unscaledDeltaTime;
            if (next > 0) return;
            next = Random.Range(.5f, 1.1f);
            var rt = (RectTransform)transform;
            float side = Random.value < .5f ? -1 : 1;
            var at = new Vector2(side * Random.Range(380, 780), Random.Range(180, 420));
            var c = cols[Random.Range(0, cols.Length)];
            int n = 22;
            Sound.Play("pop", .25f, Random.Range(1.3f, 1.6f));
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var sp = Ui.Img(rt, "glow", c, at, Vector2.one * 30);
                sp.transform.SetSiblingIndex(Mathf.Min(2, rt.childCount - 1));
                var go = sp.gameObject;
                float dist = Random.Range(140, 190);
                Ui.Tween(1.1f, u =>
                {
                    if (sp == null) return;
                    float e = Ui.EaseOut(u);
                    sp.rectTransform.anchoredPosition = at + dir * dist * e + Vector2.down * 60 * u * u;
                    sp.color = c.A(1 - u);
                    sp.rectTransform.localScale = Vector3.one * (1 - .5f * u);
                }, () => Destroy(go));
            }
        }
    }

    // ==================================================================== 6. stage complete
    public class CompleteScreen : Scr
    {
        public StageDef def;
        public int stars;
        public bool newSticker;

        public override void Build()
        {
            Ui.Background(r);
            var conf = Confetti.On(r);
            conf.rain = 5;
            conf.Burst(new Vector2(0, -200), 120, 1300);
            var safe = Kit.Safe(r);
            gameObject.AddComponent<Fireworks>();
            var fly = Ui.Fill(Ui.Node(r, "fly"));
            for (int i = 0; i < 3; i++)
            {
                bool on = i < stars;
                int k = i;
                Vector2 home = new Vector2((k - 1) * 170, 395 + (k == 1 ? -10 : 20));
                // the stars hang on thin strings from the top of the screen
                var str = Ui.Img(fly, null, Color.white.A(.8f), home + new Vector2(0, 160), new Vector2(4, 320));
                str.gameObject.AddComponent<Swing>().phase = k;
                var st = Ui.Img(fly, on ? "star_gold" : "star_white", on ? Color.white : Color.white.A(.35f), home, Vector2.one * (k == 1 ? 170 : 130));
                if (!on) { Ui.PopIn(st.transform, .3f); continue; }
                // each star flies in from below with a spin, lands with a bounce, a chime and a burst of sparkles
                var start = new Vector2((k - 1) * 520, -560);
                st.rectTransform.anchoredPosition = start;
                st.rectTransform.localScale = Vector3.zero;
                float delay = .35f + .45f * k;
                Ui.Tween(delay, _ => { }, () =>
                {
                    Sound.Play("whoosh", .6f, 1.2f + .1f * k);
                    Ui.Tween(.55f, t =>
                    {
                        if (st == null) return;
                        float e = Ui.EaseOut(t);
                        st.rectTransform.anchoredPosition = Vector2.Lerp(start, home, e) + Vector2.up * Mathf.Sin(t * Mathf.PI) * 260;
                        st.rectTransform.localRotation = Quaternion.Euler(0, 0, (1 - e) * 540);
                        st.rectTransform.localScale = Vector3.one * Mathf.Lerp(.3f, 1, e);
                    }, () =>
                    {
                        if (st == null) return;
                        Sound.Play("star", 1, 1 + .12f * k);
                        Ui.PopIn(st.transform, 0, .35f);
                        for (int q = 0; q < 14; q++)
                        {
                            float a = q * Mathf.PI * 2 / 14;
                            var sp = Ui.Img(fly, "sparkle", Ui.Gold, home, Vector2.one * 50);
                            var go = sp.gameObject;
                            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                            Ui.Tween(.6f, u => { if (sp != null) { sp.rectTransform.anchoredPosition = home + dir * 170 * Ui.EaseOut(u); sp.color = Ui.Gold.A(1 - u); sp.rectTransform.localScale = Vector3.one * (1 - u * .6f); } }, () => Destroy(go));
                        }
                    });
                });
            }
            var title = Ui.Text(r, Stages.Praise[0], 150, Color.white, new Vector2(0, 268), new Vector2(1200, 180));
            Ui.PopIn(title.transform, .1f);
            // the robot jumps for joy in the middle
            var rv = RobotView.Make(r, new Vector2(0, -175), new Vector2(420, 540));
            rv.room = .55f;
            title.transform.SetAsLastSibling();
            rv.robot.loopAct = true; rv.robot.Celebrate(1.1f); rv.yaw = 0;
            var pad = MirrorPad.Make(r, Vector2.zero, .4f);
            pad.Fit(new Vector2(-560, -70), new Vector2(620, 470));
            pad.gold = def.parts; pad.thumbsUp = true; pad.dim = false; pad.live = false;
            Ui.Tween(1.2f, _ => { }, () => pad.Burst(def.parts, Ui.Gold, 14));

            var cardAt = new Vector2(560, -50);
            var card = Ui.Node(r, "sticker", cardAt, new Vector2(360, 400));
            Ui.GlassCard(card, Vector2.zero, new Vector2(360, 400), Ui.Hex("#DDE8FF"), Ui.Radius, .35f);
            var stImg = Ui.Img(card, AlbumScreen.Sticker(def.Id), Color.white, new Vector2(0, 36), new Vector2(250, 250));
            Ui.Img(card, "sparkle", Color.white, new Vector2(-115, 140), new Vector2(50, 50)).gameObject.AddComponent<Twinkle>();
            Ui.Text(card, newSticker ? "קיבלתם מדבקה!" : "המדבקה כבר באלבום!", 50, Color.white, new Vector2(0, -145), new Vector2(320, 76));
            // the sticker spins in, turning in 3D, and lands in place with a squash and a burst of confetti
            card.localScale = Vector3.zero;
            Ui.Tween(1.7f, _ => { }, () =>
            {
                Sound.Play("whoosh", .7f, .9f);
                Ui.Tween(1.0f, t =>
                {
                    if (card == null) return;
                    float e = Ui.EaseOut(t);
                    card.localRotation = Quaternion.Euler(0, (1 - e) * 900, (1 - e) * -25);
                    float sc = Mathf.Lerp(2.1f, 1, e);
                    card.localScale = Vector3.one * sc;
                    card.anchoredPosition = cardAt + new Vector2(0, (1 - e) * 300);
                }, () =>
                {
                    if (card == null) return;
                    card.localRotation = Quaternion.identity;
                    Sound.Play("sticker");
                    conf.Burst(cardAt, 60, 900);
                    Ui.Tween(.35f, t => { if (card != null) card.localScale = new Vector3(1 + .12f * Mathf.Sin(t * Mathf.PI), 1 - .12f * Mathf.Sin(t * Mathf.PI), 1); });
                });
            });

            var next = NextStage();
            float y = -405;
            if (next != null)
            {
                layer.first = Ui.Button(r, "שלב הבא", Ui.Green, new Vector2(-250, y), new Vector2(420, 130), () => App.I.Show<PlayScreen>(s => s.def = next));
                Ui.Button(r, "למפה", Ui.Purple, new Vector2(250, y), new Vector2(420, 130), Back);
            }
            else layer.first = Ui.Button(r, "למפה", Ui.Purple, new Vector2(0, y), new Vector2(420, 130), Back);
            Sound.Play("success");
            Voice.Say(newSticker ? "כל הכבוד! קיבלתם מדבקה!" : "כל הכבוד!");
            Sound.Music("m_menu");
        }

        StageDef NextStage()
        {
            var p = Save.Player;
            if (def.index < 7 && p.Open(def.track, def.index + 1)) return Stages.Get(def.track, def.index + 1);
            for (int t = 0; t < 3; t++)
                if (p.TrackOpen(t) && !p.Done(t, p.Current(t))) return Stages.Get(t, p.Current(t));
            return null;
        }

        public override void Back() => App.I.Show<MapScreen>();
    }

    // ==================================================================== pause card
    public class PauseCard : Scr
    {
        public static bool Open;
        public PlayScreen play;

        public override void Build()
        {
            Open = true;
            Ui.Fill(Ui.Img(r, null, new Color(0, 0, 0, .65f), Vector2.zero, Vector2.zero, true).rectTransform);
            var card = Ui.ShadowCard(r, Vector2.zero, new Vector2(840, 920), Ui.Navy2);
            Ui.Img(card.transform, "card_outline", Color.white.A(.15f), Vector2.zero, new Vector2(840, 920));
            Ui.Icon(card.transform, "ic_pause", Ui.Cream, new Vector2(0, 375), 84);
            layer.first = Ui.Button(card.transform, "להמשיך", Ui.Green, new Vector2(0, 240), new Vector2(600, 118), Back, "ic_play", 58);
            Ui.Button(card.transform, "להתחיל מחדש", Ui.Hex("#FF9A2E"), new Vector2(0, 105), new Vector2(600, 118), () => { Close(); play.Restart(); }, "ic_restart", 54);
            Ui.Button(card.transform, "למפה", Ui.Purple, new Vector2(0, -30), new Vector2(600, 118), () => { Close(); App.I.Show<MapScreen>(); }, "ic_map", 58);
            gfx = Ui.Button(card.transform, Gfx(), Ui.Navy3, new Vector2(0, -170), new Vector2(600, 104), () => { Quality.Toggle(); Ui.Set(gfx.GetComponentInChildren<TMPro.TextMeshProUGUI>(), Gfx()); }, "ic_gear", 44);
            // music and sound effects switch off separately, saved on this phone
            mus = Ui.Button(card.transform, Mus(), Ui.Navy3, new Vector2(165, -305), new Vector2(330, 104), () => { Save.Data.musicOn = !Save.Data.musicOn; Save.Write(); Ui.Set(mus.GetComponentInChildren<TMPro.TextMeshProUGUI>(), Mus()); }, null, 38);
            sfx = Ui.Button(card.transform, Sfx(), Ui.Navy3, new Vector2(-165, -305), new Vector2(330, 104), () => { Save.Data.sfxOn = !Save.Data.sfxOn; Save.Write(); Ui.Set(sfx.GetComponentInChildren<TMPro.TextMeshProUGUI>(), Sfx()); }, null, 38);
            Ui.PopIn(card.transform, 0, .3f);
        }

        Btn gfx, mus, sfx;
        static string Gfx() => Quality.High ? "גרפיקה: גבוהה" : "גרפיקה: רגילה";
        static string Mus() => Save.Data.musicOn ? "מוזיקה: פועלת" : "מוזיקה: כבויה";
        static string Sfx() => Save.Data.sfxOn ? "צלילים: פועלים" : "צלילים: כבויים";

        void Update() { if (Pad.OptionsDown && layer.enabled) Back(); }

        public override void Back() => Close();

        void Close() { Open = false; App.I.Close(this); }

        void OnDestroy() { Open = false; }
    }

    // ==================================================================== 8. parent check screen
    public class PadTestScreen : Scr
    {
        public override bool NeedsPad => false;
        MirrorPad pad;
        TextMeshProUGUI info;
        float backHeld;

        public override void Build()
        {
            Ui.Background(r);
            var safe = Kit.Safe(r);
            Kit.Title(safe, "בדיקת שלט", 1, 90);
            layer.first = Kit.Corner(safe, "ic_back", 0, Back, 120);
            layer.back = null;   // circle is tested here: a long press of it leaves
            pad = MirrorPad.Make(r, Vector2.zero, .4f);
            pad.Fit(new Vector2(-420, -60), new Vector2(980, 820));
            pad.dim = false; pad.freePlay = true;
            var panel = Ui.Card(r, new Vector2(520, -95), new Vector2(820, 790), Ui.Navy2, 40);
            info = Ui.Text(panel.transform, "", 28, Ui.Cream, Vector2.zero, new Vector2(760, 750), TextAlignmentOptions.TopLeft, false);
            info.GetComponent<RtlFit>().enabled = false;
            Destroy(info.GetComponent<RtlFit>());
        }

        static string F(float v) => v.ToString("+0.00;-0.00; 0.00");

        readonly List<(string name, bool ok)> tried = new List<(string, bool)>();
        void Seen(PadState s)
        {
            if (tried.Count == 0)
                foreach (var n in new[] { "LS up", "LS down", "LS left", "LS right", "RS up", "RS down", "RS left", "RS right", "L3", "R3", "L2 full", "R2 full", "L1", "R1", "Cross", "Circle", "Square", "Triangle", "D-pad up", "D-pad down", "D-pad left", "D-pad right", "Create", "Options", "PS", "Touchpad" })
                    tried.Add((n, false));
            bool[] now = { s.lsRaw.y > .8f, s.lsRaw.y < -.8f, s.lsRaw.x < -.8f, s.lsRaw.x > .8f, s.rsRaw.y > .8f, s.rsRaw.y < -.8f, s.rsRaw.x < -.8f, s.rsRaw.x > .8f, s.l3, s.r3, s.l2 > .95f, s.r2 > .95f, s.l1, s.r1, s.south, s.east, s.west, s.north, s.dpad.y > .5f, s.dpad.y < -.5f, s.dpad.x < -.5f, s.dpad.x > .5f, s.create, s.options, s.home, s.touchpad };
            for (int i = 0; i < tried.Count; i++) if (now[i] && !tried[i].ok) tried[i] = (tried[i].name, true);
        }
        static string V(Vector2 v) => F(v.x) + " " + F(v.y);

        void Update()
        {
            var s = Pad.Now;
            var b = new StringBuilder();
            b.Append("<b>Connected:</b> ").Append(Pad.Connected).Append("   <b>Name:</b> ").Append(Pad.Name).Append('\n');
            var g = Gamepad.current;
            b.Append("<b>Input System:</b> ").Append(g != null ? g.layout + " (" + g.displayName + ")" : "none").Append('\n');
            b.Append("<b>Raw device:</b> ").Append(Native.RawDeviceName).Append('\n');
            b.Append("<b>Right stick from:</b> ").Append(Pad.RightStickSource).Append("   <b>Triggers from:</b> ").Append(Pad.TriggerSource).Append('\n');
            b.Append("<b>Voice:</b> ").Append(new[] { "starting", "Hebrew ready", "no Hebrew voice" }[Mathf.Clamp(Native.SpeechState, 0, 2)]).Append("\n\n");
            b.Append("Left stick   ").Append(V(s.lsRaw)).Append("   L3 ").Append(s.l3 ? 1 : 0).Append('\n');
            b.Append("Right stick  ").Append(V(s.rsRaw)).Append("   R3 ").Append(s.r3 ? 1 : 0).Append('\n');
            b.Append("L2 ").Append(F(s.l2)).Append("    R2 ").Append(F(s.r2)).Append('\n');
            b.Append("L1 ").Append(s.l1 ? 1 : 0).Append("  R1 ").Append(s.r1 ? 1 : 0).Append("  D-pad ").Append(V(s.dpad)).Append('\n');
            b.Append("Cross ").Append(s.south ? 1 : 0).Append("  Circle ").Append(s.east ? 1 : 0).Append("  Square ").Append(s.west ? 1 : 0).Append("  Triangle ").Append(s.north ? 1 : 0).Append('\n');
            b.Append("Options ").Append(s.options ? 1 : 0).Append("  Create ").Append(s.create ? 1 : 0).Append("  PS ").Append(s.home ? 1 : 0).Append("  Touchpad ").Append(s.touchpad ? 1 : 0).Append("\n\n");
            if (g != null)
            {
                b.Append("<b>Input System controls:</b>\n");
                int n = 0;
                foreach (var c in g.allControls)
                {
                    if (c is UnityEngine.InputSystem.Controls.AxisControl a && !(c.parent is UnityEngine.InputSystem.Controls.StickControl) && c.name != "x" && c.name != "y")
                    {
                        float v = a.ReadValue();
                        if (Mathf.Abs(v) > .02f) { b.Append(c.name).Append(' ').Append(F(v)).Append("  "); if (++n % 4 == 0) b.Append('\n'); }
                    }
                }
                b.Append('\n');
            }
            // every control, ticked once it has been tried: lets a parent check the whole DualSense in a minute
            Seen(s);
            b.Append("<b>Tried:</b> ");
            foreach (var (name, ok) in tried) b.Append(ok ? "<color=#5BE37D>" : "<color=#8890A8>").Append(name).Append("</color>  ");
            b.Append("\n<size=24>Android DualSense: Cross=BUTTON_A(96) Circle=B(97) Square=X(99) Triangle=Y(100) L1=102 R1=103 L2=LTRIGGER(+104) R2=RTRIGGER(+105) Create=SELECT(109) Options=START(108) PS=MODE(110) L3=106 R3=107, left stick X/Y, right stick Z/RZ, d-pad HAT_X/HAT_Y; Y axes are flipped so up is +1</size>\n\n");
            var raw = Pad.Raw;
            if (raw != null)
            {
                b.Append("<b>Android axes:</b>\n");
                int n = 0;
                for (int i = 0; i < 48; i++)
                {
                    if (float.IsNaN(raw[i])) continue;
                    b.Append(AxisName(i)).Append(' ').Append(F(raw[i])).Append("  ");
                    if (++n % 4 == 0) b.Append('\n');
                }
                b.Append("\n<b>Android keys down:</b> ");
                for (int k = 0; k < 320; k++) if (raw[48 + k] > .5f) b.Append(k).Append(' ');
                b.Append("  <b>last:</b> ").Append(Native.LastKeyCode);
            }
            info.text = b.ToString();
            // circle is a button to test here, so leaving takes a long press of it
            backHeld = s.east ? backHeld + Time.unscaledDeltaTime : 0;
            if (backHeld > 2) { backHeld = -100; Back(); }
        }

        static string AxisName(int a)
        {
            switch (a)
            {
                case 0: return "X"; case 1: return "Y"; case 11: return "Z"; case 12: return "RX"; case 13: return "RY"; case 14: return "RZ";
                case 15: return "HAT_X"; case 16: return "HAT_Y"; case 17: return "LTRIG"; case 18: return "RTRIG"; case 22: return "GAS"; case 23: return "BRAKE";
            }
            return "A" + a;
        }

        public override void Back() => App.I.Show<WhoScreen>();
    }
}
