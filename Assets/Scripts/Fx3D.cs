using UnityEngine;

namespace Alufei
{
    /// Confetti and sparkles in the 3D worlds, from one shared particle system, plus camera-facing glows.
    public static class Fx3D
    {
        static ParticleSystem ps;
        static Material glowMat;

        static ParticleSystem Ps()
        {
            if (ps != null) return ps;
            var go = new GameObject("fx3d");
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.startLifetime = 1.4f; main.gravityModifier = .8f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-6, 6);
            var col = ps.sizeOverLifetime; col.enabled = true;
            col.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.8f, 1), new Keyframe(1, 0)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Resources.Load<Material>("Materials/Particle");
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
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

        public static void Clear() { if (ps != null) Object.Destroy(ps.gameObject); ps = null; }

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
