using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Alufei
{
    /// The mirror gamepad: a DualSense seen from the child's own eyes, held by two cartoon hands, that copies the real
    /// controller every frame. Parts the current step needs glow in the track colour with a pulsing halo and a moving
    /// thumb or finger showing the motion; everything else is dimmed. Triggers get a side-view inset with no text.
    public class MirrorPad : MonoBehaviour
    {
        public const float W = 1400, H = 960;
        /// The box the drawing needs, in pad pixels around its centre (hands may run off the bottom).
        public static readonly Rect Base = new Rect(-570, -500, 1140, 880);
        public bool insets = true;
        Rect bounds;
        bool fitted;
        Vector2 fitCenter, fitSize;

        public Part active;
        public Color accent = Ui.Green;
        public Hint hint;
        public float boost = 1;          // hint size, grows when the child is stuck
        public bool live = true;
        public bool dim = true;
        public Part gold;
        public bool thumbsUp, connectDemo, freePlay;
        public float lightbar;           // 0..1 blue flash of the light bars

        RectTransform root;
        static Dictionary<string, Vector4> layout;
        readonly Dictionary<string, Image> img = new Dictionary<string, Image>();
        readonly Dictionary<Part, Image> halo = new Dictionary<Part, Image>();
        readonly Dictionary<Part, Vector2> home = new Dictionary<Part, Vector2>();
        Image trigFillL, trigFillR, thumbL, thumbR, handL, handR, thumbsUpImg;
        Image arrowL, arrowR, capRingL, capRingR;
        Inset insetR, insetL;
        Vector2 thumbTip;
        PadState shown;
        readonly List<Spark> sparks = new List<Spark>();

        class Spark { public Image i; public Vector2 v; public float life, spin; }

        class Inset
        {
            public RectTransform card, trigger, finger, arrow;
            public Image trigImg, glow;
            public float press;
        }

        public static MirrorPad Make(Transform parent, Vector2 pos, float scale)
        {
            var r = Ui.Node(parent, "mirrorPad", pos, new Vector2(W, H));
            var m = r.gameObject.AddComponent<MirrorPad>();
            m.root = r;
            r.localScale = Vector3.one * scale;
            m.Build();
            return m;
        }

        /// Scale and position so the drawing fits a box (canvas units, in the parent's space).
        public void Fit(Vector2 center, Vector2 size)
        {
            fitCenter = center; fitSize = size;
            if (!fitted) { fitted = true; bounds = Wanted(); }
            Apply();
        }

        void Apply()
        {
            float s = Mathf.Min(fitSize.x / bounds.width, fitSize.y / bounds.height);
            root.localScale = Vector3.one * s;
            root.anchoredPosition = fitCenter - bounds.center * s;
        }

        /// The drawing grows to make room for the trigger insets only while one is shown.
        Rect Wanted()
        {
            var b = Base;
            bool r = insets && (active & Part.R2) != 0, l = insets && (active & Part.L2) != 0;
            if (r) b = Rect.MinMaxRect(b.xMin, b.yMin, 730, 610);
            if (l) b = Rect.MinMaxRect(-730, b.yMin, b.xMax, 610);
            return b;
        }

        public float Scale => root.localScale.x;

        static void LoadLayout()
        {
            if (layout != null) return;
            layout = new Dictionary<string, Vector4>();
            var txt = Resources.Load<TextAsset>("Art/pad_layout");
            foreach (var line in txt.text.Split('\n'))
            {
                if (line.StartsWith("#") || line.Trim().Length == 0) continue;
                var p = line.Trim().Split(' ');
                float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
                layout[p[0]] = new Vector4(F(1), F(2), F(3), F(4));
            }
        }

        /// Pad pixels (y down, origin top left) to local units (y up, origin centre).
        static Vector2 L(float x, float y) => new Vector2(x - W / 2, H / 2 - y);

        Image Put(string sprite, string key, bool flip = false)
        {
            var v = layout[key];
            var i = Ui.Img(root, sprite, Color.white, L(v.x, v.y), new Vector2(v.z, v.w));
            i.name = key;
            if (flip) i.rectTransform.localScale = new Vector3(-1, 1, 1);
            img[key] = i;
            return i;
        }

        Image Halo(Part p, string key, float size)
        {
            var v = layout[key];
            var g = Ui.Glow(root, accent, L(v.x, v.y), size);
            g.color = Color.clear;
            halo[p] = g;
            home[p] = L(v.x, v.y);
            return g;
        }

        void Build()
        {
            LoadLayout();
            // halos sit behind everything so the glow spills round the plastic
            Halo(Part.L2, "pad_trigger_l", 420); Halo(Part.R2, "pad_trigger_r", 420);
            Halo(Part.L1, "pad_bumper_l", 360); Halo(Part.R1, "pad_bumper_r", 360);
            Put("pad_trigger", "pad_trigger_l"); Put("pad_trigger", "pad_trigger_r", true);
            Image FillOver(string key, bool flip)
            {
                var v = layout[key];
                var f = Ui.Img(root, "pad_trigger", Color.white, L(v.x, v.y), new Vector2(v.z, v.w));
                if (flip) f.rectTransform.localScale = new Vector3(-1, 1, 1);
                f.type = Image.Type.Filled; f.fillMethod = Image.FillMethod.Vertical; f.fillOrigin = 0; f.fillAmount = 0; f.name = key + "_fill";
                return f;
            }
            trigFillL = FillOver("pad_trigger_l", false); trigFillR = FillOver("pad_trigger_r", true);
            Put("pad_bumper", "pad_bumper_l"); Put("pad_bumper", "pad_bumper_r", true);
            Put("pad_body", "pad_body");
            Halo(Part.Touchpad, "pad_touchpad", 600);
            Put("pad_touchpad", "pad_touchpad");
            Put("pad_lightbar", "pad_lightbar_l", true); Put("pad_lightbar", "pad_lightbar_r");
            Halo(Part.Dpad, "pad_dpad", 380);
            Put("pad_dpad", "pad_dpad");
            foreach (var (p, k) in new[] { (Part.North, "triangle"), (Part.East, "circle"), (Part.South, "cross"), (Part.West, "square") })
            {
                Halo(p, "pad_btn_" + k, 230);
                Put("pad_btn_" + k, "pad_btn_" + k);
            }
            Halo(Part.Create, "pad_create", 170); Halo(Part.Options, "pad_options", 170); Halo(Part.Home, "pad_home", 190);
            Put("pad_pill", "pad_create"); Put("pad_pill", "pad_options"); Put("pad_home", "pad_home");
            Halo(Part.LS, "pad_stick_l", 400); Halo(Part.RS, "pad_stick_r", 400);
            Put("pad_stick", "pad_stick_l"); Put("pad_stick", "pad_stick_r");
            capRingL = Ui.Img(root, "halo_ring", Color.clear, home[Part.LS], new Vector2(170, 170));
            capRingR = Ui.Img(root, "halo_ring", Color.clear, home[Part.RS], new Vector2(170, 170));

            var tip = layout["thumb_tip"];
            thumbTip = new Vector2(tip.x, -tip.y);
            var tv = layout["thumb_l"];
            thumbL = Ui.Img(root, "thumb_l", Color.white, Vector2.zero, new Vector2(tv.z, tv.w)); thumbL.name = "thumb_l";
            thumbR = Ui.Img(root, "thumb_l", Color.white, Vector2.zero, new Vector2(tv.z, tv.w)); thumbR.name = "thumb_r";
            thumbR.rectTransform.localScale = new Vector3(-1, 1, 1);
            // pivot on the thumb tip, so it can follow the stick and stretch towards the palm
            var piv = new Vector2(.5f + thumbTip.x / tv.z, .5f + thumbTip.y / tv.w);
            thumbL.rectTransform.pivot = thumbR.rectTransform.pivot = piv;
            handL = Put("hand_l", "hand_l"); handR = Put("hand_l", "hand_r", true);
            thumbsUpImg = Ui.Img(root, "thumbs_up", Color.white, L(1080, 760), new Vector2(330, 418));
            thumbsUpImg.gameObject.SetActive(false);

            arrowL = Ui.Img(root, "arrow_up", Color.white, Vector2.zero, new Vector2(160, 260));
            arrowR = Ui.Img(root, "arrow_round", Color.white, Vector2.zero, new Vector2(300, 300));
            insetR = MakeInset(false);
            insetL = MakeInset(true);
        }

        Inset MakeInset(bool left)
        {
            var n = new Inset();
            float side = left ? -1 : 1;
            n.card = Ui.Node(root, left ? "insetL" : "insetR", new Vector2(side * 525, 405), new Vector2(400, 400));
            Ui.Card(n.card, new Vector2(0, -10), new Vector2(400, 400), new Color(0, 0, 0, .35f));
            Ui.Card(n.card, Vector2.zero, new Vector2(400, 400), Ui.Hex("#18204A"));
            Ui.Img(n.card, "card_outline", Color.white.A(.25f), Vector2.zero, new Vector2(400, 400));
            var art = Ui.Node(n.card, "art", Vector2.zero, new Vector2(400, 400));
            art.localScale = new Vector3(side, 1, 1);
            n.glow = Ui.Glow(art, accent, new Vector2(-80, 40), 300);
            var body = Ui.Img(art, "side_body", Color.white, new Vector2(30, -40), new Vector2(390, 390));
            Ui.Img(art, "side_bumper", Color.white, new Vector2(-80, 105), new Vector2(120, 52));
            // the trigger hinges at its top, under the bumper
            var hinge = Ui.Node(art, "hinge", new Vector2(-48, 84), Vector2.zero);
            n.trigger = hinge;
            n.trigImg = Ui.Img(hinge, "side_trigger", Color.white, new Vector2(-50, -70), new Vector2(150, 165));
            n.finger = Ui.Node(hinge, "finger", Vector2.zero, Vector2.zero);
            var f = Ui.Img(n.finger, "finger", Color.white, new Vector2(70, -210), new Vector2(150, 290));
            f.rectTransform.localRotation = Quaternion.Euler(0, 0, 38);
            n.arrow = Ui.Img(art, "arrow_up", Color.white, new Vector2(-150, -70), new Vector2(90, 150)).rectTransform;
            n.card.gameObject.SetActive(false);
            body.transform.SetAsFirstSibling(); n.glow.transform.SetAsFirstSibling();
            return n;
        }

        // ---------------------------------------------------------------- per frame
        void Update()
        {
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            if (fitted)
            {
                var w = Wanted();
                float k = 1 - Mathf.Exp(-dt * 6);
                bounds = Rect.MinMaxRect(Mathf.Lerp(bounds.xMin, w.xMin, k), Mathf.Lerp(bounds.yMin, w.yMin, k), Mathf.Lerp(bounds.xMax, w.xMax, k), Mathf.Lerp(bounds.yMax, w.yMax, k));
                Apply();
            }
            var s = live ? Pad.Now : new PadState();
            shown = s;
            bool anyActive = active != Part.None && dim;
            float pulse = .5f + .5f * Mathf.Sin(now * 4.2f);
            Color dimC = new Color(.55f, .58f, .66f, 1);

            // body and passive parts dim while something else is being taught
            foreach (var kv in img)
            {
                if (kv.Key.StartsWith("hand") || kv.Key.EndsWith("_fill")) continue;
                kv.Value.color = anyActive ? dimC : Color.white;
            }
            handL.color = handR.color = thumbL.color = thumbR.color = Color.white;

            // halos
            foreach (var kv in halo)
            {
                bool isGold = (gold & kv.Key) != 0;
                bool on = (active & kv.Key) != 0 || isGold;
                Color c = isGold ? Ui.Gold : accent;
                float a = on ? .55f + .45f * pulse : 0;
                if (!on && Pad.Using(kv.Key, s) && (freePlay || !dim)) { on = true; a = .7f; c = Ui.GlowC; }
                kv.Value.color = Color.Lerp(kv.Value.color, c.A(a), 1 - Mathf.Exp(-dt * 12));
                kv.Value.rectTransform.localScale = Vector3.one * (on ? 1 + .08f * pulse * boost : 1);
            }

            // sticks: tilt with the real stick, or show the motion when idle
            Vector2 lv = s.ls, rv = s.rs;
            float demoT = now * 1.6f;
            if ((active & Part.LS) != 0 && lv.sqrMagnitude < .01f) lv = Demo(LeftHint(), demoT);
            if ((active & Part.RS) != 0 && rv.sqrMagnitude < .01f) rv = Demo(RightHint(), demoT + 1);
            if (connectDemo) { lv = rv = Vector2.zero; }
            float travel = 34;
            Stick(Part.LS, "pad_stick_l", lv * travel, s.l3, thumbL, 1);
            Stick(Part.RS, "pad_stick_r", rv * travel, s.r3, thumbR, -1);

            // face buttons press down and flash
            Btn(Part.North, "pad_btn_triangle", s.north, Ui.Hex("#2DD4BF"));
            Btn(Part.East, "pad_btn_circle", s.east, Ui.Hex("#F43F5E"));
            Btn(Part.South, "pad_btn_cross", s.south, Ui.Hex("#60A5FA"));
            Btn(Part.West, "pad_btn_square", s.west, Ui.Hex("#E879F9"));
            Btn(Part.Options, "pad_options", s.options, Ui.GlowC);
            Btn(Part.Create, "pad_create", s.create || connectDemo && Mathf.Repeat(now, 1.6f) < 1.1f, Ui.GlowC);
            Btn(Part.Home, "pad_home", s.home || connectDemo && Mathf.Repeat(now, 1.6f) < 1.1f, Ui.GlowC);
            Btn(Part.Touchpad, "pad_touchpad", s.touchpad, Ui.GlowC);
            Btn(Part.L1, "pad_bumper_l", s.l1, Ui.GlowC);
            Btn(Part.R1, "pad_bumper_r", s.r1, Ui.GlowC);
            var dp = img["pad_dpad"];
            dp.rectTransform.localRotation = Quaternion.Euler(s.dpad.y * 8, -s.dpad.x * 8, 0);
            dp.rectTransform.anchoredPosition = home[Part.Dpad] + s.dpad * 5;
            if ((active & Part.Dpad) != 0 || (gold & Part.Dpad) != 0) dp.color = Color.white;

            // triggers fill up as far as they are pressed
            float l2 = s.l2, r2 = s.r2;
            Trigger(Part.L2, img["pad_trigger_l"], trigFillL, l2);
            Trigger(Part.R2, img["pad_trigger_r"], trigFillR, r2);

            // light bars
            Color bar = Color.Lerp(Ui.Hex("#5B8CFF").A(.55f), Ui.Hex("#3D7BFF"), lightbar);
            img["pad_lightbar_l"].color = img["pad_lightbar_r"].color = anyActive ? bar.A(.3f) : bar;

            // connect demo: thumbs press the small create button and the round button together
            if (connectDemo)
            {
                float press = Mathf.Repeat(now, 1.6f) < 1.1f ? 1 : 0;
                PlaceThumb(thumbL, L(486, 238 + 8 * press), 1, 1.45f);
                PlaceThumb(thumbR, L(712, 572 + 8 * press), -1, 1.05f);
            }

            // thumbs up at the end of a stage
            thumbsUpImg.gameObject.SetActive(thumbsUp);
            thumbR.gameObject.SetActive(!thumbsUp);
            handR.gameObject.SetActive(!thumbsUp);
            if (thumbsUp) thumbsUpImg.rectTransform.localRotation = Quaternion.Euler(0, 0, 6 * Mathf.Sin(now * 3));

            Arrows(now);
            Insets(s, now, dt);
            Sparks(dt);
        }

        Hint LeftHint()
        {
            switch (hint)
            {
                case Hint.LeftUp: return Hint.LeftUp;
                case Hint.LeftLR: case Hint.GasSteer: return Hint.LeftLR;
                case Hint.LeftAny: case Hint.WalkLook: case Hint.WalkAim: return Hint.LeftAny;
            }
            return Hint.None;
        }

        Hint RightHint()
        {
            switch (hint)
            {
                case Hint.RightAny: case Hint.RightAim: case Hint.WalkLook: case Hint.AimShoot: case Hint.WalkAim: return Hint.RightAny;
            }
            return Hint.None;
        }

        static Vector2 Demo(Hint h, float t)
        {
            float k = Mathf.SmoothStep(0, 1, Mathf.PingPong(t, 1));
            switch (h)
            {
                case Hint.LeftUp: return new Vector2(0, k);
                case Hint.LeftLR: return new Vector2(Mathf.Sin(t * 2.2f), 0);
                case Hint.LeftAny: case Hint.RightAny: return new Vector2(Mathf.Cos(t * 2.4f), Mathf.Sin(t * 2.4f)) * .9f;
            }
            return Vector2.zero;
        }

        void Stick(Part p, string key, Vector2 offset, bool click, Image thumb, float side)
        {
            var i = img[key];
            bool on = (active & p) != 0, isGold = (gold & p) != 0;
            var ring = p == Part.LS ? capRingL : capRingR;
            ring.rectTransform.anchoredPosition = home[p] + offset;
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 4.2f);
            ring.color = on ? accent.A(.75f + .25f * pulse) : isGold ? Ui.Gold : Color.clear;
            ring.rectTransform.localScale = Vector3.one * (1 + .08f * pulse);
            i.rectTransform.anchoredPosition = home[p] + offset;
            i.rectTransform.localScale = Vector3.one * (click ? .92f : 1);
            if (on) i.color = Color.Lerp(Color.white, accent, .55f + .15f * Mathf.Sin(Time.unscaledTime * 4.2f));
            else if (isGold) i.color = Ui.Gold;
            if (!connectDemo) PlaceThumb(thumb, home[p] + offset + new Vector2(0, -34), side, 1);
        }

        void PlaceThumb(Image thumb, Vector2 tip, float side, float length)
        {
            thumb.rectTransform.anchoredPosition = tip;
            thumb.rectTransform.localScale = new Vector3(side, length, 1);
        }

        void Btn(Part p, string key, bool down, Color flash)
        {
            var i = img[key];
            bool on = (active & p) != 0, isGold = (gold & p) != 0;
            i.rectTransform.localScale = Vector3.one * (down ? .88f : 1);
            if (down) i.color = Color.Lerp(Color.white, flash, .6f);
            else if (on) i.color = Color.Lerp(Color.white, accent, .5f + .2f * Mathf.Sin(Time.unscaledTime * 4.2f));
            else if (isGold) i.color = Ui.Gold;
        }

        void Trigger(Part p, Image body, Image fill, float v)
        {
            bool on = (active & p) != 0, isGold = (gold & p) != 0;
            fill.fillAmount = v;
            fill.color = (on ? accent : Ui.GlowC).A(.95f);
            if (on) body.color = Color.Lerp(Color.white, accent, .35f);
            else if (isGold) body.color = Ui.Gold;
        }

        void Arrows(float now)
        {
            var lh = (active & Part.LS) != 0 ? LeftHint() : Hint.None;
            var rh = (active & Part.RS) != 0 ? RightHint() : Hint.None;
            float bob = Mathf.Sin(now * 5) * 10;
            Color c = Color.Lerp(Color.white, accent, .25f);
            arrowL.gameObject.SetActive(lh != Hint.None && !connectDemo);
            if (lh == Hint.LeftUp)
            {
                arrowL.sprite = Ui.S("arrow_up"); arrowL.rectTransform.sizeDelta = new Vector2(160, 260);
                arrowL.rectTransform.anchoredPosition = home[Part.LS] + new Vector2(0, 190 + bob);
            }
            else if (lh == Hint.LeftLR)
            {
                arrowL.sprite = Ui.S("arrow_lr"); arrowL.rectTransform.sizeDelta = new Vector2(340, 150);
                arrowL.rectTransform.anchoredPosition = home[Part.LS] + new Vector2(Mathf.Sin(now * 3.5f) * 10, 150);
            }
            else if (lh == Hint.LeftAny)
            {
                arrowL.sprite = Ui.S("arrow_round"); arrowL.rectTransform.sizeDelta = new Vector2(300, 300);
                arrowL.rectTransform.anchoredPosition = home[Part.LS];
            }
            arrowL.rectTransform.localRotation = lh == Hint.LeftAny ? Quaternion.Euler(0, 0, now * 60) : Quaternion.identity;
            arrowL.rectTransform.localScale = Vector3.one * boost;
            arrowL.color = c;

            arrowR.gameObject.SetActive(rh != Hint.None && !connectDemo);
            arrowR.rectTransform.anchoredPosition = home[Part.RS];
            arrowR.rectTransform.localRotation = Quaternion.Euler(0, 0, -now * 60);
            arrowR.rectTransform.localScale = Vector3.one * boost;
            arrowR.color = c;
            arrowL.transform.SetAsLastSibling(); arrowR.transform.SetAsLastSibling();
        }

        void Insets(PadState s, float now, float dt)
        {
            bool r = insets && (active & Part.R2) != 0 && !connectDemo, l = insets && (active & Part.L2) != 0 && !connectDemo;
            UpdateInset(insetR, r, s.r2, now, dt, hint == Hint.R2Release);
            UpdateInset(insetL, l, s.l2, now, dt, false);
        }

        void UpdateInset(Inset n, bool on, float value, float now, float dt, bool release)
        {
            if (n.card.gameObject.activeSelf != on) { n.card.gameObject.SetActive(on); if (on) Ui.PopIn(n.card, 0, .35f); }
            if (!on) return;
            n.card.SetAsLastSibling();
            // the finger shows the press by itself until the child presses for real
            float demo = release ? 1 - Mathf.SmoothStep(0, 1, Mathf.PingPong(now * 1.3f, 1)) : Mathf.SmoothStep(0, 1, Mathf.PingPong(now * 1.3f, 1));
            float target = value > .05f || release ? (release ? Mathf.Max(value, demo * .3f) : value) : demo;
            n.press = Mathf.Lerp(n.press, target, 1 - Mathf.Exp(-dt * 20));
            n.trigger.localRotation = Quaternion.Euler(0, 0, -22 * n.press);
            n.trigImg.color = Color.Lerp(Color.white, accent, .55f + .35f * n.press);
            n.glow.color = accent.A(.5f + .4f * Mathf.Sin(now * 4.2f));
            n.arrow.localRotation = Quaternion.Euler(0, 0, release ? 0 : 180);
            n.arrow.anchoredPosition = new Vector2(-150, -70 + Mathf.Sin(now * 5) * 10 * (release ? 1 : -1));
            n.arrow.localScale = Vector3.one * boost;
            n.card.localScale = Vector3.one * Mathf.Lerp(n.card.localScale.x, Mathf.Min(1.25f, .85f + .15f * boost), 1 - Mathf.Exp(-dt * 8));
        }

        // ---------------------------------------------------------------- effects
        /// Local position of a part, for effects that start there.
        public Vector2 PartPos(Part p)
        {
            if (p == Part.LS) return img["pad_stick_l"].rectTransform.anchoredPosition;
            if (p == Part.RS) return img["pad_stick_r"].rectTransform.anchoredPosition;
            if ((p == Part.R2 || p == Part.L2) && (active & p) != 0) return (p == Part.R2 ? insetR : insetL).card.anchoredPosition;
            return home.TryGetValue(p, out var v) ? v : Vector2.zero;
        }

        public RectTransform Root => root;

        /// Sparkles burst out of a part: the reward for using the right one.
        public void Burst(Part p, Color? color = null, int count = 12)
        {
            foreach (Part one in System.Enum.GetValues(typeof(Part)))
            {
                if (one == Part.None || (p & one) == 0) continue;
                Vector2 at = PartPos(one);
                for (int i = 0; i < count; i++)
                {
                    float a = Random.value * Mathf.PI * 2;
                    var sp = new Spark { i = Ui.Img(root, "sparkle", color ?? Color.Lerp(Color.white, accent, Random.value * .6f), at, Vector2.one * Random.Range(40, 90)), v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(300, 700), life = 1, spin = Random.Range(-300, 300) };
                    sparks.Add(sp);
                }
            }
        }

        void Sparks(float dt)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.life -= dt * 1.4f;
                if (s.life <= 0) { Destroy(s.i.gameObject); sparks.RemoveAt(i); continue; }
                s.v *= Mathf.Exp(-dt * 3);
                var r = s.i.rectTransform;
                r.anchoredPosition += s.v * dt;
                r.localRotation = Quaternion.Euler(0, 0, r.localEulerAngles.z + s.spin * dt);
                r.localScale = Vector3.one * Mathf.Min(1, s.life * 2);
                s.i.color = s.i.color.A(Mathf.Min(1, s.life * 1.5f));
                r.SetAsLastSibling();
            }
        }
    }
}
