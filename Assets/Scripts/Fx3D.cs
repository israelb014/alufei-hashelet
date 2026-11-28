using UnityEngine;

namespace Alufei
{
    /// Confetti and sparkles in the 3D worlds, from one shared particle system, plus camera-facing glows.
    public static class Fx3D
    {
        static ParticleSystem ps, soft;
        static Material glowMat;

        static ParticleSystem Ps(bool puffs = false)
        {
            if (!puffs && Fx3D.ps != null) return Fx3D.ps;
            if (puffs && soft != null) return soft;
            var go = new GameObject(puffs ? "fx3dSoft" : "fx3d");
            var sys = go.AddComponent<ParticleSystem>();
            if (puffs) soft = sys; else Fx3D.ps = sys;
            sys.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sys.main;
            main.loop = false; main.playOnAwake = false;
            main.startLifetime = 1.4f; main.gravityModifier = .8f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            var em = sys.emission; em.enabled = false;
            var shape = sys.shape; shape.enabled = false;
            var rot = sys.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-6, 6);
            var col = sys.sizeOverLifetime; col.enabled = true;
            col.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.8f, 1), new Keyframe(1, 0)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Resources.Load<Material>("Materials/Particle");
            if (puffs)
            {
                var m = new Material(r.sharedMaterial);
                m.SetTexture("_BaseMap", Resources.Load<Texture2D>("Art/glow"));
                r.sharedMaterial = m;
                main.gravityModifier = -.05f;
                rot.enabled = false;
                col.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .5f), new Keyframe(1, 1.6f)));
                var fade = sys.colorOverLifetime; fade.enabled = true;
                var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
                fade.color = gr;
            }
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return sys;
        }

        static readonly Color[] party = { Ui.Hex("#F43F5E"), Ui.Hex("#FACC15"), Ui.Hex("#22C55E"), Ui.Hex("#3B82F6"), Ui.Hex("#A855F7"), Ui.Hex("#FB923C") };

        public static void Burst(Vector3 at, Color? color, int count = 40, float speed = 5, float size = .16f)
        {
            var p = Ps();
            if (!p.isPlaying) p.Play();
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                e.position = at;
                e.velocity = Random.onUnitSphere * Random.Range(speed * .4f, speed) + Vector3.up * speed * .4f;
                e.startColor = color ?? party[Random.Range(0, party.Length)];
                e.startSize = size * Random.Range(.7f, 1.4f);
                e.startLifetime = Random.Range(.9f, 1.6f);
                e.rotation = Random.Range(0, 360);
                p.Emit(e, 1);
            }
        }

        /// A soft puff of dust that drifts up and fades.
        public static void Puff(Vector3 at)
        {
            var p = Ps(true);
            if (!p.isPlaying) p.Play();
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < 3; i++)
            {
                e.position = at + Random.insideUnitSphere * .2f;
                e.velocity = new Vector3(Random.Range(-.6f, .6f), Random.Range(1.8f, 2.6f), Random.Range(-.6f, .6f));
                e.startColor = new Color(.96f, .9f, .78f, .75f);
                e.startSize = Random.Range(.35f, .6f);
                e.startLifetime = Random.Range(.6f, .9f);
                p.Emit(e, 1);
            }
        }

        static ParticleSystem wind;
        /// A thin streak of wind rushing past the camera.
        public static void Wind(Vector3 at, Vector3 velocity)
        {
            if (wind == null)
            {
                var go = new GameObject("fx3dWind");
                wind = go.AddComponent<ParticleSystem>();
                wind.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = wind.main; main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 300;
                var em = wind.emission; em.enabled = false;
                var shape = wind.shape; shape.enabled = false;
                var fade = wind.colorOverLifetime; fade.enabled = true;
                var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .3f), new GradientAlphaKey(0, 1) });
                fade.color = gr;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = .07f; r.lengthScale = 1;
                var m = new Material(Resources.Load<Material>("Materials/Particle"));
                m.SetTexture("_BaseMap", Resources.Load<Texture2D>("Art/glow"));
                r.sharedMaterial = m;
            }
            if (!wind.isPlaying) wind.Play();
            var e = new ParticleSystem.EmitParams { position = at, velocity = velocity, startColor = new Color(1, 1, 1, .4f), startSize = .09f, startLifetime = .6f };
            wind.Emit(e, 1);
        }

        public static void Clear() { if (wind != null) Object.Destroy(wind.gameObject); wind = null; if (ps != null) Object.Destroy(ps.gameObject); ps = null; if (soft != null) Object.Destroy(soft.gameObject); soft = null; }

        /// A soft glow quad that always faces the camera.
        public static Transform Glow(Transform parent, Vector3 pos, float size, Color c)
        {
            glowMat ??= MakeGlow();
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "glow";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * size;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = glowMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", c);
            mr.SetPropertyBlock(block);
            go.AddComponent<Billboard>();
            return go.transform;
        }

        static Material MakeGlow()
        {
            var m = Toy.Unlit(Color.white, Resources.Load<Texture2D>("Art/glow"), true);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);   // additive glow
            return m;
        }
    }

    public class Billboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var c = Camera.main != null ? Camera.main : FindCam();
            if (c != null) transform.rotation = c.transform.rotation;
        }

        static Camera cached;
        static Camera FindCam()
        {
            if (cached == null || !cached.isActiveAndEnabled) cached = GameObject.Find("WorldCamera")?.GetComponent<Camera>();
            return cached;
        }
    }

    /// Spins and bobs a collectable.
    public class Spin : MonoBehaviour
    {
        public float speed = 90, bob = .18f, phase;
        Vector3 basePos;
        void Start() { basePos = transform.localPosition; phase = Random.value * 6; }
        void Update()
        {
            transform.localRotation = Quaternion.Euler(0, Time.time * speed + phase * 30, 0);
            transform.localPosition = basePos + Vector3.up * Mathf.Sin(Time.time * 2.2f + phase) * bob;
        }
    }
}
