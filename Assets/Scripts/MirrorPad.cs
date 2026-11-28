using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Alufei
{
    /// The mirror gamepad: a glossy 3D DualSense-style controller held by cartoon hands, seen from the child's own
    /// eyes, rendered by its own camera with studio lights into the interface. It copies the real controller every
    /// frame: sticks tilt, buttons sink, triggers swing down. Parts the step needs glow in the track colour with a
    /// pulsing halo and a thumb or finger showing the motion; everything else is dimmed. When a trigger is needed the
    /// controller turns to show its top edge, where the index finger presses the glowing trigger.
    /// Positions on the interface side are "pad units": the old 2D drawing's pixels, origin at its centre, y up.
    public class MirrorPad : MonoBehaviour
    {
        public const float W = 1400, H = 960;
        public const int Layer = 6;
        const float U = 400;   // pad units per model unit
        /// The box the drawing needs, in pad units around its centre (hands may run off the bottom).
        public static readonly Rect Base = new Rect(-620, -560, 1240, 900);
        const float StickSep = 350, StickDrop = 65;   // as built by tools/make_pad3d.py
        /// The area the 3D camera renders, in pad units.
        static readonly Rect View = new Rect(-800, -760, 1600, 1520);

        public Part active;
        public Color accent = Ui.Green;
        public Hint hint;
        public float boost = 1;          // hint size, grows when the child is stuck
        public bool live = true;
        public bool dim = true;
        public Part gold;
        public bool thumbsUp, connectDemo, freePlay;
        public float lightbar;           // 0..1 blue flash of the light bars
        public bool insets = true;       // may turn to show the triggers
        public Vector2 hintDir;          // after a wrong push: the right stick direction, shown bigger

        RectTransform root;
        RawImage view;
        RenderTexture rt;
        Camera cam;
        Transform stage, frame, tiltT, model;
        Rect bounds;
        bool fitted;
        Vector2 fitCenter, fitSize;
        float tilt, tiltNow, yawFree, pitchFree, rtCheck, pressL, pressR;
        static int slots;
        static Light key, fill, rim;
        static Material plasticBase, skinBase;

        Vector3 mRight, mUp, mNormal, mOrigin;   // the controller's own axes in model space
        float unit = 1;
        readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
        readonly List<(Renderer r, Color baseColor, Part part, bool skin, bool light)> paint = new List<(Renderer, Color, Part, bool, bool)>();
        readonly Dictionary<Part, Image> halo = new Dictionary<Part, Image>();
        readonly Dictionary<Part, Image> stickRing = new Dictionary<Part, Image>();
        readonly Dictionary<Transform, (Vector3 pos, Quaternion rot, Vector3 scale)> rest = new Dictionary<Transform, (Vector3, Quaternion, Vector3)>();
        readonly Dictionary<Transform, Vector3> tipLocal = new Dictionary<Transform, Vector3>();
        readonly Dictionary<string, float> swingSign = new Dictionary<string, float>();
        Image arrowL, arrowR, arrowTrig;
        Part held;                       // parts pressed this frame
        readonly Dictionary<Part, float> popAt = new Dictionary<Part, float>();
        static readonly Part[] All = { Part.LS, Part.RS, Part.L2, Part.R2, Part.L1, Part.R1, Part.South, Part.East, Part.North, Part.West, Part.Dpad, Part.Options, Part.Create, Part.Home, Part.Touchpad };

        /// The colour a part lights up in when pressed: the face buttons in their own colours,
        /// sticks and triggers in the track colour, the small buttons in gold.
        Color PressColor(Part p) => p switch
        {
            Part.North => Ui.Hex("#22D36B"),
            Part.East => Ui.Hex("#FF3B4E"),
            Part.South => Ui.Hex("#2F86FF"),
            Part.West => Ui.Hex("#FF5FD2"),
            Part.LS or Part.RS or Part.L2 or Part.R2 => accent,
            _ => Ui.Hex("#FFC21A"),
        };

        /// Effects keep a minimum size on screen, so a press reads from the couch even on the small gamepad.
        float MinScreen(float padSize, float canvasMin) => Mathf.Max(1, canvasMin / Mathf.Max(1, padSize * Mathf.Abs(root.localScale.x)));
        MaterialPropertyBlock mpb;
        readonly List<Spark> sparks = new List<Spark>();

        class Spark { public Image i; public Vector2 v; public float life, spin; }

        public static MirrorPad Make(Transform parent, Vector2 pos, float scale)
        {
            var r = Ui.Node(parent, "mirrorPad", pos, new Vector2(W, H));
            var m = r.gameObject.AddComponent<MirrorPad>();
            m.root = r;
            r.localScale = Vector3.one * scale;
            m.Build();
            return m;
        }

        public void Fit(Vector2 center, Vector2 size)
        {
            fitCenter = center; fitSize = size;
            if (!fitted) { fitted = true; bounds = Base; }
            Apply();
        }

        void Apply()
        {
            float s = Mathf.Min(fitSize.x / bounds.width, fitSize.y / bounds.height);
            root.localScale = Vector3.one * s;
            root.anchoredPosition = fitCenter - bounds.center * s;
        }

        public float Scale => root.localScale.x;
        public RectTransform Root => root;

        // ---------------------------------------------------------------- building
        void Build()
        {
            mpb = new MaterialPropertyBlock();
            // halos sit behind the rendered controller and glow round it
            foreach (Part p in new[] { Part.LS, Part.RS, Part.L2, Part.R2, Part.L1, Part.R1, Part.South, Part.East, Part.North, Part.West, Part.Dpad, Part.Options, Part.Create, Part.Home, Part.Touchpad })
            {
                float size = p == Part.LS || p == Part.RS ? 420 : p == Part.Touchpad ? 620 : p == Part.L2 || p == Part.R2 ? 480 : p == Part.Dpad ? 400 : 250;
                var g = Ui.Glow(root, accent, Vector2.zero, size);
                g.color = Color.clear;
                halo[p] = g;
            }
            view = Ui.Node(root, "view", View.center, View.size).gameObject.AddComponent<RawImage>();
            // a crisp glowing ring in the track colour round an active stick, drawn over the controller
            foreach (Part p in new[] { Part.LS, Part.RS }) { var ring = Ui.Img(root, "halo_ring", Color.clear, Vector2.zero, new Vector2(230, 230)); stickRing[p] = ring; }
            view.raycastTarget = false;

            Lights();
            int slot = slots++;
            stage = new GameObject("PadStage" + slot).transform;
            // always in the main scene: a stage scene that unloads must never take the gamepad with it
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(stage.gameObject, UnityEngine.SceneManagement.SceneManager.GetSceneAt(0));
            stage.position = new Vector3(4000 + (slot % 16) * 40, 2000 + (slot / 16) * 40, 0);
            frame = new GameObject("frame").transform;
            frame.SetParent(stage, false);
            tiltT = new GameObject("tilt").transform;
            tiltT.SetParent(frame, false);
            model = Instantiate(Resources.Load<GameObject>("Models/pad3d"), tiltT).transform;
            model.name = "pad3d";
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = Layer;
                if (!parts.ContainsKey(t.name)) parts[t.name] = t;
            }
            Measure();
            Materials();
            foreach (var k in new[] { "StickL", "StickR", "TriggerL", "TriggerR", "BtnTriangle", "BtnCircle", "BtnCross", "BtnSquare", "BtnCreate", "BtnOptions", "BtnHome", "BumperL", "BumperR", "Dpad", "ThumbL", "ThumbR", "IndexL", "IndexR", "Touchpad" })
                if (parts.TryGetValue(k, out var t)) rest[t] = (t.localPosition, t.localRotation, t.localScale);
            Show("ThumbsUp", false);

            var camGo = new GameObject("PadCamera");
            camGo.transform.SetParent(stage, false);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.cullingMask = 1 << Layer;
            cam.fieldOfView = 24;   // a little perspective: the handles come towards the child, as in the mockups
            cam.nearClipPlane = 1; cam.farClipPlane = 40;
            cam.depth = -5;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = true;
            PlaceCamera();
            Resize(true);

            arrowL = Ui.Img(root, "arrow_up", Color.white, Vector2.zero, new Vector2(180, 270));
            arrowR = Ui.Img(root, "arrow_round", Color.white, Vector2.zero, new Vector2(300, 300));
            arrowTrig = Ui.Img(root, "arrow_up", Color.white, Vector2.zero, new Vector2(130, 195));
        }

        static void Lights()
        {
            if (key != null) return;
            Light Make(string name, Color c, float intensity, Vector3 euler, bool shadows)
            {
                var go = new GameObject(name);
                DontDestroyOnLoad(go);
                var l = go.AddComponent<Light>();
                l.type = LightType.Directional;
                l.color = c; l.intensity = intensity;
                l.cullingMask = 1 << Layer;
                l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
                l.shadowStrength = .4f;
                go.transform.rotation = Quaternion.Euler(euler);
                return l;
            }
            // soft studio lighting: warm key from the upper left, cool fill, a rim from behind for the plastic edges
            key = Make("PadKey", new Color(1f, .97f, .92f), 1.3f, new Vector3(50, 30, 0), true);
            fill = Make("PadFill", new Color(.75f, .85f, 1f), .45f, new Vector3(20, -140, 0), false);
            rim = Make("PadRim", Color.white, .45f, new Vector3(-35, 0, 0), false);
        }

        /// Finds the controller's own axes from its parts, whatever axis conversion the FBX went through.
        void Measure()
        {
            Vector3 L(string n) => model.InverseTransformPoint(parts[n].position);
            var sl = L("StickL"); var sr = L("StickR");
            var tri = L("BtnTriangle"); var cross = L("BtnCross");
            mRight = (sr - sl).normalized;
            mUp = (tri - cross).normalized;
            mUp = (mUp - Vector3.Dot(mUp, mRight) * mRight).normalized;
            // viewed from above with right to the right and up up, the top face points at the viewer (Unity is left-handed)
            mNormal = -Vector3.Cross(mRight, mUp).normalized;
            unit = (sr - sl).magnitude / (StickSep / U);
            mOrigin = (sl + sr) / 2 + mUp * (StickDrop / U) * unit;   // the sticks sit below the drawing's centre
            var rot = Quaternion.Inverse(Quaternion.LookRotation(-mNormal, mUp));
            model.localRotation = rot;
            model.localScale = Vector3.one / unit;
            model.localPosition = -(rot * (mOrigin / unit));
        }

        void Materials()
        {
            plasticBase ??= Resources.Load<Material>("Materials/PadPlastic");
            skinBase ??= Resources.Load<Material>("Materials/PadSkin");
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                bool skin = n.StartsWith("Palm") || n.StartsWith("Wrist") || n.StartsWith("Finger") || n.StartsWith("ThumbMesh") || n.StartsWith("IndexMesh") || n.StartsWith("Fist") || n.StartsWith("Knuckle") || n == "ThumbUp";
                bool nail = n.Contains("Nail");
                bool light = n.StartsWith("Lightbar");
                Color c;
                if (skin) c = Ui.Hex("#F4BE9C");
                else if (nail) c = Ui.Hex("#FAD2BC");
                else if (light) c = Ui.Hex("#5B8CFF");
                else if (n.StartsWith("Sym")) c = Ui.Hex("#DCE2EC");
                else if (n.StartsWith("PanelLight")) c = Ui.Hex("#7FD3FF");
                else if (n.StartsWith("Panel") || n.StartsWith("Cap") || n.StartsWith("TriggerCap")) c = Ui.Hex("#1E222C");
                // the face buttons and the d-pad are dark, as in the mockups; their symbols stay light
                else if ((n.StartsWith("BtnCap") && n != "BtnCapCreate" && n != "BtnCapOptions" && n != "BtnCapHome") || n.StartsWith("DpadKey")) c = Ui.Hex("#2C303B");
                else if (n.StartsWith("Well") || n.StartsWith("Shaft") || n.StartsWith("Ridge") || n == "BtnCapHome") c = Ui.Hex("#2E3340");
                else c = Ui.Hex("#F2F4F8");
                r.sharedMaterial = skin || nail ? skinBase : plasticBase;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                paint.Add((r, c, PartOf(r.transform), skin || nail, light));
            }
        }

        Part PartOf(Transform t)
        {
            for (; t != null && t != model; t = t.parent)
            {
                switch (t.name)
                {
                    case "StickL": return Part.LS;
                    case "StickR": return Part.RS;
                    case "TriggerL": return Part.L2;
                    case "TriggerR": return Part.R2;
                    case "BumperL": return Part.L1;
                    case "BumperR": return Part.R1;
                    case "BtnTriangle": return Part.North;
                    case "BtnCircle": return Part.East;
                    case "BtnCross": return Part.South;
                    case "BtnSquare": return Part.West;
                    case "BtnCreate": return Part.Create;
                    case "BtnOptions": return Part.Options;
                    case "BtnHome": return Part.Home;
                    case "Dpad": return Part.Dpad;
                    case "Touchpad": return Part.Touchpad;
                }
            }
            return Part.None;
        }

        /// Frame space: x right, y up, z away from the camera; 1 unit = 1 model unit = 400 pad units.
        Vector3 F(Vector2 pad) => frame.TransformPoint(new Vector3(pad.x / U, pad.y / U, 0));

        Vector3 NormalW => model.TransformDirection(mNormal).normalized;
        Vector3 UpW => model.TransformDirection(mUp).normalized;
        Vector3 RightW => model.TransformDirection(mRight).normalized;

        void PlaceCamera()
        {
            float half = View.height / 2 / U;
            float d = half / Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
            cam.transform.position = F(View.center) - frame.forward * d;
            cam.transform.rotation = Quaternion.LookRotation(frame.forward, frame.up);
            cam.aspect = View.width / View.height;
        }

        void Resize(bool force)
        {
            float px = View.width * Mathf.Abs(root.lossyScale.x);
            int w = Mathf.Clamp(Mathf.RoundToInt(px / 64f) * 64, 128, 1536);
            int h = Mathf.Max(64, Mathf.RoundToInt(w * View.height / View.width));
            if (!force && rt != null && Mathf.Abs(rt.width - w) < rt.width * .25f) return;
            if (rt != null) { cam.targetTexture = null; rt.Release(); Destroy(rt); }
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = Quality.High ? 4 : 2, name = "MirrorPad" };
            rt.Create();
            cam.targetTexture = rt;
            cam.aspect = View.width / View.height;
            view.texture = rt;
        }

        // ---------------------------------------------------------------- per frame
        void Update()
        {
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            if (fitted)
            {
                float k = 1 - Mathf.Exp(-dt * 6);
                bounds = Rect.MinMaxRect(Mathf.Lerp(bounds.xMin, Base.xMin, k), Mathf.Lerp(bounds.yMin, Base.yMin, k), Mathf.Lerp(bounds.xMax, Base.xMax, k), Mathf.Lerp(bounds.yMax, Base.yMax, k));
                Apply();
            }
            if (now > rtCheck) { rtCheck = now + .5f; Resize(false); }
            var s = live ? Pad.Now : new PadState();
            float pulse = .5f + .5f * Mathf.Sin(now * 4.2f);

            // the whole controller: tilted a little as if held, turned to show the triggers when they are needed
            bool trig = insets && (active & (Part.L2 | Part.R2)) != 0 && !connectDemo;
            bool stick = (active & (Part.LS | Part.RS)) != 0;
            tilt = trig ? (stick ? 36 : 62) : 0;
            tiltNow = Mathf.Lerp(tiltNow, tilt, 1 - Mathf.Exp(-dt * 4));
            if (freePlay && live && s.rs.sqrMagnitude > .04f && !s.AnyButton && s.ls.sqrMagnitude < .01f && s.l2 < .1f && s.r2 < .1f)
            {
                yawFree = Mathf.Clamp(yawFree + s.rs.x * 60 * dt, -35, 35);
                pitchFree = Mathf.Clamp(pitchFree - s.rs.y * 50 * dt, -45, 30);
            }
            else { yawFree = Mathf.Lerp(yawFree, 0, dt * 1.5f); pitchFree = Mathf.Lerp(pitchFree, 0, dt * 1.5f); }
            float breathe = Mathf.Sin(now * 1.3f);
            // positive pitch tips the top edge away; negative brings it towards the camera to show the triggers
            tiltT.localRotation = Quaternion.AngleAxis(yawFree + breathe * .8f, Vector3.up) * Quaternion.AngleAxis(26 - tiltNow + pitchFree + breathe, Vector3.right);

            // a press: sparkles, a pop, a soft sound; holding keeps the part lit in its colour
            var was = held;
            held = Part.None;
            foreach (var part in All) if (Pad.Using(part, s)) held |= part;
            if (live)
                foreach (var part in All)
                    if ((held & part) != 0 && (was & part) == 0)
                    {
                        popAt[part] = now;
                        Burst(part, PressColor(part), 16);
                        if (!freePlay) Sound.Play("press", .35f);
                    }

            Sticks(s, now);
            Buttons(s);
            Triggers(s, now);
            Pops(now);
            Thumbs(now);
            Paint(s, pulse);
            Halos(s, pulse, dt);
            Rings(pulse, dt);
            Arrows(now);
            Sparks(dt);
        }

        void Sticks(PadState s, float now)
        {
            // one to one: exactly what the real sticks report, same direction, same amount, no smoothing;
            // the hints are the arrows and the glow, never a stick that moves by itself
            Vector2 lv = s.lsRaw, rv = s.rsRaw;
            if (connectDemo) lv = rv = Vector2.zero;
            Tilt("StickL", lv, 24, s.l3);
            Tilt("StickR", rv, 24, s.r3);
            Tilt("Dpad", s.dpad, 7, false);
        }

        /// Tilts a part round its pivot so its top leans towards the stick direction.
        void Tilt(string name, Vector2 v, float degrees, bool click)
        {
            if (!parts.TryGetValue(name, out var t) || !rest.TryGetValue(t, out var r)) return;
            var lean = RightW * v.x + UpW * v.y;
            float amount = Mathf.Clamp01(v.magnitude) * degrees;
            var axis = Vector3.Cross(NormalW, lean);
            var worldRest = t.parent.rotation * r.rot;
            t.rotation = axis.sqrMagnitude > 1e-6f ? Quaternion.AngleAxis(amount, axis.normalized) * worldRest : worldRest;
            t.position = t.parent.TransformPoint(r.pos) - NormalW * (click ? .03f : 0);
        }

        void Press(string name, bool down, float depth = .028f)
        {
            if (!parts.TryGetValue(name, out var t) || !rest.TryGetValue(t, out var r)) return;
            t.position = t.parent.TransformPoint(r.pos) - NormalW * (down ? depth : 0);
        }

        void Buttons(PadState s)
        {
            Press("BtnTriangle", s.north); Press("BtnCircle", s.east); Press("BtnCross", s.south); Press("BtnSquare", s.west);
            bool demo = connectDemo && Mathf.Repeat(Time.unscaledTime, 1.6f) < 1.1f;
            Press("BtnCreate", s.create || demo, .02f); Press("BtnOptions", s.options, .02f); Press("BtnHome", s.home || demo, .02f);
            Press("Touchpad", s.touchpad, .015f);
            Press("BumperL", s.l1, .03f); Press("BumperR", s.r1, .03f);
        }

        void Triggers(PadState s, float now)
        {
            // the triggers move exactly as far as the real ones are pressed, every frame
            pressR = Mathf.Clamp01(s.r2); pressL = Mathf.Clamp01(s.l2);
            Swing("TriggerR", "IndexR", pressR);
            Swing("TriggerL", "IndexL", pressL);
        }

        /// Swings a trigger round its hinge so the paddle moves back into the body; the index finger goes with it.
        void Swing(string trig, string finger, float v)
        {
            if (!parts.TryGetValue(trig, out var t) || !rest.TryGetValue(t, out var r)) return;
            var worldRest = t.parent.rotation * r.rot;
            var cap = t.GetComponentInChildren<Renderer>();
            if (!swingSign.TryGetValue(trig, out float sign))
            {
                t.rotation = worldRest;
                var before = cap.bounds.center;
                t.rotation = Quaternion.AngleAxis(20, RightW) * worldRest;
                sign = Vector3.Dot(cap.bounds.center - before, -UpW) > 0 ? 1 : -1;
                swingSign[trig] = sign;
            }
            t.rotation = Quaternion.AngleAxis(sign * 26 * v, RightW) * worldRest;
            if (parts.TryGetValue(finger, out var f) && rest.TryGetValue(f, out var fr))
            {
                var fRest = f.parent.rotation * fr.rot;
                f.rotation = Quaternion.AngleAxis(sign * 18 * v, RightW) * fRest;
            }
        }

        /// The fingertip in world space when the finger is at its rest rotation.
        Vector3 TipOf(Transform f, Quaternion restWorld)
        {
            if (!tipLocal.TryGetValue(f, out var lt))
            {
                var r = f.GetComponentsInChildren<Renderer>(true)[0];
                var b = r.bounds;
                var far = f.position + (b.center - f.position) * 2;   // the mesh runs from the pivot to the tip
                lt = Quaternion.Inverse(f.rotation) * (far - f.position);
                tipLocal[f] = lt;
            }
            return f.position + restWorld * lt;
        }

        void Thumbs(float now)
        {
            Aim("ThumbL", connectDemo ? Surface("BtnCapCreate", .03f, 0) : Surface("CapL", .06f, .06f));
            Aim("ThumbR", connectDemo ? Surface("BtnCapHome", .03f, 0) : Surface("CapR", .06f, .06f));
            bool up = thumbsUp;
            Show("ThumbsUp", up);
            Show("ThumbR", !up);
            Show("PalmR", !up);
            // the index fingers rest on the triggers: seen only while the controller turns to show its top edge
            bool trigView = tiltNow > 18;
            Show("IndexL", trigView); Show("IndexR", trigView && !up);
        }

        /// A point on top of a part: lifted along the face normal and moved a little towards the hands.
        Vector3 Surface(string name, float lift, float down)
        {
            if (!parts.TryGetValue(name, out var t)) return Vector3.zero;
            var r = t.GetComponent<Renderer>();
            var c = r != null ? r.bounds.center : t.position;
            return c + NormalW * lift - UpW * down;
        }

        /// Points a thumb at a target: its pivot stays in the palm, its tip lands on the target.
        void Aim(string name, Vector3 target)
        {
            if (!parts.TryGetValue(name, out var t) || !rest.TryGetValue(t, out var r) || !t.gameObject.activeSelf) return;
            var restWorld = t.parent.rotation * r.rot;
            t.rotation = restWorld;
            t.localScale = r.scale;
            var tip = TipOf(t, restWorld);
            var from = tip - t.position; var to = target - t.position;
            t.rotation = Quaternion.FromToRotation(from, to) * restWorld;
            float stretch = Mathf.Clamp(to.magnitude / Mathf.Max(.001f, from.magnitude), .8f, 1.6f);
            var axisLocal = Quaternion.Inverse(restWorld) * from.normalized;
            var sc = r.scale;
            t.localScale = new Vector3(sc.x * Mathf.Lerp(1, stretch, Mathf.Abs(axisLocal.x)), sc.y * Mathf.Lerp(1, stretch, Mathf.Abs(axisLocal.y)), sc.z * Mathf.Lerp(1, stretch, Mathf.Abs(axisLocal.z)));
        }

        /// A quick scale pop on the part that was just pressed, on top of its physical movement.
        void Pops(float now)
        {
            foreach (var part in All)
            {
                string n = part switch
                {
                    Part.LS => "StickL", Part.RS => "StickR", Part.L2 => "TriggerL", Part.R2 => "TriggerR", Part.L1 => "BumperL", Part.R1 => "BumperR",
                    Part.North => "BtnTriangle", Part.East => "BtnCircle", Part.South => "BtnCross", Part.West => "BtnSquare",
                    Part.Dpad => "Dpad", Part.Options => "BtnOptions", Part.Create => "BtnCreate", Part.Home => "BtnHome", Part.Touchpad => "Touchpad", _ => null
                };
                if (n == null || !parts.TryGetValue(n, out var t) || !rest.TryGetValue(t, out var r)) continue;
                float k = popAt.TryGetValue(part, out var at) ? Mathf.Clamp01((now - at) / .28f) : 1;
                float pop = k < 1 ? Mathf.Sin(k * Mathf.PI) * .32f : 0;
                t.localScale = r.scale * (1 + pop);
            }
        }

        void Show(string name, bool on)
        {
            if (parts.TryGetValue(name, out var t) && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }

        void Paint(PadState s, float pulse)
        {
            bool anyActive = active != Part.None && dim;
            foreach (var (r, baseColor, part, skin, light) in paint)
            {
                if (!r.gameObject.activeInHierarchy) continue;
                Color c = baseColor, e = Color.black;
                bool on = part != Part.None && (active & part) != 0;
                bool isGold = part != Part.None && (gold & part) != 0;
                bool used = part != Part.None && Pad.Using(part, s);
                if (light) { e = Color.Lerp(Ui.Hex("#2E5BFF") * .6f, Ui.Hex("#5B9BFF") * 2.4f, lightbar); c = Color.Lerp(c, Color.white, lightbar * .5f); }
                else if (skin) { }
                else if (isGold) { c = Color.Lerp(c, Ui.Gold, .7f); e = Ui.Gold * (.35f + .3f * pulse); }
                else if (on) { c = Color.Lerp(c, accent, .55f); e = accent * (.25f + .45f * pulse) * (.8f + .2f * boost); }
                else if (used) { var pc = PressColor(part); c = Color.Lerp(c, pc, .85f); e = pc * 1.6f; }
                else if (anyActive) c *= new Color(.88f, .89f, .92f, 1);   // dimmed, but still glossy white plastic
                if (used && on) { var pc = PressColor(part); c = Color.Lerp(c, pc, .85f); e = pc * 1.8f; }
                mpb.Clear();
                mpb.SetColor("_BaseColor", c);
                mpb.SetColor("_EmissionColor", e);
                r.SetPropertyBlock(mpb);
            }
        }

        void Halos(PadState s, float pulse, float dt)
        {
            foreach (var kv in halo)
            {
                bool isGold = (gold & kv.Key) != 0;
                bool on = (active & kv.Key) != 0 || isGold;
                bool pressed = (held & kv.Key) != 0;
                Color c = isGold ? Ui.Gold : accent;
                float a = on ? .5f + .45f * pulse : 0;
                float size = 1 + (on ? .08f * pulse * boost : 0);
                if (pressed)
                {
                    // a big pulsing halo in the part's own colour, instantly on
                    float fast = .5f + .5f * Mathf.Sin(Time.unscaledTime * 12);
                    c = PressColor(kv.Key); a = .85f + .15f * fast; size = 1.35f + .2f * fast;
                    kv.Value.color = c.A(a);
                }
                else kv.Value.color = Color.Lerp(kv.Value.color, c.A(a), 1 - Mathf.Exp(-dt * 12));
                if (kv.Value.color.a > .01f) kv.Value.rectTransform.anchoredPosition = PartPos(kv.Key);
                kv.Value.rectTransform.localScale = Vector3.one * size * MinScreen(kv.Value.rectTransform.sizeDelta.x, 170);
            }
        }

        void Rings(float pulse, float dt)
        {
            foreach (var kv in stickRing)
            {
                bool on = ((active & kv.Key) != 0 || (gold & kv.Key) != 0) && insets;
                bool pressed = (held & kv.Key) != 0 && insets;
                Color c = pressed ? PressColor(kv.Key) : (gold & kv.Key) != 0 ? Ui.Gold : accent;
                kv.Value.color = Color.Lerp(kv.Value.color, on || pressed ? Color.Lerp(c, Color.white, .25f).A(.75f + .25f * pulse) : Color.clear, 1 - Mathf.Exp(-dt * 12));
                if (kv.Value.color.a > .01f) kv.Value.rectTransform.anchoredPosition = PartPos(kv.Key);
                kv.Value.rectTransform.localScale = Vector3.one * (1 + .06f * pulse * boost) * MinScreen(230, 110);
                kv.Value.transform.SetAsLastSibling();
            }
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

        void Arrows(float now)
        {
            var lh = (active & Part.LS) != 0 ? LeftHint() : Hint.None;
            var rh = (active & Part.RS) != 0 ? RightHint() : Hint.None;
            float bob = Mathf.Sin(now * 5) * 10;
            Color c = Color.Lerp(Color.white, accent, .25f);
            var ls = Project(RestCap("StickL")); var rs = Project(RestCap("StickR"));
            arrowL.gameObject.SetActive(lh != Hint.None && !connectDemo);
            if (lh == Hint.LeftUp)
            {
                arrowL.sprite = Ui.S("arrow_up"); arrowL.rectTransform.sizeDelta = new Vector2(180, 270);
                arrowL.rectTransform.anchoredPosition = ls + new Vector2(0, 210 + bob);
            }
            else if (lh == Hint.LeftLR)
            {
                arrowL.sprite = Ui.S("arrow_lr"); arrowL.rectTransform.sizeDelta = new Vector2(380, 180);
                arrowL.rectTransform.anchoredPosition = ls + new Vector2(Mathf.Sin(now * 3.5f) * 10, 170);
            }
            else if (lh == Hint.LeftAny)
            {
                arrowL.sprite = Ui.S("arrow_round"); arrowL.rectTransform.sizeDelta = new Vector2(300, 300);
                arrowL.rectTransform.anchoredPosition = ls;
            }
            arrowL.rectTransform.localRotation = lh == Hint.LeftAny ? Quaternion.Euler(0, 0, now * 60) : Quaternion.identity;
            arrowL.rectTransform.localScale = Vector3.one * boost;
            arrowL.color = c;
            if (hintDir != Vector2.zero && !connectDemo)
            {
                arrowL.gameObject.SetActive(true);
                arrowL.sprite = Ui.S("arrow_up"); arrowL.rectTransform.sizeDelta = new Vector2(180, 270);
                var dn = hintDir.normalized;
                arrowL.rectTransform.anchoredPosition = ls + dn * (230 + bob * 1.5f);
                arrowL.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-dn.x, dn.y) * Mathf.Rad2Deg);
                arrowL.rectTransform.localScale = Vector3.one * 1.7f;
                arrowL.color = Color.Lerp(Ui.Gold, Color.white, .5f + .5f * Mathf.Sin(now * 8));
            }

            arrowR.gameObject.SetActive(rh != Hint.None && !connectDemo);
            arrowR.rectTransform.anchoredPosition = rs;
            arrowR.rectTransform.localRotation = Quaternion.Euler(0, 0, -now * 60);
            arrowR.rectTransform.localScale = Vector3.one * boost;
            arrowR.color = c;

            // a press arrow beside the glowing trigger (a release arrow when letting go is the step)
            bool trig = insets && (active & (Part.L2 | Part.R2)) != 0 && !connectDemo && tiltNow > 20;
            arrowTrig.gameObject.SetActive(trig);
            if (trig)
            {
                var p = (active & Part.R2) != 0 ? Part.R2 : Part.L2;
                bool release = hint == Hint.R2Release;
                arrowTrig.rectTransform.anchoredPosition = PartPos(p) + new Vector2(p == Part.R2 ? 200 : -200, (release ? 1 : -1) * Mathf.Sin(now * 5) * 12);
                arrowTrig.rectTransform.localRotation = Quaternion.Euler(0, 0, release ? 0 : 180);
                arrowTrig.rectTransform.localScale = Vector3.one * boost;
                arrowTrig.color = c;
            }
            arrowL.transform.SetAsLastSibling(); arrowR.transform.SetAsLastSibling(); arrowTrig.transform.SetAsLastSibling();
        }

        /// The top of a stick cap as if the stick stood upright (the arrows do not jump with the stick).
        Vector3 RestCap(string stick)
        {
            if (!parts.TryGetValue(stick, out var t) || !rest.TryGetValue(t, out var r)) return Vector3.zero;
            return t.parent.TransformPoint(r.pos) + NormalW * .32f;
        }

        // ---------------------------------------------------------------- positions on the interface
        /// A world point of the controller in pad units on the interface.
        Vector2 Project(Vector3 world)
        {
            var vp = cam.WorldToViewportPoint(world);
            return new Vector2(View.xMin + vp.x * View.width, View.yMin + vp.y * View.height);
        }

        /// Local position of a part, for effects that start there.
        public Vector2 PartPos(Part p)
        {
            if (cam == null) return Vector2.zero;
            string n = p switch
            {
                Part.LS => "CapL", Part.RS => "CapR", Part.L2 => "TriggerCapL", Part.R2 => "TriggerCapR", Part.L1 => "BumperCapL", Part.R1 => "BumperCapR",
                Part.North => "BtnCapTriangle", Part.East => "BtnCapCircle", Part.South => "BtnCapCross", Part.West => "BtnCapSquare",
                Part.Dpad => "Dpad", Part.Options => "BtnCapOptions", Part.Create => "BtnCapCreate", Part.Home => "BtnCapHome", Part.Touchpad => "Touchpad",
                _ => null
            };
            if (n == null || !parts.TryGetValue(n, out var t)) return Vector2.zero;
            var r = t.GetComponent<Renderer>();
            return Project(r != null ? r.bounds.center : t.position);
        }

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
                    float big = MinScreen(70, 34);
                    var sp = new Spark { i = Ui.Img(root, "sparkle", color ?? Color.Lerp(Color.white, accent, Random.value * .6f), at, Vector2.one * Random.Range(40, 90) * big), v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(300, 700) * Mathf.Sqrt(big), life = 1, spin = Random.Range(-300, 300) };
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
                s.i.transform.SetAsLastSibling();
                s.i.color = s.i.color.A(Mathf.Min(1, s.life * 1.5f));
                r.SetAsLastSibling();
            }
        }

        void OnDestroy()
        {
            if (cam != null) cam.targetTexture = null;
            if (rt != null) { rt.Release(); Destroy(rt); }
            if (stage != null) Destroy(stage.gameObject);
        }
    }
}
