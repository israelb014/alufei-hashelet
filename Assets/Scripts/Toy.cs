using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Alufei
{

    /// Soft, rounded, pastel 3D pieces built from code: the toy look of the three worlds.
    public static class Toy
    {
        static Material litBase, litEmit, unlitBase, unlitTrans, skyBase;
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        public static Material Mat(Color c, float smooth = .35f, float emit = 0)
        {
            string key = ColorUtility.ToHtmlStringRGBA(c) + smooth + "_" + emit;
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            litBase ??= Resources.Load<Material>("Materials/Lit");
            litEmit ??= Resources.Load<Material>("Materials/LitEmit");
            m = new Material(emit > 0 ? litEmit : litBase) { name = key };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            if (emit > 0)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * emit);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            mats[key] = m;
            return m;
        }

        public static Material Unlit(Color c, Texture tex = null, bool transparent = false)
        {
            unlitBase ??= Resources.Load<Material>("Materials/Unlit");
            unlitTrans ??= Resources.Load<Material>("Materials/UnlitTransparent");
            var m = new Material(transparent ? unlitTrans : unlitBase);
            m.SetColor("_BaseColor", c);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            if (transparent)
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = 3000;
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            return m;
        }

        public static Mesh Prim(PrimitiveType t)
        {
            string key = t.ToString();
            if (meshes.TryGetValue(key, out var m)) return m;
            var go = GameObject.CreatePrimitive(t);
            m = go.GetComponent<MeshFilter>().sharedMesh;
            Kill(go);
            meshes[key] = m;
            return m;
        }

        /// Destroy that also works while the editor composes a scene.
        public static void Kill(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }

        /// A flat disc with texture and lightmap coordinates (the ground of every world).
        public static Mesh DiscMesh()
        {
            if (meshes.TryGetValue("disc", out var m)) return m;
            int seg = 72;
            var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2(.5f, .5f) }; var t = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                v.Add(new Vector3(Mathf.Cos(a) * .5f, 0, Mathf.Sin(a) * .5f));
                uv.Add(new Vector2(Mathf.Cos(a) * .5f + .5f, Mathf.Sin(a) * .5f + .5f));
                t.AddRange(new[] { 0, 1 + (i + 1) % seg, 1 + i });
            }
            m = new Mesh { name = "disc" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            meshes["disc"] = m;
            return m;
        }

        public static GameObject Part(Transform parent, Mesh mesh, Color c, Vector3 pos, Vector3 scale, Vector3 euler = default, float smooth = .35f, float emit = 0, bool shadows = true)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat(c, smooth, emit);
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        public static GameObject Ball(Transform p, Color c, Vector3 pos, float d, float smooth = .35f) => Part(p, Prim(PrimitiveType.Sphere), c, pos, Vector3.one * d, default, smooth);
        public static GameObject Ball(Transform p, Color c, Vector3 pos, Vector3 size, float smooth = .35f) => Part(p, Prim(PrimitiveType.Sphere), c, pos, size, default, smooth);

        // ---------------------------------------------------------------- procedural meshes
        /// A box with rounded edges: the base of every toy-like block.
        public static Mesh RoundBox(float r = .18f, int seg = 4)
        {
            string key = "rbox" + r + seg;
            if (meshes.TryGetValue(key, out var m)) return m;
            // a unit sphere-ish cube: push each cube vertex out to a rounded box of size 1
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int>();
            int n = seg * 2 + 2;
            Vector3[] faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var f in faces)
            {
                Vector3 u = f.y != 0 ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(f, u);
                int start = verts.Count;
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= n; j++)
                    {
                        Vector3 p = f * .5f + u * (i / (float)n - .5f) + v * (j / (float)n - .5f);
                        Vector3 inner = new Vector3(Mathf.Clamp(p.x, -.5f + r, .5f - r), Mathf.Clamp(p.y, -.5f + r, .5f - r), Mathf.Clamp(p.z, -.5f + r, .5f - r));
                        Vector3 nn = (p - inner).normalized;
                        if (nn == Vector3.zero) nn = f;
                        verts.Add(inner + nn * r);
                        norms.Add(nn);
                    }
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    {
                        int a = start + i * (n + 1) + j, b = a + 1, c = a + n + 1, d = c + 1;
                        tris.AddRange(new[] { a, c, b, b, c, d });
                    }
            }
            m = new Mesh { name = "roundbox" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0);
            // fix winding where needed
            var t = m.triangles; var vs = m.vertices;
            for (int i = 0; i < t.Length; i += 3)
            {
                var nrm = Vector3.Cross(vs[t[i + 1]] - vs[t[i]], vs[t[i + 2]] - vs[t[i]]);
                if (Vector3.Dot(nrm, vs[t[i]]) < 0) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
            }
            m.triangles = t;
            m.RecalculateBounds();
            meshes[key] = m;
            return m;
        }

        public static GameObject Block(Transform p, Color c, Vector3 pos, Vector3 size, float yaw = 0, float r = .18f)
        {
            float minS = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            float rr = Mathf.Clamp(r / Mathf.Max(.01f, minS), .02f, .49f);
            return Part(p, RoundBox(Mathf.Round(rr * 20) / 20f), c, pos, size, new Vector3(0, yaw, 0));
        }

        /// A puffy five-point star, thick enough to read from any side.
        public static Mesh Star()
        {
            if (meshes.TryGetValue("star", out var m)) return m;
            var v = new List<Vector3>(); var tri = new List<int>();
            int pts = 10;
            float depth = .22f;
            v.Add(new Vector3(0, 0, depth)); v.Add(new Vector3(0, 0, -depth));
            for (int i = 0; i < pts; i++)
            {
                float a = Mathf.PI / 2 + i * Mathf.PI * 2 / pts;
                float r = i % 2 == 0 ? .5f : .23f;
                v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0));
            }
            for (int i = 0; i < pts; i++)
            {
                int a = 2 + i, b = 2 + (i + 1) % pts;
                tri.AddRange(new[] { 0, b, a, 1, a, b });
            }
            // flat-shade by splitting
            var fv = new List<Vector3>(); var ft = new List<int>();
            for (int i = 0; i < tri.Count; i++) { fv.Add(v[tri[i]]); ft.Add(i); }
            m = new Mesh { name = "star" };
            m.SetVertices(fv); m.SetTriangles(ft, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            meshes["star"] = m;
            return m;
        }

        /// A traffic cone: a lathed shape, wide at the base.
        public static Mesh Cone()
        {
            if (meshes.TryGetValue("cone", out var m)) return m;
            var v = new List<Vector3>(); var t = new List<int>();
            int seg = 16;
            v.Add(new Vector3(0, 1, 0));
            for (int i = 0; i < seg; i++) { float a = i * Mathf.PI * 2 / seg; v.Add(new Vector3(Mathf.Cos(a) * .5f, 0, Mathf.Sin(a) * .5f)); }
            for (int i = 0; i < seg; i++) t.AddRange(new[] { 0, 1 + (i + 1) % seg, 1 + i });
            var fv = new List<Vector3>(); var ft = new List<int>();
            for (int i = 0; i < t.Count; i++) { fv.Add(v[t[i]]); ft.Add(i); }
            m = new Mesh { name = "cone" };
            m.SetVertices(fv); m.SetTriangles(ft, 0); m.RecalculateNormals(); m.RecalculateBounds();
            meshes["cone"] = m;
            return m;
        }

        /// A chunky 3D arrow pointing along +Z (flat-shaded, extruded).
        public static Mesh ArrowMesh()
        {
            if (meshes.TryGetValue("arrow3d", out var m)) return m;
            var outline = new[] { new Vector2(-.22f, -.9f), new Vector2(.22f, -.9f), new Vector2(.22f, .05f), new Vector2(.6f, .05f), new Vector2(0, .9f), new Vector2(-.6f, .05f), new Vector2(-.22f, .05f) };
            float h = .16f;
            var v = new List<Vector3>(); var t = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c) { int i = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(i); t.Add(i + 1); t.Add(i + 2); }
            Vector3 Top(Vector2 p) => new Vector3(p.x, h, p.y);
            Vector3 Bot(Vector2 p) => new Vector3(p.x, -h, p.y);
            // top and bottom: shaft quad + head triangle
            int[][] faces = { new[] { 0, 1, 2, 6 }, new[] { 3, 4, 5 } };
            foreach (var f in faces)
                for (int i = 1; i + 1 < f.Length; i++)
                {
                    Tri(Top(outline[f[0]]), Top(outline[f[i + 1]]), Top(outline[f[i]]));
                    Tri(Bot(outline[f[0]]), Bot(outline[f[i]]), Bot(outline[f[i + 1]]));
                }
            for (int i = 0; i < outline.Length; i++)
            {
                var a = outline[i]; var b = outline[(i + 1) % outline.Length];
                Tri(Bot(a), Top(a), Top(b)); Tri(Bot(a), Top(b), Bot(b));
            }
            m = new Mesh { name = "arrow3d" };
            m.SetVertices(v); m.SetTriangles(t, 0);
            // make every face point outwards
            var tri = m.triangles; var vs = m.vertices;
            for (int i = 0; i < tri.Length; i += 3)
            {
                var c = (vs[tri[i]] + vs[tri[i + 1]] + vs[tri[i + 2]]) / 3;
                var n = Vector3.Cross(vs[tri[i + 1]] - vs[tri[i]], vs[tri[i + 2]] - vs[tri[i]]);
                var outward = Mathf.Abs(c.y) > h * .99f ? new Vector3(0, c.y, 0) : new Vector3(c.x, 0, c.z - .05f);
                if (Vector3.Dot(n, outward) < 0) { int k = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = k; }
            }
            m.triangles = tri;
            m.RecalculateNormals(); m.RecalculateBounds();
            meshes["arrow3d"] = m;
            return m;
        }

        /// A flat ribbon along a path (roads, garden paths), with v running along the length.
        public static Mesh Ribbon(IList<Vector3> pts, float width, float y = .02f, bool closed = false, float uvScale = .1f)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float dist = 0;
            int n = pts.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 prev = pts[closed ? (i - 1 + n) % n : Mathf.Max(0, i - 1)], next = pts[closed ? (i + 1) % n : Mathf.Min(n - 1, i + 1)];
                Vector3 dir = (next - prev); dir.y = 0; dir.Normalize();
                Vector3 side = new Vector3(dir.z, 0, -dir.x);
                if (i > 0) dist += Vector3.Distance(pts[i], pts[i - 1]);
                v.Add(pts[i] - side * width / 2 + Vector3.up * y);
                v.Add(pts[i] + side * width / 2 + Vector3.up * y);
                uv.Add(new Vector2(0, dist * uvScale)); uv.Add(new Vector2(1, dist * uvScale));
            }
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2, b = ((i + 1) % n) * 2;
                t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            var m = new Mesh { name = "ribbon" };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        public static GameObject Mesh(Transform p, Mesh mesh, Material mat, bool receive = true)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(p, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.receiveShadows = receive;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// A texture of vertical stripes, for awnings, roads and curbs.
        public static Texture2D Stripes(Color[] cols, int w = 64, int h = 4)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) px[y * w + x] = cols[x * cols.Length / w];
            t.SetPixels(px); t.Apply();
            return t;
        }

        public static Material TexLit(Texture tex, float smooth = .3f)
        {
            litBase ??= Resources.Load<Material>("Materials/Lit");
            var m = new Material(litBase);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        // ---------------------------------------------------------------- scenery (CC0 models from Kenney and Quaternius)
        /// Decoration that never moves lives under one child, combined into static batches once the world is built.
        public static Transform Decor(Transform world)
        {
            var d = world.Find("decor");
            if (d == null) { d = new GameObject("decor").transform; d.SetParent(world, false); }
            return d;
        }

        static readonly string[] trees = { "quat/Tree", "quat/Tree_Fruit", "plat/tree", "city/tree-large", "fair/tree-large", "plat/tree-pine" };
        static readonly string[] bushes = { "quat/Bush", "quat/Bush_Fruit", "quat/Bush" };
        static readonly string[] flowers = { "plat/flowers", "plat/flowers-tall", "fair/flowers" };
        static readonly string[] clouds = { "quat/Cloud_1", "quat/Cloud_2", "quat/Cloud_3" };

        public static void Tree(Transform p, Vector3 pos, float size, Color leaves)
        {
            var t = Models.Fit(Models.Pick(trees, pos), Decor(p), pos, size * 2.7f, pos.x * 37 % 360, true, .02f);
        }

        public static void Bush(Transform p, Vector3 pos, float size, Color c, Color? flower = null)
        {
            Models.Fit(Models.Pick(bushes, pos), Decor(p), pos, size * 1.15f, pos.z * 53 % 360, true, .015f);
            if (flower.HasValue)
                for (int i = 0; i < 2; i++)
                {
                    float a = i * 2.4f + pos.x;
                    Models.FitLength(Models.Pick(flowers, pos + Vector3.right * i), Decor(p), pos + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * size * .85f, .6f, a * 57, false, .01f);
                }
        }

        public static void Flower(Transform p, Vector3 pos, Color c)
        {
            Models.FitLength(Models.Pick(flowers, pos), Decor(p), pos, .65f, pos.x * 91 % 360, false, .01f);
        }

        public static void Cloud(Transform p, Vector3 pos, float s)
        {
            var t = Models.FitLength(Models.Pick(clouds, pos), p, pos, s * 3.2f, pos.x * 13 % 360);
            foreach (var r in t.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            Models.Tint(t, Color.white, .25f);
        }

        /// Sky, sun, soft ambient light, gentle fog: the warm look shared by the three worlds.
        public static Light Environment(Color sky, Color horizon, Color ground, Color fog, float fogStart, float fogEnd, Vector3 sun)
        {
            // one Poly Haven sky for every world: it lights the scene (ambient) and shows in every glossy surface
            skyBase ??= Resources.Load<Material>("Materials/SkyHDRI");
            RenderSettings.skybox = skyBase;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = .82f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;
            DynamicGI.UpdateEnvironment();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Ui.Hex("#BFDDF5");
            RenderSettings.fogStartDistance = fogStart * 2.2f;
            RenderSettings.fogEndDistance = fogEnd * 2.6f;
            var lgo = new GameObject("Sun");
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = Ui.Hex("#FFE7C4");
            l.intensity = 1.3f;
            l.shadows = Quality.High ? LightShadows.Soft : LightShadows.Hard;
            l.shadowStrength = .62f;
            l.shadowBias = .04f; l.shadowNormalBias = .3f;
            l.cullingMask = ~(1 << MirrorPad.Layer);
            lgo.transform.rotation = Quaternion.Euler(sun);
            RenderSettings.sun = l;
            return l;
        }

        /// A soft glowing dot lying flat on the ground (the trail to the next star).
        public static Transform FlatGlow(Transform parent, Vector3 pos, float size, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Kill(go.GetComponent<Collider>());
            go.name = "trail";
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90, 0, 0);
            go.transform.localScale = Vector3.one * size;
            var mr = go.GetComponent<MeshRenderer>();
            glowAdd ??= Unlit(Color.white, Resources.Load<Texture2D>("Art/disc"), true);
            mr.sharedMaterial = glowAdd;
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", c); mr.SetPropertyBlock(mpb);
            var holder = new GameObject("trailDot").transform; holder.SetParent(parent, false); holder.position = pos;
            go.transform.SetParent(holder, true);
            return holder;
        }

        /// A tall beam of light that always faces the camera round its vertical axis (the beacon over the next star).
        public static Transform Beam(Transform parent, float width, float height, Color c)
        {
            var root = new GameObject("beacon").transform; root.SetParent(parent, false);
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Kill(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0, height / 2, 0);
            go.transform.localScale = new Vector3(width, height, 1);
            var mr = go.GetComponent<MeshRenderer>();
            beamMat ??= MakeBeam();
            mr.sharedMaterial = beamMat;
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", c); mr.SetPropertyBlock(mpb);
            go.AddComponent<YBillboard>();
            return root;
        }

        static Material glowAdd, beamMat;
        static Material MakeAdditive()
        {
            var m = Unlit(Color.white, Resources.Load<Texture2D>("Art/glow"), true);
            m.SetInt("_DstBlend", (int)BlendMode.One);
            return m;
        }

        static Material MakeBeam()
        {
            // a vertical gradient: bright at the bottom, fading out upwards, soft at the sides
            int w = 32, h = 128;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float side = 1 - Mathf.Abs(x / (w - 1f) * 2 - 1);
                    float up = 1 - y / (h - 1f);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(side, 1.6f) * Mathf.Pow(up, 1.3f)));
                }
            t.Apply();
            var m = Unlit(Color.white, t, true);
            m.SetInt("_DstBlend", (int)BlendMode.One);
            return m;
        }

        /// A reflection probe rendered once, so the glossy toys reflect their own world.
        public static void Probe(Transform world, Vector3 center)
        {
            var go = new GameObject("ReflectionProbe");
            go.transform.SetParent(world, false);
            go.transform.position = center;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            p.size = new Vector3(400, 120, 400);
            p.resolution = 128;
            p.hdr = true;
            p.cullingMask = ~(1 << MirrorPad.Layer);
            p.RenderProbe();
        }

        public static Camera WorldCamera(Transform parent, float fov = 55)
        {
            var go = new GameObject("WorldCamera");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<Camera>();
            c.fieldOfView = fov;
            c.nearClipPlane = .1f; c.farClipPlane = 260;
            c.clearFlags = CameraClearFlags.Skybox;
            c.cullingMask = ~(1 << MirrorPad.Layer);
            c.depth = 0;
            var d = go.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = true;
            d.requiresDepthTexture = true;
            d.antialiasing = AntialiasingMode.None;
            return c;
        }
    }
}
