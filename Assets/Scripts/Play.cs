using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Alufei
{
    /// A stage's 3D world: builds itself, runs the play, says what the child needs to do now, and can play
    /// itself (the bot of the self-test, which proves every stage can be finished).
    public abstract class World : MonoBehaviour
    {
        public StageDef def;
        public Camera cam;
        /// The markers of the hand-composed stage scene; null while the composer is building that scene.
        public StageData data;
        public bool Prebuilt => data != null;
        public Need need;
        public int done;
        public bool complete;
        public bool collected;        // something was collected this frame
        public Vector3? head;         // where the little direction arrow floats, if any
        public Vector2 headDir;       // its direction on screen
        public Vector3? target;       // the thing to look for, shown by an arrow at the screen edge when off screen
        public bool crosshair;
        public Vector2 hintDir;       // the stick direction to show bigger after pushing the wrong way
        public string urgentSay;      // a line to say right now (once)
        public bool onTarget;
        public float difficulty => 1 - def.assist;

        public abstract void Build();
        public abstract void Tick(PadState p, float dt);
        public abstract PadState Bot(float dt);

        /// The child is doing what the step asks (resets the idle help).
        public virtual bool Satisfied(PadState p)
        {
            if (need.hint == Hint.R2Release) return p.r2 < Pad.TriggerOn;
            foreach (Part one in System.Enum.GetValues(typeof(Part)))
                if (one != Part.None && (need.parts & one) != 0 && Pad.Using(one, p)) return true;
            return false;
        }

        protected void Collect()
        {
            done++;
            collected = true;
            lastHit = Time.time;
        }

        protected float lastHit = -1;
        /// Seconds since the last target was hit (or since the stage began).
        protected float SinceHit { get { if (lastHit < 0) lastHit = Time.time; return Time.time - lastHit; } }

        /// For the self-test: null when every remaining target can be seen and reached from the player's camera,
        /// otherwise what is wrong.
        public virtual string CheckTargets() => null;

        protected Transform Root => transform;
    }

    /// The gameplay screen: world on the right (or full screen), mirror gamepad on the left, huge instruction,
    /// pause, speaker and a ring counter. Help grows when the child is stuck and fades when they succeed.
    public class PlayScreen : Scr
    {
        public StageDef def;
        public World world;
        GameObject worldGo;
        MirrorPad pad;
        Image panelGlow, panelEdge;
        Btn pauseBtn, speakBtn;
        Image panel, ring, instrCard, headArrow, edgeArrow, edgeGlow, crossImg;
        float edgeSince = -1, edgeCue;
        TextMeshProUGUI counter, instr;
        RectTransform hud;
        float idle, praiseAt = -10, endAt = -1, big, padSize;
        int level, helps;
        Need shown;
        readonly Dictionary<Part, float> burstAt = new Dictionary<Part, float>();
        PadState prevP;
        public bool Bot;

        public override void Build()
        {
            // the dark instructions panel on the left, with a soft glow of the track colour behind the gamepad
            panel = Ui.Img(r, "panel_dark", Color.white, Vector2.zero, Vector2.zero, true);
            panel.rectTransform.anchorMin = new Vector2(0, 0); panel.rectTransform.anchorMax = new Vector2(.5f, 1);
            panel.rectTransform.offsetMin = panel.rectTransform.offsetMax = Vector2.zero;
            panelGlow = Ui.Img(panel.transform, "glow", Stages.TrackColors[def.track].A(.22f), new Vector2(0, -170), new Vector2(1100, 800));
            panelEdge = Ui.Img(panel.transform, null, Stages.TrackColors[def.track].A(.6f), Vector2.zero, new Vector2(4, 0));
            panelEdge.rectTransform.anchorMin = new Vector2(1, 0); panelEdge.rectTransform.anchorMax = new Vector2(1, 1);
            panelEdge.rectTransform.offsetMin = new Vector2(-2, 0); panelEdge.rectTransform.offsetMax = new Vector2(2, 0);


            pad = MirrorPad.Make(r, Vector2.zero, .5f);
            pad.accent = Stages.TrackColors[def.track];
            hud = Ui.Fill(Ui.Node(r, "hud"));
            crossImg = Ui.Img(hud, "crosshair", Color.white, Vector2.zero, new Vector2(220, 220));
            crossImg.gameObject.SetActive(false);
            headArrow = Ui.Img(hud, "arrow_up", Stages.TrackColors[def.track], Vector2.zero, new Vector2(70, 110));
            edgeGlow = Ui.Glow(hud, Stages.TrackColors[def.track], Vector2.zero, 360);
            edgeArrow = Ui.Img(hud, "arrow_neon", Color.white, Vector2.zero, new Vector2(180, 240));
            var safe = Kit.Safe(r);
            safe.SetParent(hud, true);
            pauseBtn = Kit.Corner(safe, "ic_pause", 0, Pause, 120);
            pauseBtn.focusable = false;
            speakBtn = Kit.Corner(safe, "ic_speaker", 1, Voice.Repeat, 120);
            speakBtn.focusable = false;
            // the ring counter in the top right corner: a dark glass disc, a star at its side
            var rr = Ui.Node(safe, "ring", Vector2.zero, new Vector2(180, 180));
            rr.anchorMin = rr.anchorMax = new Vector2(1, 1);
            rr.anchoredPosition = new Vector2(-90, -90);
            Ui.Img(rr, "blob", Color.white.A(.5f), new Vector2(0, -8), new Vector2(230, 230));
            Ui.Img(rr, "disc", Ui.Hex("#1A2138").A(.82f), Vector2.zero, new Vector2(180, 180));
            Ui.Img(rr, "disc_shine", Color.white.A(.5f), Vector2.zero, new Vector2(180, 180));
            ring = Ui.Ring(rr, Vector2.zero, 172, Ui.Gold, Color.white.A(.18f));
            counter = Ui.Text(rr, "0/" + def.goal, 46, Color.white, new Vector2(8, 2), new Vector2(120, 64));
            Ui.Img(rr, "star_gold", Color.white, new Vector2(-62, 34), new Vector2(64, 64));
            instrCard = Ui.Card(hud, Vector2.zero, new Vector2(100, 100), Ui.Navy.A(.78f), 40);
            instr = Ui.Text(hud, "", 74, Ui.Cream, Vector2.zero, new Vector2(800, 200));
            layer.back = Pause;
            big = padSize = def.PadSize == 0 ? 1 : 0;
            StartCoroutine(LoadWorld());
            Sound.Music(new[] { "m_garden", "m_road", "m_fair" }[def.track]);
            shown = new Need(Part.None, Hint.None, "");
        }

        UnityEngine.SceneManagement.Scene stageScene;

        /// Loads the stage's hand-composed scene (baked lighting, light probes), then the moving parts of the world.
        System.Collections.IEnumerator LoadWorld()
        {
            string name = "W" + def.track + def.index;
            StageData data = null;
            if (Application.CanStreamedLevelBeLoaded(name))
            {
                var op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(name, UnityEngine.SceneManagement.LoadSceneMode.Additive);
                while (!op.isDone) yield return null;
                stageScene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(UnityEngine.SceneManagement.SceneManager.sceneCount - 1);
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(stageScene);
                LightProbes.Tetrahedralize();
                foreach (var go in stageScene.GetRootGameObjects()) if (go.TryGetComponent<StageData>(out var d)) data = d;
            }
            worldGo = new GameObject("World " + def.track + "-" + def.index);
            if (stageScene.IsValid()) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(worldGo, stageScene);
            var w = def.track == 0 ? worldGo.AddComponent<Garden>() : def.track == 1 ? (World)worldGo.AddComponent<Road>() : worldGo.AddComponent<Fair>();
            w.def = def;
            w.data = data;
            w.cam = Toy.WorldCamera(null);
            w.cam.transform.SetParent(worldGo.transform, false);
            w.Build();
            Tech.Dust(w.cam.transform, Color.Lerp(Stages.TrackColors[def.track], Color.white, .6f).A(.5f));
            if (data != null) for (int i = 0; i < data.glows.Count; i++) Fx3D.Glow(worldGo.transform, data.glows[i], data.glows[i].w, data.glowColors[i]);
            if (data == null)
            {
                // no composed scene (should not happen in a release build): light and batch the generated world
                Toy.Probe(worldGo.transform, w.cam.transform.position + Vector3.up * 2);
                var decor = worldGo.transform.Find("decor");
                if (decor != null) StaticBatchingUtility.Combine(decor.gameObject);
            }
            Quality.Apply();
            world = w;
            Layout(true);
        }

        public void Pause()
        {
            if (PauseCard.Open || endAt >= 0) return;
            App.I.Card<PauseCard>(c => c.play = this);
        }

        public void Restart() => App.I.Show<PlayScreen>(s => { s.def = def; s.Bot = Bot; });

        public override void Back() => Pause();

        void Update()
        {
            if (world == null) return;
            float dt = Time.deltaTime;
            var p = Bot ? world.Bot(dt) : Pad.Now;
            if (Bot) { Pad.Virtual = p; }
            if (Time.timeScale > 0 && endAt < 0)
            {
                world.collected = false;
                world.Tick(p, dt);
                Needs(p, dt);
                pad.hintDir = world.hintDir;
                if (world.hintDir != Vector2.zero) pad.boost = Mathf.Max(pad.boost, 1.75f);
                if (world.urgentSay != null) { Voice.Say(world.urgentSay); world.urgentSay = null; }
                if (world.collected)
                {
                    Ui.PopIn(counter.transform.parent, 0, .3f);
                    if (world.done % 3 == 0 && world.done < def.goal && Time.unscaledTime - praiseAt > 4)
                    { praiseAt = Time.unscaledTime; Voice.Say(Stages.Praise[Random.Range(0, Stages.Praise.Length)]); }
                }
                if (world.complete)
                {
                    endAt = Time.unscaledTime; Voice.Say(Stages.Praise[2]); Sound.Play("success");
                    // celebration only: fireworks and a small camera shake (never during play)
                    shakeBase = world.cam.transform.position;
                    var f = world.cam.transform;
                    for (int i = 0; i < 5; i++) Fx3D.Burst(f.position + f.forward * 9 + f.right * Random.Range(-5f, 5f) + f.up * Random.Range(1f, 4f), null, 70, 7, .22f);
                    Sound.Play("confetti");
                }
            }
            ring.fillAmount = Mathf.Lerp(ring.fillAmount, Mathf.Clamp01(world.done / (float)def.goal), 1 - Mathf.Exp(-Time.unscaledDeltaTime * 8));
            counter.text = Mathf.Min(world.done, def.goal) + "/" + def.goal;
            if (endAt >= 0 && Time.unscaledTime - endAt > 1.6f) Finish();
            Layout(false);
            Pointers(p);
            SpeedLines();
            prevP = p;
        }

        void Needs(PadState p, float dt)
        {
            var n = world.need;
            if (n.parts != shown.parts || n.hint != shown.hint || n.say != shown.say)
            {
                bool sayChanged = n.say != shown.say;
                shown = n;
                pad.active = n.parts; pad.hint = n.hint;
                Ui.Set(instr, n.say);
                if (sayChanged && n.say.Length > 0) Voice.Say(n.say);
                idle = 0; level = 0;
            }
            // correct input: the part bursts with sparkles at the moment it is used
            foreach (Part one in System.Enum.GetValues(typeof(Part)))
            {
                if (one == Part.None || (n.parts & one) == 0) continue;
                bool now = Pad.Using(one, p), before = Pad.Using(one, prevP);
                if (n.hint == Hint.R2Release && one == Part.R2) { now = !now; before = !before; }
                if (now && !before && (!burstAt.TryGetValue(one, out var t) || Time.unscaledTime - t > 1.2f))
                {
                    burstAt[one] = Time.unscaledTime;
                    pad.Burst(one);
                    Sound.Play("sparkle", .6f);
                }
            }
            // idle help: bigger hint and the voice again at 4 seconds, again at 10, never a punishment
            if (world.Satisfied(p)) { idle = 0; if (level > 0) level = 0; }
            else
            {
                idle += dt;
                if (level == 0 && idle > 4) { level = 1; helps++; Voice.Repeat(); }
                else if (level == 1 && idle > 10) { level = 2; helps++; Voice.Repeat(); }
            }
            float boost = level == 0 ? 1 : level == 1 ? 1.35f : 1.65f;
            pad.boost = Mathf.Lerp(pad.boost, boost, 1 - Mathf.Exp(-dt * 6));
        }

        void Layout(bool snap)
        {
            float W = App.I.Width, H = App.Height;
            float targetBig = def.PadSize == 0 || level >= 1 ? 1 : 0;
            float targetSize = def.PadSize == 2 ? 1 : 0;
            float k = snap ? 1 : 1 - Mathf.Exp(-Time.unscaledDeltaTime * 5);
            big = Mathf.Lerp(big, targetBig, k);
            padSize = Mathf.Lerp(padSize, targetSize, k);
            float split = big;
            // camera: right half when big, full screen otherwise
            world.cam.rect = new Rect(.5f * split, 0, 1 - .5f * split, 1);
            panel.color = Color.white.A(split);
            panelGlow.color = Stages.TrackColors[def.track].A(.22f * split);
            panelEdge.color = Stages.TrackColors[def.track].A(.6f * split);
            // speaker at the top of the dark panel's inner edge, pause at the top left of the game view (as in the
            // mockups); without the panel: pause in the corner, speaker beside it
            var pr = (RectTransform)pauseBtn.transform; var sr = (RectTransform)speakBtn.transform;
            pr.anchorMin = pr.anchorMax = new Vector2(.5f * split, 1);
            pr.anchoredPosition = new Vector2(60 + 30 * split, -60);
            sr.anchorMin = sr.anchorMax = new Vector2(.5f * split, 1);
            sr.anchoredPosition = new Vector2(Mathf.Lerp(200, -90, split), -60);
            panel.rectTransform.anchorMax = new Vector2(.5f * Mathf.Max(split, .001f), 1);
            // gamepad box
            Vector2 bigC = new Vector2(-W / 4, -150), bigS = new Vector2(W / 2 - 90, 720);
            float cornerW = Mathf.Lerp(W * .32f, W * .22f, padSize), cornerH = Mathf.Lerp(470, 330, padSize);
            Vector2 smallC = new Vector2(-W / 2 + W * .05f + cornerW / 2, -H / 2 + H * .05f + cornerH / 2 - 20), smallS = new Vector2(cornerW, cornerH);
            pad.Fit(Vector2.Lerp(smallC, bigC, split), Vector2.Lerp(smallS, bigS, split));
            // instruction: top of the left panel when split, a card at the top centre otherwise
            var ir = instr.rectTransform;
            Vector2 splitPos = new Vector2(-W / 4 + 40, 250), splitBox = new Vector2(W / 2 - 330, 210);
            Vector2 topPos = new Vector2(0, 232), topBox = new Vector2(W * .55f, 160);
            ir.anchoredPosition = Vector2.Lerp(topPos, splitPos, split);
            var box = Vector2.Lerp(topBox, splitBox, split);
            if ((ir.sizeDelta - box).sqrMagnitude > 4) ir.sizeDelta = box;
            instrCard.rectTransform.anchoredPosition = ir.anchoredPosition;
            instrCard.rectTransform.sizeDelta = box + new Vector2(60, 30);
            instrCard.color = Ui.Hex("#141A2E").A(.72f * (1 - split));
        }

        readonly List<(Image i, float ang, float t)> lines = new List<(Image, float, float)>();

        /// Streaks flying out from the middle of the view when the car goes fast.
        void SpeedLines()
        {
            if (!(world is Road road)) return;
            if (lines.Count == 0)
                for (int k = 0; k < 18; k++)
                {
                    var img = Ui.Img(hud, "streak", Color.white.A(0), Vector2.zero, new Vector2(260, 14));
                    img.transform.SetAsFirstSibling();
                    lines.Add((img, k * 20 + Random.Range(-8f, 8f), Random.value));
                }
            float a = Mathf.Clamp01((road.SpeedFrac - .45f) / .55f) * (Time.timeScale > 0 ? 1 : 0);
            var rect = world.cam.pixelRect;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hud, rect.center, null, out var center);
            float rad = Mathf.Min(rect.width, rect.height) / App.I.canvas.lossyScale.y * .5f;
            for (int k = 0; k < lines.Count; k++)
            {
                var (img, ang, t) = lines[k];
                t += Time.unscaledDeltaTime * (1.4f + road.SpeedFrac);
                if (t > 1) { t -= 1; ang = Random.Range(0f, 360f); }
                lines[k] = (img, ang, t);
                var dir = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
                img.rectTransform.anchoredPosition = center + dir * rad * (.62f + .45f * t);
                img.rectTransform.localRotation = Quaternion.Euler(0, 0, ang);
                img.color = Color.white.A(a * .55f * Mathf.Sin(t * Mathf.PI));
            }
        }

        Vector3 shakeBase;
        void LateUpdate()
        {
            if (world == null || endAt < 0) return;
            float t = Time.unscaledTime - endAt;
            if (t > .6f) { world.cam.transform.position = shakeBase; return; }
            float k = (1 - t / .6f) * .09f;
            world.cam.transform.position = shakeBase + new Vector3(Mathf.Sin(t * 61) * k, Mathf.Sin(t * 47 + 1) * k, 0);
        }

        void Pointers(PadState p)
        {
            var canvas = App.I.canvas;
            Vector2 ToCanvas(Vector3 screen)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(hud, screen, null, out var v);
                return v;
            }
            // crosshair in the middle of the world view
            crossImg.gameObject.SetActive(world.crosshair);
            if (world.crosshair)
            {
                crossImg.rectTransform.anchoredPosition = ToCanvas(world.cam.ViewportToScreenPoint(new Vector3(.5f, .5f, 0)));
                crossImg.color = world.onTarget ? Ui.Gold : Color.white;
                crossImg.rectTransform.localScale = Vector3.one * (world.onTarget ? 1.1f + .05f * Mathf.Sin(Time.unscaledTime * 10) : 1);
            }
            // the little arrow above the character follows the stick
            bool showHead = world.head.HasValue && world.headDir.sqrMagnitude > .01f;
            headArrow.gameObject.SetActive(showHead);
            if (showHead)
            {
                var sp = world.cam.WorldToScreenPoint(world.head.Value);
                headArrow.rectTransform.anchoredPosition = ToCanvas(sp);
                headArrow.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-world.headDir.x, world.headDir.y) * Mathf.Rad2Deg);
            }
            // an arrow at the edge of the view points to the next thing to find when it is off screen
            bool edge = false;
            if (world.target.HasValue)
            {
                var vp = world.cam.WorldToViewportPoint(world.target.Value);
                bool inside = vp.z > 0 && vp.x > .08f && vp.x < .92f && vp.y > .08f && vp.y < .92f;
                if (!inside)
                {
                    edge = true;
                    Vector2 d = new Vector2(vp.x - .5f, vp.y - .5f);
                    if (vp.z < 0) d = -d;
                    if (d.sqrMagnitude < 1e-4f) d = Vector2.right;
                    d.Normalize();
                    var rect = world.cam.pixelRect;
                    Vector2 center = rect.center;
                    float ex = rect.width * .42f, ey = rect.height * .38f;
                    float s = Mathf.Min(ex / Mathf.Max(.001f, Mathf.Abs(d.x)), ey / Mathf.Max(.001f, Mathf.Abs(d.y)));
                    edgeArrow.rectTransform.anchoredPosition = ToCanvas(center + d * s) + d * 10 * Mathf.Sin(Time.unscaledTime * 6);
                    edgeArrow.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-d.x, d.y) * Mathf.Rad2Deg);
                }
            }
            edgeArrow.gameObject.SetActive(edge);
            edgeGlow.gameObject.SetActive(edge);
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 6);
            var tc = Stages.TrackColors[def.track];
            edgeArrow.color = Color.Lerp(Color.Lerp(tc, Color.white, .35f), Color.white, pulse * .5f);
            if (edge)
            {
                edgeGlow.rectTransform.anchoredPosition = edgeArrow.rectTransform.anchoredPosition;
                edgeGlow.color = tc.A(.45f + .35f * pulse);
                edgeArrow.rectTransform.localScale = Vector3.one * (1 + .12f * pulse);
                // a soft chime when the arrow appears, and again every few seconds while it is needed
                if (edgeSince < 0) { edgeSince = Time.unscaledTime; edgeCue = Time.unscaledTime + .4f; }
                if (Time.unscaledTime >= edgeCue) { edgeCue = Time.unscaledTime + 4; Sound.Play("ding", .28f, 1.25f); }
            }
            else edgeSince = -1;
        }

        void Finish()
        {
            if (!enabled) return;
            enabled = false;
            int stars = helps <= 1 ? 3 : helps <= 4 ? 2 : 1;
            var prof = Save.Player;
            bool fresh = prof.stars[def.Id] == 0;
            prof.stars[def.Id] = Mathf.Max(prof.stars[def.Id], stars);
            Save.Write();
            if (Bot) { SelfTest.StageDone(def, stars); return; }
            App.I.Show<CompleteScreen>(c => { c.def = def; c.stars = stars; c.newSticker = fresh; });
        }

        void OnDestroy()
        {
            Sound.StopEngine();
            if (worldGo != null) Destroy(worldGo);
            if (stageScene.IsValid() && stageScene.isLoaded)
            {
                // only if this stage is still the active scene: a stage that follows (restart, next) may already be
                var main = UnityEngine.SceneManagement.SceneManager.GetSceneAt(0);
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene() == stageScene) UnityEngine.SceneManagement.SceneManager.SetActiveScene(main);
                UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(stageScene);
            }
            Pad.Virtual = null;
        }
    }
}
