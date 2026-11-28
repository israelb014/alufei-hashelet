using UnityEngine;

namespace Alufei
{
    /// The walking hero: the game's own robot (see Robot), with the calls the walking world uses.
    public class Hero : MonoBehaviour
    {
        Robot robot;

        public static Hero Make(Transform parent, float height)
        {
            var h = parent.gameObject.AddComponent<Hero>();
            h.robot = Robot.Make(parent, height);
            return h;
        }

        public void Move(float speed) => robot.Move(speed);
        public void Celebrate(float seconds = 1.6f) { robot.loopAct = true; robot.Celebrate(seconds); }
        public void Hop() => robot.Hop();
    }

    /// A butterfly fluttering round a spot: two wings that flap, a lazy wandering path.
    public class Butterfly : MonoBehaviour
    {
        Vector3 home;
        float phase, speed;
        Transform wingL, wingR;

        public static void Make(Transform parent, Vector3 at, Color c)
        {
            var t = new GameObject("butterfly").transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            var b = t.gameObject.AddComponent<Butterfly>();
            b.home = at; b.phase = Random.value * 10; b.speed = Random.Range(.6f, 1.1f);
            Toy.Part(t, Toy.Prim(PrimitiveType.Capsule), Ui.Hex("#3B2A4A"), Vector3.zero, new Vector3(.05f, .09f, .05f), new Vector3(90, 0, 0), .5f, 0, false);
            b.wingL = new GameObject("wl").transform; b.wingL.SetParent(t, false);
            b.wingR = new GameObject("wr").transform; b.wingR.SetParent(t, false);
            Toy.Part(b.wingL, Toy.Prim(PrimitiveType.Sphere), c, new Vector3(-.13f, 0, 0), new Vector3(.24f, .02f, .2f), default, .6f, .25f, false);
            Toy.Part(b.wingR, Toy.Prim(PrimitiveType.Sphere), c, new Vector3(.13f, 0, 0), new Vector3(.24f, .02f, .2f), default, .6f, .25f, false);
        }

        void Update()
        {
            phase += Time.deltaTime * speed;
            var p = home + new Vector3(Mathf.Sin(phase * .9f) * 2.2f, .9f + Mathf.Sin(phase * 2.3f) * .4f, Mathf.Sin(phase * .6f + 1) * 2.2f);
            var d = p - transform.localPosition;
            if (d.sqrMagnitude > 1e-5f) transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.LookRotation(d), Time.deltaTime * 4);
            transform.localPosition = p;
            float f = Mathf.Sin(Time.time * 18 + phase * 7) * 55;
            wingL.localRotation = Quaternion.Euler(0, 0, f);
            wingR.localRotation = Quaternion.Euler(0, 0, -f);
        }
    }

    /// Grass and flowers that sway in a soft breeze.
    public class Sway : MonoBehaviour
    {
        float phase, amount;
        Quaternion baseRot;
        void Start() { phase = transform.position.x * .3f + transform.position.z * .2f; amount = Random.Range(4f, 8f); baseRot = transform.localRotation; }
        void Update() => transform.localRotation = baseRot * Quaternion.Euler(Mathf.Sin(Time.time * 1.6f + phase) * amount, 0, Mathf.Sin(Time.time * 1.1f + phase * 1.3f) * amount * .6f);
    }

    /// A little robot cheering by the road.
    public class Cheer : MonoBehaviour
    {
        public static void Make(Transform parent, string model, Vector3 at, float faceYaw)
        {
            var r = Robot.Make(parent, 1.5f, true);
            r.transform.localPosition = at;
            r.transform.localRotation = Quaternion.Euler(0, faceYaw, 0);
            r.gameObject.AddComponent<CheerBot>();
            var lod = r.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(.02f, r.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
        }
    }

    /// A balloon string that trails and wobbles behind its balloon.
    public class BalloonString : MonoBehaviour
    {
        LineRenderer line;
        Vector3[] pts = new Vector3[7], vel = new Vector3[7];
        float length = 1.6f;

        public static void Make(Transform balloon, float radius)
        {
            var go = new GameObject("string");
            go.transform.SetParent(balloon, false);
            var s = go.AddComponent<BalloonString>();
            s.line = go.AddComponent<LineRenderer>();
            s.line.positionCount = 7;
            s.line.widthMultiplier = .035f;
            s.line.numCapVertices = 2;
            s.line.sharedMaterial = Toy.Mat(Ui.Hex("#F3F4F6"), .3f);
            s.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.length = 1.4f + radius;
            s.offset = new Vector3(0, -radius * 1.2f, 0);
            for (int i = 0; i < 7; i++) s.pts[i] = balloon.position + s.offset - Vector3.up * i * s.length / 6;
        }

        Vector3 offset;

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f);
            pts[0] = transform.parent.position + offset;
            float seg = length / 6;
            for (int i = 1; i < 7; i++)
            {
                vel[i] += (Vector3.down * 2.5f + new Vector3(Mathf.Sin(Time.time * 1.7f + i), 0, Mathf.Cos(Time.time * 1.3f + i)) * .6f) * dt;
                vel[i] *= Mathf.Exp(-dt * 3);
                pts[i] += vel[i] * dt;
                var d = pts[i] - pts[i - 1];
                pts[i] = pts[i - 1] + d.normalized * seg;
            }
            line.SetPositions(pts);
        }
    }

    public static class Ground
    {
        /// A soft mottled texture so the ground is never one flat colour.
        public static Material Make(Color a, Color b, float tiles, float smooth = .15f)
        {
            int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float k = Tile(u, v, 4) * .55f + Tile(u, v, 9) * .3f + Tile(u, v, 23) * .15f;
                    px[y * n + x] = Color.Lerp(a, b, Mathf.SmoothStep(.25f, .75f, k));
                }
            t.SetPixels(px); t.Apply(true);
            var m = Toy.TexLit(t, smooth);
            m.SetTextureScale("_BaseMap", Vector2.one * tiles);
            return m;
        }

        // tileable noise: Perlin on a torus
        static float Tile(float u, float v, float f)
        {
            float a = u * Mathf.PI * 2, b = v * Mathf.PI * 2;
            return Mathf.PerlinNoise(Mathf.Cos(a) * f / 6.28f + 10 + Mathf.Sin(b) * .5f * f / 6.28f, Mathf.Sin(a) * f / 6.28f + 20 + Mathf.Cos(b) * f / 6.28f);
        }

        public static GameObject Disc(Transform parent, Vector3 center, float diameter, Material m)
        {
            var go = Toy.Part(parent, Toy.DiscMesh(), Color.white, center + Vector3.up * .05f, new Vector3(diameter, 1, diameter), default, .1f, 0, false);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            go.name = "ground";
            return go;
        }
    }
}
