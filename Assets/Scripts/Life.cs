using UnityEngine;

namespace Alufei
{
    /// The animated Quaternius character (CC0) with idle, walk, run and celebrate clips, plus squash and stretch.
    public class Hero : MonoBehaviour
    {
        Animation anim;
        Transform body;
        string idle, walk, run, cheer, jump;
        float squash, squashV, lastSpeed, cheerUntil;
        string playing;

        public static Hero Make(Transform parent, float height)
        {
            var root = new GameObject("hero").transform;
            root.SetParent(parent, false);
            var h = root.gameObject.AddComponent<Hero>();
            h.body = new GameObject("squash").transform;
            h.body.SetParent(root, false);
            var model = Models.Fit("quat/Character", h.body, Vector3.zero, height);
            h.anim = model.GetComponentInChildren<Animation>();
            if (h.anim == null) h.anim = model.gameObject.AddComponent<Animation>();
            foreach (AnimationState s in h.anim)
            {
                string n = s.name;
                if (n.EndsWith("|Idle")) h.idle = n;
                else if (n.EndsWith("|Walk")) h.walk = n;
                else if (n.EndsWith("|Run")) h.run = n;
                else if (n.EndsWith("|Wave")) h.cheer = n;
                else if (n.EndsWith("|Jump")) h.jump = n;
                s.wrapMode = WrapMode.Loop;
            }
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            h.Play(h.idle, 0);
            // the clips set the skeleton's own scale, so measure the posed mesh and fit it again
            if (h.idle != null) { h.anim[h.idle].time = 0; h.anim.Sample(); }
            Refit(model, root, height);
            return h;
        }

        static void Refit(Transform model, Transform root, float height)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            var mesh = new Mesh();
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.updateWhenOffscreen = true;
                smr.BakeMesh(mesh, true);
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                foreach (var v in mesh.vertices)
                {
                    float y = root.InverseTransformPoint(m.MultiplyPoint3x4(v)).y;
                    lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                }
            }
            Object.Destroy(mesh);
            if (hi <= lo) return;
            float k = height / (hi - lo);
            model.localScale *= k;
            model.localPosition = model.localPosition * k - Vector3.up * lo * k;
        }

        void Play(string clip, float fade = .2f)
        {
            if (clip == null || clip == playing || anim == null) return;
            playing = clip;
            anim.CrossFade(clip, fade);
        }

        /// speed in metres per second; called every frame by the walking world.
        public void Move(float speed)
        {
            if (Time.time < cheerUntil) return;
            if (speed < .25f) Play(idle);
            else if (speed < 2.7f) { Play(walk); if (walk != null) anim[walk].speed = Mathf.Lerp(.7f, 1.3f, speed / 2.7f); }
            else { Play(run); if (run != null) anim[run].speed = Mathf.Lerp(.8f, 1.1f, (speed - 2.7f) / 1.5f); }
            // stopping short or starting off squashes the body a little, then it springs back
            if (lastSpeed > 1.8f && speed < .4f) squashV -= 3.2f;
            if (lastSpeed < .3f && speed > 1.5f) squashV += 1.8f;
            lastSpeed = speed;
        }

        public void Celebrate(float seconds = 1.6f)
        {
            Play(cheer ?? jump, .15f);
            cheerUntil = Time.time + seconds;
            squashV += 2.5f;
        }

        public void Hop() => squashV += 2f;

        void LateUpdate()
        {
            // a damped spring on the vertical scale, keeping the volume
            squashV += (-squash * 160 - squashV * 12) * Time.deltaTime;
            squash += squashV * Time.deltaTime;
            squash = Mathf.Clamp(squash, -.3f, .3f);
            body.localScale = new Vector3(1 - squash * .5f, 1 + squash, 1 - squash * .5f);
            if (Time.time > cheerUntil && playing == (cheer ?? jump)) Move(0);
        }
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

    /// A little Kenney character cheering by the road (legacy animation clip, looped, offset so they are not in step).
    public class Cheer : MonoBehaviour
    {
        public static void Make(Transform parent, string model, Vector3 at, float faceYaw)
        {
            var t = Models.Fit(model, parent, at, 1.5f, faceYaw);
            var anim = t.GetComponentInChildren<Animation>();
            if (anim == null) return;
            string pick = null;
            foreach (AnimationState s in anim) { if (s.name.Contains("emote-yes")) pick = s.name; else if (pick == null && s.name.Contains("idle")) pick = s.name; }
            if (pick == null) return;
            anim[pick].wrapMode = WrapMode.Loop;
            anim[pick].speed = Random.Range(.85f, 1.15f);
            anim.Play(pick);
            anim[pick].time = Random.value * anim[pick].length;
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
