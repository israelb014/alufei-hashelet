using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Alufei
{
    /// The toy-tech world kit, built in code: glossy white plastic, brushed metal, glowing LED strips, circuit floors,
    /// rounded white planters with real grass and flowers, little gadgets and screens, rounded walls, LED arches,
    /// striped soft bumpers and the dark glowing sky inside the stages.
    public static class Tech
    {
        public static readonly Color White = Ui.Hex("#F3F5FA"), Grey = Ui.Hex("#D9DEE8"), MetalC = Ui.Hex("#B9C0CC"), Dark = Ui.Hex("#151A26"),
            ScreenC = Ui.Hex("#0B1020"), Teal = Ui.Hex("#38F3E4"), Blue = Ui.Hex("#3D9BFF");
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        public static Material Plastic => Toy.Mat(White, .9f);
        public static Material Metal => Toy.Mat(MetalC, .72f, 0, .85f);
        public static Material Led(Color c, float k = 3f) => Toy.Mat(c, .5f, k);

        /// A floor or path: base colour, glossy, with glowing circuit traces (texture Art/circuit) in `line`.
        public static Material Circuit(Color baseC, Color line, float glow, float smooth = .78f, float tiles = 1)
        {
            string key = "circ" + ColorUtility.ToHtmlStringRGB(baseC) + ColorUtility.ToHtmlStringRGB(line) + glow + smooth + "_" + tiles;
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Resources.Load<Material>("Materials/LitEmit")) { name = key };
            m.SetColor("_BaseColor", baseC);
            m.SetFloat("_Smoothness", smooth);
            var tex = Resources.Load<Texture2D>("Art/circuit");
            m.SetTexture("_EmissionMap", tex);
            m.SetTextureScale("_BaseMap", Vector2.one * tiles);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", line * glow);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            mats[key] = m;
            return m;
        }

        /// Glossy translucent balloon skin, some with a faint circuit pattern glowing in it.
        public static Material Balloon(Color c, bool circuit)
        {
            string key = "bal" + ColorUtility.ToHtmlStringRGB(c) + circuit;
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Resources.Load<Material>("Materials/LitTrans")) { name = key };
            m.SetColor("_BaseColor", c.A(.86f));
            m.SetFloat("_Smoothness", .96f);
            m.EnableKeyword("_EMISSION");
            if (circuit) { m.SetTexture("_EmissionMap", Resources.Load<Texture2D>("Art/circuit")); m.SetColor("_EmissionColor", Color.Lerp(c, Color.white, .5f) * 1.4f); }
            else m.SetColor("_EmissionColor", c * .18f);
            mats[key] = m;
            return m;
        }

        // ---------------------------------------------------------------- meshes
        /// A lathe: a profile (radius, height) turned round the Y axis, with normals and lightmap coordinates.
        public static Mesh Lathe(string key, Vector2[] profile, int seg = 40)
        {
            if (meshes.TryGetValue(key, out var m) && m != null) return m;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int n = profile.Length;
            float total = 0; var acc = new float[n];
            for (int i = 1; i < n; i++) { total += Vector2.Distance(profile[i], profile[i - 1]); acc[i] = total; }
            for (int s = 0; s <= seg; s++)
            {
                float a = s * Mathf.PI * 2 / seg;
                for (int i = 0; i < n; i++)
                {
                    v.Add(new Vector3(Mathf.Cos(a) * profile[i].x, profile[i].y, Mathf.Sin(a) * profile[i].x));
                    uv.Add(new Vector2(s / (float)seg, acc[i] / Mathf.Max(.001f, total)));
                }
            }
            for (int s = 0; s < seg; s++)
                for (int i = 0; i + 1 < n; i++)
                {
                    int a0 = s * n + i, b0 = (s + 1) * n + i;
                    t.AddRange(new[] { a0, a0 + 1, b0, b0, a0 + 1, b0 + 1 });
                }
            m = new Mesh { name = key };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            // the seam: average the normals of the first and last ring so it does not show
            var nr = m.normals;
            for (int i = 0; i < n; i++) { var avg = (nr[i] + nr[seg * n + i]).normalized; nr[i] = avg; nr[seg * n + i] = avg; }
            m.normals = nr;
            meshes[key] = m;
            return m;
        }

        static Vector2[] Rounded(float r, float h, float bevel, int steps = 5, bool top = true)
        {
            // a disc base, a rounded bottom edge, the side, a rounded top edge, the top
            var p = new List<Vector2> { new Vector2(0, 0) };
            for (int i = 0; i <= steps; i++) { float a = -Mathf.PI / 2 + i * Mathf.PI / 2 / steps; p.Add(new Vector2(r - bevel + Mathf.Cos(a) * bevel, bevel + Mathf.Sin(a) * bevel)); }
            for (int i = 0; i <= steps; i++) { float a = i * Mathf.PI / 2 / steps; p.Add(new Vector2(r - bevel + Mathf.Cos(a) * bevel, h - bevel + Mathf.Sin(a) * bevel)); }
            if (top) p.Add(new Vector2(0, h));
            return p.ToArray();
        }

        /// A unit cylinder with soft rounded edges (radius .5, height 1).
        public static Mesh RoundCyl() => Lathe("rcyl", Rounded(.5f, 1, .12f));
        /// A ring: the rim of a planter, a glowing hoop.
        public static Mesh Torus(float R = .5f, float r = .06f, int seg = 48)
        {
            var prof = new Vector2[13];
            for (int i = 0; i < 13; i++) { float a = i * Mathf.PI * 2 / 12; prof[i] = new Vector2(R + Mathf.Cos(a) * r, Mathf.Sin(a) * r); }
            return Lathe("torus" + R + "_" + r, prof, seg);
        }

        /// A tube along a path (the striped bumpers along the track), v running along the length in metres.
        public static Mesh Tube(IList<Vector3> pts, float radius, float y, bool closed, float uvPerMetre)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            const int ring = 10;
            int n = pts.Count;
            float dist = 0;
            for (int i = 0; i <= (closed ? n : n - 1); i++)
            {
                int k = i % n;
                var prev = pts[closed ? (k - 1 + n) % n : Mathf.Max(0, k - 1)]; var next = pts[closed ? (k + 1) % n : Mathf.Min(n - 1, k + 1)];
                var dir = next - prev; dir.y = 0; dir.Normalize();
                var side = new Vector3(dir.z, 0, -dir.x);
                if (i > 0) dist += Vector3.Distance(pts[k], pts[(i - 1) % n]);
                for (int j = 0; j <= ring; j++)
                {
                    float a = j * Mathf.PI * 2 / ring;
                    var o = side * Mathf.Cos(a) * radius + Vector3.up * Mathf.Sin(a) * radius * .8f;
                    v.Add(pts[k] + Vector3.up * y + o);
                    uv.Add(new Vector2(j / (float)ring, dist * uvPerMetre));
                }
            }
            int rows = v.Count / (ring + 1);
            for (int i = 0; i + 1 < rows; i++)
                for (int j = 0; j < ring; j++)
                {
                    int a = i * (ring + 1) + j, b = a + ring + 1;
                    t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
            var m = new Mesh { name = "tube", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// Points offset sideways from a path (left negative, right positive).
        public static List<Vector3> Offset(IList<Vector3> pts, float off, bool closed = false)
        {
            var l = new List<Vector3>(pts.Count);
            int n = pts.Count;
            for (int i = 0; i < n; i++)
            {
                var prev = pts[closed ? (i - 1 + n) % n : Mathf.Max(0, i - 1)]; var next = pts[closed ? (i + 1) % n : Mathf.Min(n - 1, i + 1)];
                var d = next - prev; d.y = 0; d.Normalize();
                l.Add(pts[i] + new Vector3(d.z, 0, -d.x) * off);
            }
            return l;
        }

        /// A half ring standing up: an LED arch to drive or walk through, radius 1 in the XY plane.
        public static Mesh ArchMesh()
        {
            if (meshes.TryGetValue("arch", out var m) && m != null) return m;
            var v = new List<Vector3>(); var t = new List<int>();
            int seg = 40, ring = 10; float r = .07f;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI / seg;
                var c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                for (int j = 0; j <= ring; j++)
                {
                    float b = j * Mathf.PI * 2 / ring;
                    v.Add(c + c * Mathf.Cos(b) * r + Vector3.forward * Mathf.Sin(b) * r * 1.6f);
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < ring; j++) { int a = i * (ring + 1) + j, b = a + ring + 1; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            m = new Mesh { name = "arch" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            meshes["arch"] = m;
            return m;
        }

        /// The inside of a dome (normals pointing in), radius 1, from the ground up.
        public static Mesh DomeMesh()
        {
            if (meshes.TryGetValue("dome", out var m) && m != null) return m;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int seg = 64, rows = 20;
            for (int r = 0; r <= rows; r++)
                for (int s = 0; s <= seg; s++)
                {
                    float el = r * Mathf.PI / 2 / rows, a = s * Mathf.PI * 2 / seg;
                    v.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(a) * Mathf.Cos(el)));
                    uv.Add(new Vector2(s / (float)seg * 8, r / (float)rows * 2));
                }
            for (int r = 0; r < rows; r++)
                for (int s = 0; s < seg; s++) { int a = r * (seg + 1) + s, b = a + seg + 1; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            m = new Mesh { name = "dome" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals();
            var nr = m.normals; for (int i = 0; i < nr.Length; i++) nr[i] = -nr[i]; m.normals = nr;
            var tr = m.triangles; for (int i = 0; i < tr.Length; i += 3) { int k = tr[i + 1]; tr[i + 1] = tr[i + 2]; tr[i + 2] = k; } m.triangles = tr;
            m.RecalculateBounds();
            meshes["dome"] = m;
            return m;
        }

        // ---------------------------------------------------------------- pieces
        static Transform Group(Transform parent, string name, Vector3 pos, float yaw = 0)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false); g.localPosition = pos; g.localRotation = Quaternion.Euler(0, yaw, 0);
            return g;
        }

        static GameObject Piece(Transform p, Mesh mesh, Material m, Vector3 pos, Vector3 scale, Vector3 euler = default, bool shadows = true)
        {
            var go = Toy.Part(p, mesh, Color.white, pos, scale, euler, .5f, 0, shadows);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static readonly string[] grasses = { "quat/Grass_1", "quat/Grass_2", "quat/Grass_3" };
        static readonly string[] flowers = { "plat/flowers", "plat/flowers-tall", "fair/flowers" };

        /// A rounded white planter full of real grass and flowers, with a glowing ring round it. r = radius.
        public static Transform Planter(Transform world, Vector3 pos, float r, Color led, bool tall = false)
        {
            var g = Group(Toy.Decor(world), "planter", pos, pos.x * 37 % 360);
            float h = tall ? .9f : .55f;
            Piece(g, RoundCyl(), Plastic, Vector3.zero, new Vector3(r * 2, h, r * 2));
            Piece(g, Torus(.5f, .025f), Led(led, 2.6f), new Vector3(0, h * .42f, 0), new Vector3(r * 2.02f, 1, r * 2.02f), default, false);
            Piece(g, Toy.DiscMesh(), Toy.Mat(Ui.Hex("#4E8F2C"), .1f), new Vector3(0, h - .03f, 0), new Vector3(r * 1.8f, 1, r * 1.8f), default, false);
            int tufts = Mathf.Clamp(Mathf.RoundToInt(r * r * 3), 2, 9);
            for (int i = 0; i < tufts; i++)
            {
                float a = i * 2.4f + pos.z, d = r * .55f * Mathf.Sqrt((i + .5f) / tufts);
                var at = new Vector3(Mathf.Cos(a) * d, h - .03f, Mathf.Sin(a) * d);
                Models.Fit(grasses[i % 3], g, at, .45f + r * .12f, a * 57, false, .02f);
                if (i % 2 == 0) Models.FitLength(flowers[(i / 2) % 3], g, at + new Vector3(.15f, 0, .1f), .55f + r * .1f, a * 91, false, .02f);
            }
            return g;
        }

        /// A potted round tree in a tall white pot: the tall green shapes that frame the garden.
        public static Transform PotTree(Transform world, Vector3 pos, float size, Color led)
        {
            var g = Group(Toy.Decor(world), "potTree", pos, pos.x * 53 % 360);
            Piece(g, RoundCyl(), Plastic, Vector3.zero, new Vector3(size * 1.1f, size * .55f, size * 1.1f));
            Piece(g, Torus(.5f, .03f), Led(led, 2.4f), new Vector3(0, size * .4f, 0), new Vector3(size * 1.12f, 1, size * 1.12f), default, false);
            Models.Fit(size > 1.9f ? "quat/Tree" : "quat/Tree_Fruit", g, new Vector3(0, size * .5f, 0), size * 2.4f, pos.z * 31, true, .02f);
            return g;
        }

        /// A little machine: a white rounded box with a dark screen showing glowing bars, or a tall tower of lights.
        public static Transform Gadget(Transform world, Vector3 pos, float yaw, int kind, Color accent, float scale = 1)
        {
            var g = Group(Toy.Decor(world), "gadget", pos, yaw);
            g.localScale = Vector3.one * scale;
            switch (kind % 4)
            {
                case 0:   // a console with a slanted screen
                    Toy.Block(g, White, new Vector3(0, .45f, 0), new Vector3(1.3f, .9f, .9f), 0, .18f);
                    var scr = Toy.Block(g, ScreenC, new Vector3(0, .98f, .05f), new Vector3(1.1f, .08f, .62f), 0, .04f);
                    scr.transform.localRotation = Quaternion.Euler(-28, 0, 0);
                    scr.GetComponent<MeshRenderer>().sharedMaterial = Toy.Mat(ScreenC, .95f);
                    for (int i = 0; i < 3; i++) Piece(g, Toy.Prim(PrimitiveType.Cube), Led(i == 1 ? Teal : accent, 2.2f), new Vector3(-.25f + i * .22f, 1.03f + i * .015f, .05f - i * .04f), new Vector3(.14f, .02f, .3f - i * .06f), new Vector3(-28, 0, 0), false);
                    Piece(g, Toy.Prim(PrimitiveType.Cube), Led(accent, 2.6f), new Vector3(0, .2f, -.46f), new Vector3(1.0f, .06f, .02f), default, false);
                    break;
                case 1:   // a tower with rings of light
                    Piece(g, RoundCyl(), Plastic, Vector3.zero, new Vector3(.7f, 2.2f, .7f));
                    for (int i = 0; i < 3; i++) Piece(g, Torus(.5f, .04f), Led(accent, 2.8f), new Vector3(0, .6f + i * .55f, 0), new Vector3(.72f, 1, .72f), default, false);
                    Piece(g, Toy.Prim(PrimitiveType.Sphere), Led(Teal, 3f), new Vector3(0, 2.32f, 0), Vector3.one * .3f, default, false);
                    break;
                case 2:   // a screen on a stand
                    Piece(g, RoundCyl(), Metal, Vector3.zero, new Vector3(.18f, 1.1f, .18f));
                    Toy.Block(g, White, new Vector3(0, 1.45f, 0), new Vector3(1.5f, 1.0f, .18f), 0, .12f);
                    Piece(g, Toy.RoundBox(.1f), Toy.Mat(ScreenC, .96f), new Vector3(0, 1.45f, -.06f), new Vector3(1.3f, .8f, .1f));
                    Piece(g, Toy.Prim(PrimitiveType.Cube), Led(accent, 2.4f), new Vector3(-.2f, 1.6f, -.115f), new Vector3(.7f, .08f, .01f), default, false);
                    Piece(g, Toy.Prim(PrimitiveType.Cube), Led(Teal, 2.4f), new Vector3(.1f, 1.42f, -.115f), new Vector3(.9f, .06f, .01f), default, false);
                    Piece(g, Toy.Prim(PrimitiveType.Cube), Led(Ui.Hex("#FFB347"), 2.4f), new Vector3(-.3f, 1.26f, -.115f), new Vector3(.5f, .06f, .01f), default, false);
                    break;
                default:  // a little rounded box with a glowing button and a cable
                    Toy.Block(g, White, new Vector3(0, .3f, 0), new Vector3(.7f, .6f, .6f), 0, .2f);
                    Piece(g, Toy.Prim(PrimitiveType.Sphere), Led(accent, 3f), new Vector3(0, .62f, 0), new Vector3(.22f, .1f, .22f), default, false);
                    Piece(g, Toy.Prim(PrimitiveType.Cube), Led(Teal, 2.2f), new Vector3(0, .35f, -.305f), new Vector3(.4f, .08f, .01f), default, false);
                    var cable = new List<Vector3>(); for (int i = 0; i <= 8; i++) cable.Add(new Vector3(.35f + i * .12f, 0, Mathf.Sin(i * .8f) * .2f));
                    Piece(g, Tube(cable, .035f, .04f, false, 1), Toy.Mat(Ui.Hex("#2B3040"), .6f), Vector3.zero, Vector3.one, default, false);
                    break;
            }
            return g;
        }

        /// A rounded white wall with a glowing strip along its top (maze walls, low edges).
        public static void Wall(Transform world, Vector3 baseCenter, Vector3 size, Color led)
        {
            var g = Group(Toy.Decor(world), "wall", baseCenter);
            Toy.Block(g, White, new Vector3(0, size.y / 2, 0), size, 0, Mathf.Min(.3f, Mathf.Min(size.x, size.z) * .45f));
            bool alongX = size.x > size.z;
            var strip = alongX ? new Vector3(size.x - .3f, .07f, .1f) : new Vector3(.1f, .07f, size.z - .3f);
            foreach (float s in new[] { -1f, 1f })
            {
                var off = alongX ? new Vector3(0, size.y * .72f, s * (size.z / 2 + .005f)) : new Vector3(s * (size.x / 2 + .005f), size.y * .72f, 0);
                Piece(g, Toy.Prim(PrimitiveType.Cube), Led(led, 2.6f), off, strip, default, false);
            }
            Toy.Block(g, MetalC, new Vector3(0, .06f, 0), size + new Vector3(.08f, -size.y + .12f, .08f), 0, .04f).GetComponent<MeshRenderer>().sharedMaterial = Metal;
        }

        /// A short white post with a glowing cap (fences along a path, corner markers).
        public static void Post(Transform world, Vector3 pos, float yaw, Color led, float length = 2.45f)
        {
            var g = Group(Toy.Decor(world), "rail", pos, yaw);
            Toy.Block(g, White, new Vector3(0, .32f, 0), new Vector3(length - .15f, .5f, .3f), 0, .14f);
            Piece(g, Toy.Prim(PrimitiveType.Cube), Led(led, 2.8f), new Vector3(0, .6f, 0), new Vector3(length - .35f, .06f, .12f), default, false);
        }

        /// A lamp: a metal pole with a glowing ball (corner markers, the edge of the fair).
        public static void Lamp(Transform world, Vector3 pos, float height, Color led)
        {
            var g = Group(Toy.Decor(world), "lamp", pos);
            Piece(g, RoundCyl(), Plastic, Vector3.zero, new Vector3(.5f, .3f, .5f));
            Piece(g, RoundCyl(), Metal, Vector3.zero, new Vector3(.14f, height, .14f));
            Piece(g, Toy.Prim(PrimitiveType.Sphere), Led(led, 3.4f), new Vector3(0, height + .2f, 0), Vector3.one * .5f, default, false);
            Piece(g, Torus(.5f, .05f), Plastic, new Vector3(0, height, 0), new Vector3(.5f, 1, .5f));
        }

        /// A glowing arch to go through. width = inside span.
        public static Transform Arch(Transform world, Vector3 pos, float yaw, float width, Color led, Color led2)
        {
            var g = Group(Toy.Decor(world), "arch", pos, yaw);
            float r = width / 2;
            Piece(g, ArchMesh(), Plastic, Vector3.zero, new Vector3(r + .35f, r * .9f + .35f, 3.2f));
            Piece(g, ArchMesh(), Led(led, 3.2f), new Vector3(0, 0, -.2f), new Vector3(r, r * .9f, 2.2f), default, false);
            Piece(g, ArchMesh(), Led(led2, 2.6f), new Vector3(0, 0, .2f), new Vector3(r + .12f, r * .9f + .12f, 1.6f), default, false);
            foreach (float s in new[] { -1f, 1f }) Piece(g, RoundCyl(), Plastic, new Vector3(s * (r + .15f), 0, 0), new Vector3(1.2f, .5f, 1.2f));
            return g;
        }

        /// A tall rounded building of the toy-tech town: windows of light, rings of LEDs and a screen.
        public static void Tower(Transform world, Vector3 pos, float yaw, float h, Color accent)
        {
            var g = Group(Toy.Decor(world), "tower", pos, yaw);
            float w = h * .45f;
            Toy.Block(g, White, new Vector3(0, h / 2, 0), new Vector3(w, h, w * .8f), 0, w * .3f);
            Toy.Block(g, Grey, new Vector3(0, h + .4f, 0), new Vector3(w * .7f, .8f, w * .55f), 0, .3f);
            Piece(g, Toy.Prim(PrimitiveType.Sphere), Led(accent, 3f), new Vector3(0, h + 1.1f, 0), Vector3.one * .6f, default, false);
            for (int i = 0; i < Mathf.FloorToInt(h / 2.2f) - 1; i++)
                for (int k = -1; k <= 1; k++)
                    Piece(g, Toy.RoundBox(.2f), Led(i % 2 == 0 ? Ui.Hex("#BFE6FF") : accent, 1.6f), new Vector3(k * w * .28f, 1.6f + i * 2.2f, -w * .4f - .01f), new Vector3(w * .18f, .9f, .06f), default, false);
            Piece(g, Toy.Prim(PrimitiveType.Cube), Led(accent, 2.6f), new Vector3(0, .5f, -w * .4f - .02f), new Vector3(w * .85f, .1f, .02f), default, false);
        }

        /// A glowing orb floating high up (replaces the clouds of the sunny worlds).
        public static void Orb(Transform world, Vector3 pos, float size, Color c)
        {
            var go = Piece(Toy.Decor(world), Toy.Prim(PrimitiveType.Sphere), Led(c, 2.2f), pos, Vector3.one * size, default, false);
            go.name = "orb";
        }

        /// The treasure: a white rounded box with an orange lid and a glowing seam.
        public static void Chest(Transform lid)
        {
            Toy.Block(lid, White, new Vector3(0, .45f, 0), new Vector3(2.0f, .9f, 1.3f), 0, .22f);
            Toy.Block(lid, RobotKit.Panel, new Vector3(0, 1.05f, 0), new Vector3(2.1f, .4f, 1.4f), 0, .18f);
            Piece(lid, Toy.Prim(PrimitiveType.Cube), Led(Ui.Gold, 3.4f), new Vector3(0, .88f, 0), new Vector3(2.04f, .07f, 1.34f), default, false);
            Piece(lid, Toy.Prim(PrimitiveType.Sphere), Led(Teal, 3f), new Vector3(0, .62f, -.66f), new Vector3(.3f, .3f, .08f), default, false);
        }

        // ---------------------------------------------------------------- environment
        /// The look inside a stage: the dark tech panorama tinted in the world's colour as sky, ambient light from a
        /// soft three-colour gradient, a dark tinted haze in the distance and a soft white key light.
        public static Light Environment(Transform world, Color tint, Color skyAmb, Color equator, Color groundAmb, Color fog, float fogStart, float fogEnd, Vector3 sun, float sunIntensity = 1.15f)
        {
            var sky = new Material(Resources.Load<Material>("Materials/TechSky")) { name = "TechSky_" + ColorUtility.ToHtmlStringRGB(tint) };
            sky.SetColor("_Tint", tint);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyAmb;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = groundAmb;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            var lgo = new GameObject("Sun");
            lgo.transform.SetParent(world, false);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = Ui.Hex("#FFF4E6");
            l.intensity = sunIntensity;
            l.shadows = Quality.High ? LightShadows.Soft : LightShadows.Hard;
            l.shadowStrength = .55f;
            l.shadowBias = .04f; l.shadowNormalBias = .3f;
            l.cullingMask = ~((1 << MirrorPad.Layer) | (1 << RobotView.Layer));
            lgo.transform.rotation = Quaternion.Euler(sun);
            RenderSettings.sun = l;
            return l;
        }

        /// Dust motes floating softly in the light round the camera.
        public static void Dust(Transform cam, Color c, int count = 60)
        {
            var go = new GameObject("dust");
            go.transform.SetParent(cam, false);
            go.transform.localPosition = new Vector3(0, 0, 6);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.prewarm = true;
            main.startLifetime = 7; main.startSpeed = .12f; main.startSize = new ParticleSystem.MinMaxCurve(.03f, .08f);
            main.startColor = c; main.maxParticles = count; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = count / 7f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(14, 7, 10);
            var noise = ps.noise; noise.enabled = true; noise.strength = .15f; noise.frequency = .3f;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .3f), new GradientAlphaKey(1, .7f), new GradientAlphaKey(0, 1) });
            fade.color = gr;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var m = new Material(Resources.Load<Material>("Materials/Particle"));
            m.SetTexture("_BaseMap", Resources.Load<Texture2D>("Art/glow"));
            m.SetInt("_DstBlend", (int)BlendMode.One);
            r.sharedMaterial = m;
            go.layer = 0;
            ps.Play();
        }
    }
}
