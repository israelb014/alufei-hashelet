using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Alufei
{
    /// Builds the whole interface in code: rounded cards, huge right-to-left Hebrew text, rings, icons, buttons.
    /// Positions are canvas units (the canvas is always 1080 high) from the centre of the parent unless stated.
    public static class Ui
    {
        public static readonly Color Navy = Hex("#0F1631"), Navy2 = Hex("#1B2550"), Navy3 = Hex("#26326A"),
            Cream = Hex("#FFF6E8"), Ink = Hex("#232845"), Gold = Hex("#FFC93C"), White = Color.white,
            Green = Hex("#43C463"), Purple = Hex("#7C6CF0"), GlowC = Hex("#7FD3FF");
        public const float Radius = 56;   // the one corner radius of every card

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        public static Color A(this Color c, float a) { c.a = a; return c; }

        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        public static TMP_FontAsset Bold, Black;

        public static Sprite S(string name)
        {
            if (sprites.TryGetValue(name, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Art/" + name);
            if (tex == null) { Debug.LogError("Missing art " + name); tex = Texture2D.whiteTexture; }
            Vector4 border = name == "card" || name == "card_outline" || name == "card_shine" || name == "card_shadow" || name == "card_glass" ? new Vector4(64, 64, 64, 64) : Vector4.zero;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, border);
            s.name = name;
            sprites[name] = s;
            return s;
        }

        public static void LoadFonts()
        {
            if (Bold != null) return;
            Bold = MakeFont("Fonts/Rubik-Bold");
            Black = MakeFont("Fonts/Rubik-ExtraBold");
        }

        static TMP_FontAsset MakeFont(string path)
        {
            var f = Resources.Load<Font>(path);
            var fa = TMP_FontAsset.CreateFontAsset(f, 90, 10, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048);
            fa.name = path;
            fa.TryAddCharacters("אבגדהוזחטיכךלמםנןסעפףצץקרשת0123456789 !?.,:/-+'\"()%");
            return fa;
        }

        // ---------------------------------------------------------------- building blocks
        public static RectTransform Node(Transform parent, string name, Vector2 pos = default, Vector2 size = default)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(.5f, .5f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        /// Stretches to fill the parent, with an inset on each side.
        public static RectTransform Fill(RectTransform r, float inset = 0)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(inset, inset); r.offsetMax = new Vector2(-inset, -inset);
            return r;
        }

        public static RectTransform Anchor(RectTransform r, float ax, float ay, Vector2 pos)
        {
            r.anchorMin = r.anchorMax = new Vector2(ax, ay);
            r.pivot = new Vector2(.5f, .5f);
            r.anchoredPosition = pos;
            return r;
        }

        public static Image Img(Transform parent, string sprite, Color color, Vector2 pos, Vector2 size, bool raycast = false)
        {
            var r = Node(parent, sprite ?? "rect", pos, size);
            var i = r.gameObject.AddComponent<Image>();
            if (sprite != null) i.sprite = S(sprite);
            i.color = color;
            i.raycastTarget = raycast;
            if (sprite == "card" || sprite == "card_outline" || sprite == "card_shine" || sprite == "card_shadow" || sprite == "card_glass") { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 64f / Radius; }
            return i;
        }

        public static Image Card(Transform parent, Vector2 pos, Vector2 size, Color color, float radius = Radius)
        {
            var i = Img(parent, "card", color, pos, size);
            i.pixelsPerUnitMultiplier = 64f / radius;
            return i;
        }

        /// A card with a soft darker shadow under it, the look of every panel in the mockups.
        public static Image ShadowCard(Transform parent, Vector2 pos, Vector2 size, Color color, float radius = Radius)
        {
            // a soft blurred shadow under the card, the card, and a glossy sheen on its top half
            var sh = Img(parent, "card_shadow", Color.white, pos + new Vector2(0, -16), size + new Vector2(40, 40));
            sh.pixelsPerUnitMultiplier = 64f / (radius + 20);
            sh.name = "shadow";
            var card = Card(parent, pos, size, color, radius);
            var shine = Img(card.transform, "card_shine", Color.white.A(.9f), Vector2.zero, size);
            shine.pixelsPerUnitMultiplier = 64f / radius;
            shine.name = "shine";
            return card;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color, Vector2 pos, Vector2 box,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool black = true)
        {
            var r = Node(parent, "text", pos, box);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = black ? Black : Bold;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            // Kerning pairs are meant for right-to-left order; on our visually reversed text they glue letters together
            t.fontFeatures = new List<UnityEngine.TextCore.OTL_FeatureTag>();
            // light text gets a soft dark shadow, so it reads on the bright hall and on glowing worlds
            if (color.grayscale > .7f) t.fontSharedMaterial = ShadowMat(t.font);
            Set(t, text);
            return t;
        }

        /// Right-to-left text: wraps in reading order, turns each line into visual order, and shrinks to fit the box.
        public static void Set(TMP_Text t, string text)
        {
            if (t.GetComponent<RtlFit>() == null) t.gameObject.AddComponent<RtlFit>().max = t.fontSize;
            var fit = t.GetComponent<RtlFit>();
            fit.logical = text ?? "";
            fit.Apply();
        }

        static readonly Dictionary<TMP_FontAsset, Material> shadowMats = new Dictionary<TMP_FontAsset, Material>();
        public static Material ShadowMat(TMP_FontAsset f)
        {
            if (shadowMats.TryGetValue(f, out var m) && m != null) return m;
            m = new Material(f.material);   // the SDF shaders are always included with all their variants
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", new Color(.03f, .05f, .12f, .55f));
            m.SetFloat("_UnderlayOffsetX", .25f);
            m.SetFloat("_UnderlayOffsetY", -.45f);
            m.SetFloat("_UnderlayDilate", .25f);
            m.SetFloat("_UnderlaySoftness", .55f);
            shadowMats[f] = m;
            return m;
        }

        public static Image Icon(Transform parent, string name, Color color, Vector2 pos, float size) => Img(parent, name, color, pos, new Vector2(size, size));

        public static Image Glow(Transform parent, Color color, Vector2 pos, float size)
        {
            var g = Img(parent, "glow", color, pos, new Vector2(size, size));
            g.name = "glow";
            return g;
        }

        /// Radial progress ring: returns the fill image (fillAmount 0..1).
        /// A ring whose fill glides from empty to the value it is given.
        public static Image AnimatedRing(Transform parent, Vector2 pos, float size, Color color, Color back, float value, float delay = .2f)
        {
            var f = Ring(parent, pos, size, color, back);
            f.fillAmount = 0;
            f.gameObject.AddComponent<RingFill>().Set(value, delay);
            return f;
        }

        public static Image Ring(Transform parent, Vector2 pos, float size, Color color, Color back)
        {
            Img(parent, "ring", back, pos, new Vector2(size, size)).name = "ringBack";
            var f = Img(parent, "ring", color, pos, new Vector2(size, size));
            f.name = "ringFill";
            f.type = Image.Type.Filled;
            f.fillMethod = Image.FillMethod.Radial360;
            f.fillOrigin = (int)Image.Origin360.Top;
            f.fillClockwise = false;   // grows right to left
            return f;
        }

        /// The usual background: the bright white toy-tech hall (rendered in Blender), covering the screen, with soft
        /// dust motes drifting in its light.
        public static void Background(RectTransform parent, Vector2 glowPos = default, float glowSize = 1500)
        {
            var bg = Fill(Img(parent, null, Hex("#DCE6F5"), Vector2.zero, Vector2.zero, true).rectTransform);
            bg.name = "background";
            var hub = Img(bg, "hub", Hex("#D5DEEC"), Vector2.zero, Vector2.zero);
            var fit = hub.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 2560f / 1080f;
            hub.gameObject.AddComponent<HubDrift>();
            var motes = Fill(Node(parent, "motes"));
            motes.gameObject.AddComponent<Motes>();
        }

        /// A tinted glass card: a soft glow round it, the tinted glass, a bright rim and a sheen on top.
        public static Image GlassCard(Transform parent, Vector2 pos, Vector2 size, Color color, float radius = Radius, float glow = .45f)
        {
            if (glow > 0) { var g = Img(parent, "glow", color.A(glow), pos, size * 1.35f); g.name = "cardGlow"; }
            var sh = Img(parent, "card_shadow", Color.white.A(.6f), pos + new Vector2(0, -14), size + new Vector2(36, 36));
            sh.pixelsPerUnitMultiplier = 64f / (radius + 18);
            var card = Img(parent, "card_glass", Color.Lerp(color, Color.white, .18f).A(.82f), pos, size);
            card.pixelsPerUnitMultiplier = 64f / radius;
            var rim = Img(card.transform, "card_outline", Color.white.A(.75f), Vector2.zero, size);
            rim.pixelsPerUnitMultiplier = 64f / radius;
            var shine = Img(card.transform, "card_shine", Color.white.A(.95f), Vector2.zero, size);
            shine.pixelsPerUnitMultiplier = 64f / radius;
            return card;
        }

        public static Btn Button(Transform parent, string label, Color color, Vector2 pos, Vector2 size, Action tap, string icon = null, float textSize = 64)
        {
            var b = Btn.Make(parent, pos, size, tap);
            float rad = Mathf.Min(Radius, size.y / 2);
            Img(b.transform, "glow", color.A(.35f), new Vector2(0, -6), size * 1.3f).name = "glow";
            var sh = Card(b.transform, new Vector2(0, -10), size, Color.Lerp(color, Color.black, .35f), rad);
            var face = Card(b.transform, Vector2.zero, size, color, rad);
            face.name = "face";
            var shine = Img(face.transform, "card_shine", Color.white, Vector2.zero, size);
            shine.pixelsPerUnitMultiplier = 64f / rad;
            var rim = Img(face.transform, "card_outline", Color.white.A(.45f), Vector2.zero, size);
            rim.pixelsPerUnitMultiplier = 64f / rad;
            b.face = face.rectTransform;
            sh.transform.SetParent(b.transform, false);
            if (icon != null && label != null)
            {
                Icon(face.transform, icon, Color.white, new Vector2(size.x / 2 - size.y * .55f, 0), size.y * .5f);
                Text(face.transform, label, textSize, Color.white, new Vector2(-size.y * .2f, 4), new Vector2(size.x - size.y * 1.1f, size.y));
            }
            else if (icon != null) Icon(face.transform, icon, Color.white, Vector2.zero, size.y * .52f);
            else Text(face.transform, label, textSize, Color.white, new Vector2(0, 4), new Vector2(size.x - 40, size.y));
            return b;
        }

        /// A round icon button (pause, speaker, back).
        public static Btn RoundButton(Transform parent, string icon, Vector2 pos, float size, Action tap, Color? color = null)
        {
            var b = Btn.Make(parent, pos, new Vector2(size, size), tap);
            // a glossy blue-grey ball button, as in the mockups
            Img(b.transform, "blob", Color.white.A(.6f), new Vector2(0, -12), new Vector2(size * 1.25f, size * 1.25f));
            var face = Img(b.transform, "disc", color ?? Hex("#5E7499"), Vector2.zero, new Vector2(size, size));
            b.face = face.rectTransform;
            Img(face.transform, "disc_shine", Color.white, Vector2.zero, new Vector2(size, size));
            Icon(face.transform, icon, Color.white, Vector2.zero, size * .5f);
            return b;
        }

        // ---------------------------------------------------------------- animation
        public static Coroutine Tween(float seconds, Action<float> step, Action done = null, bool unscaled = true)
            => App.I.StartCoroutine(TweenRun(seconds, step, done, unscaled));

        static IEnumerator TweenRun(float seconds, Action<float> step, Action done, bool unscaled)
        {
            float t = 0;
            while (t < seconds)
            {
                step(t / seconds);
                yield return null;
                t += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            }
            step(1);
            done?.Invoke();
        }

        public static float EaseOut(float t) => 1 - (1 - t) * (1 - t) * (1 - t);
        public static float EaseInOut(float t) => t < .5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2;
        /// Overshoots a little and settles: for things that pop in.
        public static float Back(float t) { const float c = 1.70158f; float u = t - 1; return 1 + (c + 1) * u * u * u + c * u * u; }

        public static void PopIn(Transform t, float delay = 0, float seconds = .45f)
        {
            t.localScale = Vector3.zero;
            App.I.StartCoroutine(PopRun(t, delay, seconds));
        }

        static IEnumerator PopRun(Transform t, float delay, float seconds)
        {
            float w = 0;
            while (w < delay) { w += Time.unscaledDeltaTime; yield return null; }
            float x = 0;
            while (x < 1 && t != null)
            {
                x += Time.unscaledDeltaTime / seconds;
                t.localScale = Vector3.one * Mathf.Max(0, Back(Mathf.Min(1, x)));
                yield return null;
            }
            if (t != null) t.localScale = Vector3.one;
        }
    }

    /// The soft glow behind every screen breathes and drifts slowly.
    public class BgGlow : MonoBehaviour
    {
        public float drift;
        Vector2 home; Vector3 scale;
        void Start() { home = ((RectTransform)transform).anchoredPosition; scale = transform.localScale; }
        void Update()
        {
            float t = Time.unscaledTime;
            transform.localScale = scale * (1 + .06f * Mathf.Sin(t * .7f + drift * 2));
            ((RectTransform)transform).anchoredPosition = home + new Vector2(Mathf.Sin(t * .23f + drift * 3), Mathf.Cos(t * .19f + drift)) * (60 + drift * 220);
        }
    }

    /// Glides a ring's fill to its value with an eased curve.
    /// The hall behind the menus breathes very slightly, so it feels alive.
    public class HubDrift : MonoBehaviour
    {
        void Update()
        {
            float t = Time.unscaledTime;
            transform.localScale = Vector3.one * (1.04f + .012f * Mathf.Sin(t * .35f));
            ((RectTransform)transform).anchoredPosition = new Vector2(Mathf.Sin(t * .13f) * 14, Mathf.Cos(t * .11f) * 6);
        }
    }

    /// Soft specks of light drifting slowly upwards over a screen.
    public class Motes : MonoBehaviour
    {
        readonly List<(Image i, float speed, float phase)> dots = new List<(Image, float, float)>();
        void Start()
        {
            var size = ((RectTransform)transform).rect.size;
            for (int k = 0; k < 26; k++)
            {
                var img = Ui.Img(transform, "glow", Color.white.A(0), new Vector2(UnityEngine.Random.Range(-size.x / 2, size.x / 2), UnityEngine.Random.Range(-size.y / 2, size.y / 2)), Vector2.one * UnityEngine.Random.Range(10, 26));
                dots.Add((img, UnityEngine.Random.Range(14f, 40f), UnityEngine.Random.value * 6));
            }
        }
        void Update()
        {
            var size = ((RectTransform)transform).rect.size;
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            foreach (var (i, speed, phase) in dots)
            {
                var r = i.rectTransform;
                var p = r.anchoredPosition + new Vector2(Mathf.Sin(now * .5f + phase) * 8 * dt, speed * dt);
                if (p.y > size.y / 2 + 20) p = new Vector2(UnityEngine.Random.Range(-size.x / 2, size.x / 2), -size.y / 2 - 20);
                r.anchoredPosition = p;
                i.color = Ui.Hex("#CFE8FF").A(.35f + .3f * Mathf.Sin(now * 1.3f + phase));
            }
        }
    }

    public class RingFill : MonoBehaviour
    {
        float target, delay, from, t = -1;
        Image img;
        public void Set(float value, float wait) { img = GetComponent<Image>(); target = value; delay = wait; from = img.fillAmount; t = 0; }
        void Update()
        {
            if (t < 0) return;
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01((t - delay) / .9f);
            img.fillAmount = Mathf.Lerp(from, target, Ui.EaseOut(k));
            if (k >= 1) t = -1;
        }
    }

    /// Keeps a right-to-left text wrapped and fitted whenever its box changes.
    public class RtlFit : MonoBehaviour
    {
        public string logical = "";
        public float max;
        public float minScale = .6f;
        TMP_Text t;
        Vector2 lastSize;

        void OnRectTransformDimensionsChange() { if (isActiveAndEnabled) Apply(); }

        public void Apply()
        {
            t ??= GetComponent<TMP_Text>();
            var r = t.rectTransform.rect;
            lastSize = r.size;
            float w = r.width > 1 ? r.width : 10000, h = r.height > 1 ? r.height : 10000;
            for (float size = max; ; size *= .94f)
            {
                t.fontSize = size;
                var lines = Wrap(logical, w);
                string visual = string.Join("\n", lines.ConvertAll(Rtl.V));
                var pref = t.GetPreferredValues(visual, 100000, 100000);
                if ((pref.y <= h * 1.02f && pref.x <= w * 1.02f) || size < max * minScale)
                {
                    t.text = visual;
                    return;
                }
            }
        }

        List<string> Wrap(string s, float width)
        {
            var lines = new List<string>();
            foreach (var para in s.Split('\n'))
            {
                string cur = "";
                foreach (var word in para.Split(' '))
                {
                    string test = cur.Length == 0 ? word : cur + " " + word;
                    if (cur.Length > 0 && t.GetPreferredValues(Rtl.V(test), 100000, 100000).x > width) { lines.Add(cur); cur = word; }
                    else cur = test;
                }
                lines.Add(cur);
            }
            return lines;
        }
    }

    /// A layer of the interface that the controller can move around in: a screen or a card on top of it.
    public class Layer : MonoBehaviour
    {
        public static readonly List<Layer> Stack = new List<Layer>();
        public readonly List<Btn> buttons = new List<Btn>();
        public Action back;
        public Btn first;
        public Btn current;

        void OnEnable() { Stack.Remove(this); Stack.Add(this); }
        void OnDisable() => Stack.Remove(this);
        public static Layer Top => Stack.Count > 0 ? Stack[Stack.Count - 1] : null;
    }

    /// Something that can be tapped on the phone and chosen with the controller.
    public class Btn : MonoBehaviour, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Action tap;
        public RectTransform face;
        public bool focusable = true;
        public float pressed;
        Layer layer;
        bool down;

        public static Btn Make(Transform parent, Vector2 pos, Vector2 size, Action tap)
        {
            var r = Ui.Node(parent, "button", pos, size);
            var hit = r.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var b = r.gameObject.AddComponent<Btn>();
            b.tap = tap;
            return b;
        }

        void Start()
        {
            layer = GetComponentInParent<Layer>();
            if (layer != null && focusable && !layer.buttons.Contains(this)) layer.buttons.Add(this);
        }

        void OnDestroy() { if (layer != null) layer.buttons.Remove(this); }

        public void OnPointerDown(PointerEventData e) => down = true;
        public void OnPointerUp(PointerEventData e) => down = false;
        public void OnPointerExit(PointerEventData e) => down = false;

        public void OnPointerClick(PointerEventData e)
        {
            if (layer != null && Layer.Top != layer) return;
            if (layer != null) layer.current = this;
            Press();
        }

        public void Press()
        {
            pressed = 1;
            Sound.Play("click");
            tap?.Invoke();
        }

        void Update()
        {
            pressed = Mathf.Max(0, pressed - Time.unscaledDeltaTime * 4);
            bool focused = layer != null && layer.current == this && Focus.Visible;
            float target = 1 + (focused ? .04f + .015f * Mathf.Sin(Time.unscaledTime * 5) : 0);
            // squash on press: wider and flatter, then a springy return
            float sq = down ? .14f : .14f * Mathf.Sin(pressed * Mathf.PI) * (pressed > .5f ? 1 : -.4f);
            var want = new Vector3(target * (1 + sq * .6f), target * (1 - sq), 1);
            var t = face != null ? face : (RectTransform)transform;
            t.localScale = Vector3.Lerp(t.localScale, want, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 22));
        }
    }

    /// Moves a big glowing highlight between the buttons of the top layer with the left stick or d-pad;
    /// cross chooses, circle goes back.
    public class Focus : MonoBehaviour
    {
        public static Focus I;
        public static bool Visible => I != null && I.ring != null && I.ring.color.a > .05f;
        Image ring, ring2;
        Layer lastLayer;
        float shown;

        public static void Make(RectTransform overlay)
        {
            var go = Ui.Node(overlay, "focus");
            I = go.gameObject.AddComponent<Focus>();
            I.ring2 = Ui.Img(go, "card_outline", Ui.GlowC.A(0), Vector2.zero, Vector2.one * 100);
            I.ring = Ui.Img(go, "card_outline", Color.white.A(0), Vector2.zero, Vector2.one * 100);
        }

        void Update()
        {
            var layer = Layer.Top;
            if (layer == null || layer.buttons.Count == 0 || App.I.Busy) { Hide(); return; }
            layer.buttons.RemoveAll(b => b == null);
            if (layer != lastLayer) { lastLayer = layer; if (layer.current == null || !layer.buttons.Contains(layer.current)) layer.current = layer.first != null && layer.buttons.Contains(layer.first) ? layer.first : layer.buttons[0]; }
            if (layer.current == null || !layer.buttons.Contains(layer.current)) layer.current = layer.buttons[0];

            var move = Pad.MenuMove();
            if (move != Vector2Int.zero) { var n = Next(layer, layer.current, move); if (n != null && n != layer.current) { layer.current = n; Sound.Play("tick"); } shown = 1; }
            if (Pad.SouthDown) { shown = 1; layer.current.Press(); return; }
            if (Pad.EastDown && layer.back != null) { Sound.Play("click"); layer.back(); return; }
            if (Pad.Now.AnyButton || Pad.Now.ls.sqrMagnitude > .1f) shown = 1;
            if (!Pad.Connected) shown = 0;

            // the highlight follows the chosen button
            var target = (RectTransform)layer.current.transform;
            var r = (RectTransform)transform;
            Vector3[] c = new Vector3[4];
            target.GetWorldCorners(c);
            var parent = (RectTransform)r.parent;
            Vector2 a = parent.InverseTransformPoint(c[0]), b = parent.InverseTransformPoint(c[2]);
            Vector2 center = (a + b) / 2, size = (b - a) + new Vector2(36, 36);
            float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 16);
            r.anchoredPosition = Vector2.Lerp(r.anchoredPosition, center, k);
            ring.rectTransform.sizeDelta = Vector2.Lerp(ring.rectTransform.sizeDelta, size, k);
            ring2.rectTransform.sizeDelta = ring.rectTransform.sizeDelta + new Vector2(28, 28);
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 5);
            float alpha = Mathf.MoveTowards(ring.color.a, shown, Time.unscaledDeltaTime * 4);
            ring.color = Color.white.A(alpha);
            ring2.color = Ui.GlowC.A(alpha * (.35f + .35f * pulse));
            transform.SetAsLastSibling();
        }

        void Hide()
        {
            if (ring == null) return;
            ring.color = ring.color.A(0); ring2.color = ring2.color.A(0);
        }

        static Btn Next(Layer layer, Btn from, Vector2Int dir)
        {
            Vector2 p = Center(from);
            Vector2 d = new Vector2(dir.x, dir.y);
            Btn best = null; float bestScore = float.MaxValue;
            foreach (var b in layer.buttons)
            {
                if (b == from || !b.isActiveAndEnabled) continue;
                Vector2 v = Center(b) - p;
                float along = Vector2.Dot(v, d);
                if (along < 10) continue;
                float side = Mathf.Abs(v.x * d.y - v.y * d.x);
                float score = along + side * 2.2f;
                if (score < bestScore) { bestScore = score; best = b; }
            }
            return best;
        }

        static Vector2 Center(Btn b)
        {
            Vector3[] c = new Vector3[4];
            ((RectTransform)b.transform).GetWorldCorners(c);
            return (c[0] + c[2]) / 2;
        }
    }
}
