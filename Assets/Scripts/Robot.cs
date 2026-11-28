using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Alufei
{
    /// The game's own robot hero (built by tools/make_robot.py), animated in code: a gentle idle bob, walking and
    /// running with swinging arms and legs, waving, a celebration jump, squash and stretch, and visor eyes that blink,
    /// smile shut when happy and grow when excited.
    public class Robot : MonoBehaviour
    {
        public enum Eyes { Normal, Happy, Excited }
        public enum Act { None, Wave, Celebrate, Peek }

        Transform body, head, armL, armR, legL, legR, eyeL, eyeR, antenna;
        readonly List<GameObject> openEyes = new List<GameObject>(), happyEyes = new List<GameObject>();
        readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
        Vector3 bodyRest;
        float height = 1, speed, phase, squash, squashV, lastSpeed, blinkAt = 2, blinkT = -1, actUntil, actStart, jumpY;
        public Act act;
        public bool loopAct;          // keep waving or jumping (menus)
        public Eyes eyes;
        Eyes eyesNow = (Eyes)(-1);
        public float bobScale = 1;
        bool unscaled;

        // ---------------------------------------------------------------- making one
        public static Robot Make(Transform parent, float height, bool lo = false, int layer = -1, bool unscaledTime = false)
        {
            var root = new GameObject("robot").transform;
            root.SetParent(parent, false);
            string path = lo ? "robot/robot_lo" : "robot/robot";
            var model = Models.Spawn(path, root, Vector3.zero, 0, 1, true);
            RobotKit.Restore(model, path);
            RobotKit.Paint(model);
            RobotKit.Orient(model, root, "VVisor", "SHead");
            float h = RobotKit.Height(model, root);
            model.localScale *= height / Mathf.Max(.01f, h);
            model.localPosition = model.localPosition * (height / Mathf.Max(.01f, h));
            // stand on the ground
            float lowY = RobotKit.Low(model, root);
            model.localPosition -= Vector3.up * lowY;
            var r = root.gameObject.AddComponent<Robot>();
            r.height = height;
            r.unscaled = unscaledTime;
            r.Find(model);
            if (layer >= 0) foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            if (lo) foreach (var mr in root.GetComponentsInChildren<Renderer>()) mr.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        void Find(Transform model)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Body": body = t; break;
                    case "Head": head = t; break;
                    case "ArmL": armL = t; break;
                    case "ArmR": armR = t; break;
                    case "LegL": legL = t; break;
                    case "LegR": legR = t; break;
                    case "EyeL": eyeL = t; break;
                    case "EyeR": eyeR = t; break;
                    case "Antenna": antenna = t; break;
                }
                if (t.name.StartsWith("EEye")) openEyes.Add(t.gameObject);
                if (t.name.StartsWith("EHappy")) happyEyes.Add(t.gameObject);
            }
            foreach (var t in new[] { body, head, armL, armR, legL, legR, antenna }) if (t != null) rest[t] = t.localRotation;
            if (body != null) bodyRest = body.localPosition;
            SetEyes(Eyes.Normal, true);
        }

        // ---------------------------------------------------------------- what the game asks for (same as the old hero)
        public void Move(float metresPerSecond) { if (act != Act.Celebrate || !loopAct) speed = metresPerSecond; }
        public void Hop() { squashV += 2f; Blink(); }
        public void Celebrate(float seconds = 1.6f) { Do(Act.Celebrate, seconds); eyes = Eyes.Happy; }
        public void Wave(float seconds = 2.2f) { Do(Act.Wave, seconds); }
        public void Do(Act a, float seconds)
        {
            act = a; actStart = Now; actUntil = Now + seconds;
            if (a == Act.Celebrate) squashV -= 2.5f;
        }

        float Now => unscaled ? Time.unscaledTime : Time.time;
        float Dt => unscaled ? Time.unscaledDeltaTime : Time.deltaTime;

        void Blink() { if (blinkT < 0) blinkT = 0; }

        void SetEyes(Eyes e, bool force = false)
        {
            if (e == eyesNow && !force) return;
            eyesNow = e;
            foreach (var g in openEyes) g.SetActive(e != Eyes.Happy);
            foreach (var g in happyEyes) g.SetActive(e == Eyes.Happy);
        }

        void Rot(Transform t, Vector3 axisWorldLocalToRoot, float degrees)
        {
            if (t == null) return;
            var axis = t.parent.InverseTransformDirection(transform.TransformDirection(axisWorldLocalToRoot));
            t.localRotation = Quaternion.AngleAxis(degrees, axis) * rest[t];
        }

        // ---------------------------------------------------------------- per frame
        void LateUpdate()
        {
            float dt = Mathf.Min(Dt, .05f), now = Now;
            if (body == null) return;
            if (act != Act.None && now > actUntil)
            {
                if (loopAct) { actStart = now; actUntil = now + (act == Act.Celebrate ? 1.1f : 2.2f); if (act == Act.Celebrate) squashV -= 2.2f; }
                else { act = Act.None; if (eyes == Eyes.Happy) eyes = Eyes.Normal; }
            }
            float frac = Mathf.Clamp01(speed / 3.7f);
            phase += dt * Mathf.Lerp(1.6f, 3.4f, frac) * Mathf.PI * (speed > .25f ? 1 : 0);
            float sw = Mathf.Sin(phase), cw = Mathf.Cos(phase);
            float legSwing = speed > .25f ? Mathf.Lerp(24, 42, frac) : 0, armSwing = speed > .25f ? Mathf.Lerp(20, 50, frac) : 0;
            // idle: a soft bob and a little sway of the arms
            float idleBob = (Mathf.Sin(now * 2.2f) * .5f + .5f) * .02f * bobScale;
            float walkBob = speed > .25f ? Mathf.Abs(sw) * Mathf.Lerp(.03f, .06f, frac) : 0;
            float t = now - actStart;
            float lift = 0;
            Rot(legL, Vector3.right, legSwing * sw);
            Rot(legR, Vector3.right, -legSwing * sw);
            float aL = -armSwing * sw + Mathf.Sin(now * 1.7f) * 3, aR = armSwing * sw - Mathf.Sin(now * 1.7f + 1) * 3;
            float outL = 6, outR = 6;
            if (act == Act.Wave)
            {
                // the right arm goes up beside the head and waves
                float up = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t * 4)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01((actUntil - now) * 4));
                outR = Mathf.Lerp(6, 150, up) + Mathf.Sin(t * 12) * 22 * up;
                aR *= 1 - up;
                if (head != null) Rot(head, Vector3.forward, -6 * up);
            }
            else if (act == Act.Celebrate)
            {
                // a crouch, a jump with both arms up, a squashy landing
                float j = Mathf.Clamp01((t - .12f) / .62f);
                lift = j > 0 && j < 1 ? 4 * j * (1 - j) * .55f * height : 0;
                if (t > .12f && jumpY <= 0 && lift > 0) squashV += 3.2f;
                if (jumpY > 0 && lift <= 0) squashV -= 3.6f;
                jumpY = lift;
                float up = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t * 5));
                outL = outR = Mathf.Lerp(6, 155, up);
                aL = aR = 0;
                Rot(legL, Vector3.right, -18 * (lift > 0 ? 1 : 0));
                Rot(legR, Vector3.right, 12 * (lift > 0 ? 1 : 0));
            }
            else if (act == Act.Peek)
            {
                if (head != null) Rot(head, Vector3.forward, 16 * Mathf.Sin(now * 1.3f));
                outR = 70 + Mathf.Sin(now * 7) * 18;
            }
            else if (head != null) Rot(head, Vector3.forward, Mathf.Sin(now * .9f) * 3 + (speed > .25f ? Mathf.Sin(phase) * 2 : 0));
            // arms: swing forward and back round the shoulder, and out sideways round the forward axis
            if (armL != null) { var axS = armL.parent.InverseTransformDirection(transform.TransformDirection(Vector3.right)); var axO = armL.parent.InverseTransformDirection(transform.TransformDirection(Vector3.forward)); armL.localRotation = Quaternion.AngleAxis(-outL, axO) * Quaternion.AngleAxis(aL, axS) * rest[armL]; }
            if (armR != null) { var axS = armR.parent.InverseTransformDirection(transform.TransformDirection(Vector3.right)); var axO = armR.parent.InverseTransformDirection(transform.TransformDirection(Vector3.forward)); armR.localRotation = Quaternion.AngleAxis(outR, axO) * Quaternion.AngleAxis(aR, axS) * rest[armR]; }
            if (antenna != null) Rot(antenna, Vector3.right, Mathf.Sin(now * 5) * 4 + (lastSpeed - speed) * 6 + squash * 30);
            // running leans forward a little
            Rot(body, Vector3.right, frac * 8);

            // squash and stretch: a damped spring on the height, keeping the volume
            if (lastSpeed > 1.8f && speed < .4f) squashV -= 3.2f;
            if (lastSpeed < .3f && speed > 1.5f) squashV += 1.8f;
            lastSpeed = speed;
            squashV += (-squash * 160 - squashV * 12) * dt;
            squash = Mathf.Clamp(squash + squashV * dt, -.3f, .3f);
            body.localScale = new Vector3(1 - squash * .5f, 1 + squash, 1 - squash * .5f);
            body.localPosition = bodyRest + body.parent.InverseTransformVector(transform.up * (idleBob * height + walkBob * height + lift));

            // eyes: blink now and then, smile shut when happy, grow and shine when excited
            var want = act == Act.Celebrate ? Eyes.Happy : eyes;
            SetEyes(want);
            if (now > blinkAt) { blinkAt = now + Random.Range(2.2f, 5f); Blink(); }
            float ey = 1;
            if (blinkT >= 0) { blinkT += dt; ey = blinkT < .07f ? 1 - blinkT / .07f * .9f : blinkT < .14f ? .1f + (blinkT - .07f) / .07f * .9f : 1; if (blinkT > .14f) blinkT = -1; }
            float big = want == Eyes.Excited ? 1.25f + .08f * Mathf.Sin(now * 9) : 1;
            if (eyeL != null) eyeL.localScale = new Vector3(big, big * ey, big);
            if (eyeR != null) eyeR.localScale = new Vector3(big, big * ey, big);
        }
    }

    /// Materials and measuring for the robot and the toy car.
    public static class RobotKit
    {
        public static readonly Color Shell = Ui.Hex("#F6EBDA"), Panel = Ui.Hex("#FF7A1E"), Visor = Ui.Hex("#0A0D15"),
            Eye = Ui.Hex("#38F3E4"), Glow = Ui.Hex("#7DFF4E"), Metal = Ui.Hex("#B4BBC8"), Rubber = Ui.Hex("#24262D");

        /// Spawning sets the root's rotation and scale; put back the axis conversion the FBX import gave it.
        public static void Restore(Transform model, string path)
        {
            var prefab = Models.Get(path);
            if (prefab == null) return;
            model.localRotation = prefab.transform.localRotation;
            model.localScale = prefab.transform.localScale;   // (Spawn keeps these too; harmless twice)
        }

        public static void Paint(Transform model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                char k = n.StartsWith("wheel") ? 'R' : n.Length > 0 ? n[0] : 'S';
                r.sharedMaterial = k switch
                {
                    'P' => Toy.Mat(Panel, .82f),
                    'V' => Toy.Mat(Visor, .96f),
                    'E' => Toy.Mat(Eye, .5f, 2.6f),
                    'G' => Toy.Mat(Glow, .5f, 3.2f),
                    'M' => Toy.Mat(Metal, .78f, 0, .8f),
                    'R' => Toy.Mat(Rubber, .35f),
                    'L' => Toy.Mat(Ui.Hex("#FFB347"), .5f, 2.4f),
                    _ => Toy.Mat(Shell, .9f),
                };
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            }
        }

        /// Turns the model so that `front` (the visor, the headlights) points along the root's +Z, whatever axis
        /// conversion the FBX went through.
        public static void Orient(Transform model, Transform root, string front, string center)
        {
            Transform f = null, c = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) { if (t.name == front) f = t; if (t.name == center) c = t; }
            if (f == null || c == null) return;
            var fr = f.GetComponent<Renderer>(); var cr = c.GetComponent<Renderer>();
            var d = root.InverseTransformPoint(fr.bounds.center) - root.InverseTransformPoint(cr.bounds.center);
            d.y = 0;
            if (d.sqrMagnitude < 1e-6f) return;
            model.localRotation = Quaternion.FromToRotation(d.normalized, Vector3.forward) * model.localRotation;
        }

        public static float Height(Transform model, Transform root) { Span(model, root, out float lo, out float hi); return hi - lo; }
        public static float Low(Transform model, Transform root) { Span(model, root, out float lo, out _); return lo; }

        static void Span(Transform model, Transform root, out float lo, out float hi)
        {
            lo = float.MaxValue; hi = float.MinValue;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    float y = root.InverseTransformPoint(p).y;
                    lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                }
            }
            if (lo > hi) { lo = 0; hi = 1; }
        }

        /// The chunky cream and orange toy car, `length` metres long, facing +Z, wheels named wheel-fl and so on.
        public static Transform Car(Transform parent, float length)
        {
            var root = new GameObject("techcar").transform;
            root.SetParent(parent, false);
            var model = Models.Spawn("robot/techcar", root, Vector3.zero, 0, 1, true);
            Restore(model, "robot/techcar");
            Paint(model);
            Orient(model, root, "MBumperF", "SBody");
            var b = new Bounds(); bool first = true;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) { var rb = r.bounds; if (first) { b = rb; first = false; } else b.Encapsulate(rb); }
            float s = length / Mathf.Max(.01f, Mathf.Max(b.size.x, b.size.z));
            model.localScale *= s;
            model.localPosition *= s;
            model.localPosition -= Vector3.up * Low(model, root);
            return root;
        }
    }

    /// The robot in the interface: rendered by its own little camera into the screen (like the mirror gamepad), so it
    /// can wave beside the cards, peek in free play and jump on the stage-complete screen.
    public class RobotView : MonoBehaviour
    {
        public const int Layer = 7;
        public Robot robot;
        RawImage view;
        Camera cam;
        RenderTexture rt;
        Transform stage;
        static int slots;
        static Light key, fill, rim;
        float rtCheck, lastRoom;
        public float yaw = -12;
        public float room;   // extra height above the robot (for jumping)

        public static RobotView Make(Transform parent, Vector2 pos, Vector2 size)
        {
            var r = Ui.Node(parent, "robotView", pos, size);
            var v = r.gameObject.AddComponent<RobotView>();
            v.view = r.gameObject.AddComponent<RawImage>();
            v.view.raycastTarget = false;
            v.Build();
            return v;
        }

        void Build()
        {
            Lights();
            int slot = slots++;
            stage = new GameObject("RobotStage" + slot).transform;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(stage.gameObject, UnityEngine.SceneManagement.SceneManager.GetSceneAt(0));
            stage.position = new Vector3(-6000 - (slot % 16) * 30, 2000, 0);
            robot = Robot.Make(stage, 1, false, Layer, true);
            robot.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var camGo = new GameObject("RobotCamera");
            camGo.transform.SetParent(stage, false);
            camGo.transform.localPosition = new Vector3(0, .62f, 4.2f);
            camGo.transform.localRotation = Quaternion.Euler(4, 180, 0);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.cullingMask = 1 << Layer;
            cam.fieldOfView = 22;
            cam.nearClipPlane = .5f; cam.farClipPlane = 20;
            cam.depth = -6;
            var d = camGo.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = false;
            d.renderShadows = false;
            Resize(true);
        }

        static void Lights()
        {
            if (key != null) return;
            Light Make(string name, Color c, float intensity, Vector3 euler)
            {
                var go = new GameObject(name);
                DontDestroyOnLoad(go);
                var l = go.AddComponent<Light>();
                l.type = LightType.Directional;
                l.color = c; l.intensity = intensity;
                l.cullingMask = 1 << Layer;
                l.shadows = LightShadows.None;
                go.transform.rotation = Quaternion.Euler(euler);
                return l;
            }
            key = Make("RobotKey", new Color(1f, .96f, .9f), 1.15f, new Vector3(35, 150, 0));
            fill = Make("RobotFill", new Color(.7f, .85f, 1f), .55f, new Vector3(15, 230, 0));
            rim = Make("RobotRim", new Color(.6f, .8f, 1f), .9f, new Vector3(20, 10, 0));
        }

        void Resize(bool force)
        {
            var r = (RectTransform)transform;
            float px = r.rect.width * Mathf.Abs(r.lossyScale.x), py = r.rect.height * Mathf.Abs(r.lossyScale.y);
            int w = Mathf.Clamp(Mathf.RoundToInt(px / 32f) * 32, 64, 1024), h = Mathf.Clamp(Mathf.RoundToInt(py / 32f) * 32, 64, 1024);
            if (!force && rt != null && Mathf.Abs(rt.width - w) < rt.width * .25f) return;
            if (rt != null) { cam.targetTexture = null; rt.Release(); Destroy(rt); }
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = Quality.High ? 4 : 2, name = "RobotView" };
            rt.Create();
            cam.targetTexture = rt;
            cam.aspect = w / (float)h;
            // keep the whole robot in view whatever the shape of the box
            float tall = (1.12f + room) / (2 * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad));
            float wide = .8f / (2 * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * cam.aspect);
            cam.transform.localPosition = new Vector3(0, .56f + room * .5f, Mathf.Max(tall, wide));
            view.texture = rt;
        }

        void Update()
        {
            if (Time.unscaledTime > rtCheck) { rtCheck = Time.unscaledTime + .5f; Resize(lastRoom != room); lastRoom = room; }
            robot.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        void OnDestroy()
        {
            if (cam != null) cam.targetTexture = null;
            if (rt != null) { rt.Release(); Destroy(rt); }
            if (stage != null) Destroy(stage.gameObject);
        }
    }

    /// A little robot cheering by the road: bounces, waves both arms, out of step with its neighbours.
    public class CheerBot : MonoBehaviour
    {
        Robot r;
        float next;
        void Start() { r = GetComponent<Robot>(); next = Time.time + Random.value * 1.5f; r.eyes = Robot.Eyes.Happy; }
        void Update()
        {
            if (Time.time < next) return;
            next = Time.time + Random.Range(1.2f, 2.4f);
            if (Random.value < .55f) r.Celebrate(1.1f); else r.Wave(1.4f);
        }
    }
}
