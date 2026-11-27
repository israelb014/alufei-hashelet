using System.Collections.Generic;
using UnityEngine;

namespace Alufei
{
    /// Walking track: a cozy garden, a round little character seen from behind, big stars to collect.
    public class Garden : World
    {
        public const string TurnCorner = "בפינה, סובבו עם האגודל הימני";
        public const string ToChest = "עכשיו לכו אל התיבה!";

        Transform pip, bodyT, headT, footL, footR, armL, armR;
        Vector3 pos;
        float facing, walkPhase, speedNow;
        float camYaw, camPitch = 20;
        Vector3 camPos;
        readonly List<Transform> stars = new List<Transform>();
        readonly List<Vector3> route = new List<Vector3>();
        readonly List<Vector3> pathPts = new List<Vector3>();
        readonly List<Vector3> corners = new List<Vector3>();
        readonly List<(Vector3 c, float r)> circles = new List<(Vector3, float)>();
        readonly List<Bounds> boxes = new List<Bounds>();
        readonly List<(Transform t, float age)> flying = new List<(Transform, float)>();
        float bound = 40;
        Transform chest, chestLid;
        bool chestOpen;
        int routeIndex;
        int Stage => def.index;

        static readonly Color Grass = Ui.Hex("#8FD16E"), Grass2 = Ui.Hex("#A5DC7E"), PathC = Ui.Hex("#F3D9A8");
        static readonly Color[] FlowerC = { Ui.Hex("#FF7EB6"), Ui.Hex("#FFD166"), Ui.Hex("#9B8CFF"), Ui.Hex("#FF8C6B"), Ui.Hex("#7FD3FF") };

        public override void Build()
        {
            var sun = Toy.Environment(Ui.Hex("#9ED8FF"), Ui.Hex("#D9F0FF"), Ui.Hex("#7FBF5A"), Ui.Hex("#DDF1FF"), 35, 110, new Vector3(50, -35, 0));
            sun.transform.SetParent(transform, false);
            Toy.Part(transform, Toy.Prim(PrimitiveType.Cylinder), Grass, new Vector3(0, -.05f, 30), new Vector3(140, .05f, 140), default, .05f);
            var rnd = new System.Random(10 + Stage);
            for (int i = 0; i < 40; i++)
                Toy.Ball(transform, Grass2, new Vector3((float)rnd.NextDouble() * 120 - 60, -.08f, (float)rnd.NextDouble() * 120 - 30), new Vector3(6, .2f, 4), .05f).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < 8; i++) Toy.Cloud(transform, new Vector3(-60 + i * 17, 30 + (i % 3) * 4, 80 + (i % 2) * 20), 4 + (i % 3));

            switch (Stage)
            {
                case 0: StraightPath(); break;
                case 1: Lawn(); break;
                case 2: Winding(); break;
                case 3: Bushes(); break;
                case 4: LookAround(); break;
                case 5: Corners(new[] { (0, 14f), (1, 12f), (0, 12f), (-1, 14f), (0, 12f) }, 10); break;
                case 6: Corners(new[] { (0, 12f), (-1, 12f), (0, 12f), (1, 16f), (0, 10f), (-1, 10f), (0, 12f) }, 12); break;
                default: Maze(); break;
            }
            Decorate(rnd);
            MakePip();
            camYaw = facing;
            if (Stage == 4) camPitch = 10;
            camPos = pos + Quaternion.Euler(camPitch, camYaw, 0) * new Vector3(0, 0, -7.5f) + Vector3.up * 1.4f;
            need = Stage == 0 ? new Need(Part.LS, Hint.LeftUp, Stages.WalkForward)
                : Stage == 4 ? new Need(Part.RS, Hint.RightAny, Stages.Look)
                : Stage >= 5 ? new Need(Part.LS | Part.RS, Hint.WalkLook, def.intro)
                : new Need(Part.LS, Hint.LeftAny, def.intro);
        }

        // ---------------------------------------------------------------- stage layouts
        void StraightPath()
        {
            for (int z = 0; z <= 40; z += 2) pathPts.Add(new Vector3(0, 0, z));
            DrawPath(4.5f);
            for (int i = 0; i < 5; i++) Star(new Vector3(0, 0, 6 + i * 6));
            route.Add(new Vector3(0, 0, 36));
            for (int z = -2; z <= 40; z += 3) { Post(new Vector3(-3.4f, 0, z)); Post(new Vector3(3.4f, 0, z)); }
            Toy.Block(transform, Ui.Hex("#F6E7CF"), new Vector3(-3.4f, .55f, 19), new Vector3(.2f, .18f, 42), 0, .05f);
            Toy.Block(transform, Ui.Hex("#F6E7CF"), new Vector3(3.4f, .55f, 19), new Vector3(.2f, .18f, 42), 0, .05f);
            // a friendly gate at the end
            Toy.Block(transform, Ui.Hex("#F6E7CF"), new Vector3(-2.2f, 1.2f, 40), new Vector3(.6f, 2.4f, .6f));
            Toy.Block(transform, Ui.Hex("#F6E7CF"), new Vector3(2.2f, 1.2f, 40), new Vector3(.6f, 2.4f, .6f));
            Toy.Block(transform, Ui.Hex("#E9C99A"), new Vector3(0, 1, 40.2f), new Vector3(3.8f, 1.8f, .25f));
            Toy.Ball(transform, Ui.Hex("#F6E7CF"), new Vector3(-2.2f, 2.6f, 40), .7f); Toy.Ball(transform, Ui.Hex("#F6E7CF"), new Vector3(2.2f, 2.6f, 40), .7f);
            boxes.Add(new Bounds(new Vector3(0, 0, 40.5f), new Vector3(8, 4, 1)));
            bound = 60;
        }

        void Lawn()
        {
            var at = new[] { new Vector3(0, 0, 6), new Vector3(5, 0, 9), new Vector3(8, 0, 3), new Vector3(5, 0, -4), new Vector3(-2, 0, -6), new Vector3(-7, 0, -2), new Vector3(-8, 0, 6), new Vector3(-3, 0, 11) };
            foreach (var p in at) { Star(p); route.Add(p); }
            bound = 16;
            Ring(16);
        }

        void Winding()
        {
            for (float z = 0; z <= 82; z += 1.5f) pathPts.Add(new Vector3(6 * Mathf.Sin(z / 9f), 0, z));
            DrawPath(5f);
            for (int i = 0; i < 10; i++) { var p = PathAt(7 + i * 7.3f); Star(p); }
            foreach (var p in pathPts) if (p.z > 1) route.Add(p);
            bound = 90;
        }

        void Bushes()
        {
            var prev = Vector3.zero;
            for (int i = 0; i < 10; i++)
            {
                var p = new Vector3(i % 2 == 0 ? 4 : -4, 0, 8 + i * 7);
                var mid = (prev + p) / 2;
                var bushC = Ui.Hex("#5DB85B");
                Toy.Bush(transform, mid, 1.7f, bushC, FlowerC[i % FlowerC.Length]);
                circles.Add((mid, 1.5f));
                var side = Vector3.Cross(Vector3.up, (p - prev).normalized);
                route.Add(mid + side * (i % 2 == 0 ? 3.2f : -3.2f));
                route.Add(p);
                Star(p);
                prev = p;
            }
            bound = 90;
        }

        void LookAround()
        {
            float[] yaws = { 40, 95, 150, -150, -95, -40, 180, 70 };
            for (int i = 0; i < yaws.Length; i++)
            {
                var d = Quaternion.Euler(0, yaws[i], 0) * Vector3.forward;
                var s = Star(d * 8 + Vector3.up * 2.1f);
                s.gameObject.SetActive(i == 0);
            }
            Ring(14);
            bound = 3;
        }

        void Corners((int dir, float len)[] segs, int count)
        {
            // dir: 0 forward (+z), 1 right (+x), -1 left (-x)
            var p = Vector3.zero;
            pathPts.Add(p);
            foreach (var (dir, len) in segs)
            {
                var d = dir == 0 ? Vector3.forward : dir == 1 ? Vector3.right : Vector3.left;
                for (float k = 1.5f; k <= len + .01f; k += 1.5f) pathPts.Add(p + d * k);
                p += d * len;
                corners.Add(p);
            }
            corners.RemoveAt(corners.Count - 1);
            DrawPath(4.6f, false);
            float total = PathLength();
            for (int i = 0; i < count; i++) Star(PathAt(5 + i * (total - 7) / count));
            route.AddRange(pathPts);
            // corner markers: tall glowing posts and a floor arrow pointing the new way
            for (int i = 0; i < corners.Count; i++)
            {
                var c = corners[i];
                var next = Dir(segs[i + 1].dir);
                Toy.Part(transform, Toy.Prim(PrimitiveType.Cylinder), Ui.Hex("#FFB547"), c + new Vector3(-2.6f, 1, 2.6f), new Vector3(.3f, 1f, .3f));
                Toy.Ball(transform, Ui.Hex("#FFD166"), c + new Vector3(-2.6f, 2.1f, 2.6f), .6f, .6f);
                Fx3D.Glow(transform, c + new Vector3(-2.6f, 2.1f, 2.6f), 2.4f, Ui.Hex("#FFD166").A(.8f));
                var arrow = new GameObject("floorArrow").transform; arrow.SetParent(transform, false);
                arrow.localPosition = c + Vector3.up * .06f;
                arrow.localRotation = Quaternion.LookRotation(next);
                Toy.Block(arrow, Ui.Hex("#FFFFFF"), new Vector3(0, 0, -.4f), new Vector3(.7f, .05f, 1.6f), 0, .02f);
                Toy.Block(arrow, Ui.Hex("#FFFFFF"), new Vector3(-.45f, 0, .55f), new Vector3(.45f, .05f, 1.2f), 40, .02f);
                Toy.Block(arrow, Ui.Hex("#FFFFFF"), new Vector3(.45f, 0, .55f), new Vector3(.45f, .05f, 1.2f), -40, .02f);
            }
            // hedges on both sides keep the route clear
            bound = 120;
            for (int i = 0; i < pathPts.Count; i += 2)
            {
                var a = pathPts[i];
                var d = (pathPts[Mathf.Min(pathPts.Count - 1, i + 1)] - pathPts[Mathf.Max(0, i - 1)]).normalized;
                var side = new Vector3(d.z, 0, -d.x);
                foreach (float s in new[] { -1f, 1f })
                {
                    var b = a + side * s * 4.2f;
                    bool clear = true;
                    foreach (var q in pathPts) if ((q - b).sqrMagnitude < 3.6f * 3.6f) { clear = false; break; }
                    if (!clear) continue;
                    Toy.Bush(transform, b, 1.3f, Ui.Hex("#4FA94F"), i % 6 == 0 ? FlowerC[(i / 6) % FlowerC.Length] : (Color?)null);
                    circles.Add((b, 1.2f));
                }
            }
        }

        static Vector3 Dir(int d) => d == 0 ? Vector3.forward : d == 1 ? Vector3.right : Vector3.left;

        const int MN = 5;
        const float Cell = 6.5f;

        void Maze()
        {
            var rnd = new System.Random(7);
            // walls[x,y,0] east wall of cell, [x,y,1] north wall
            var east = new bool[MN, MN]; var north = new bool[MN, MN];
            for (int x = 0; x < MN; x++) for (int y = 0; y < MN; y++) { east[x, y] = true; north[x, y] = true; }
            var seen = new bool[MN, MN];
            var stack = new Stack<Vector2Int>();
            stack.Push(new Vector2Int(MN / 2, 0)); seen[MN / 2, 0] = true;
            while (stack.Count > 0)
            {
                var c = stack.Peek();
                var opts = new List<Vector2Int>();
                foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                {
                    var n = c + d;
                    if (n.x >= 0 && n.y >= 0 && n.x < MN && n.y < MN && !seen[n.x, n.y]) opts.Add(n);
                }
                if (opts.Count == 0) { stack.Pop(); continue; }
                var nx = opts[rnd.Next(opts.Count)];
                Open(east, north, c, nx);
                seen[nx.x, nx.y] = true;
                stack.Push(nx);
            }
            // a few loops so it stays friendly
            for (int k = 0; k < 6; k++)
            {
                int x = rnd.Next(MN - 1), y = rnd.Next(MN - 1);
                if (rnd.Next(2) == 0) east[x, y] = false; else north[x, y] = false;
            }
            Vector3 C(int x, int y) => new Vector3((x - MN / 2) * Cell, 0, y * Cell + 3);
            var hedge = Ui.Hex("#4FA94F");
            void Wall(Vector3 a, Vector3 size)
            {
                Toy.Block(transform, hedge, a + Vector3.up * size.y / 2, size, 0, .45f);
                boxes.Add(new Bounds(a + Vector3.up * size.y / 2, size + new Vector3(.9f, 0, .9f)));
            }
            float h = 1.5f, th = 1.1f;
            for (int x = 0; x < MN; x++)
                for (int y = 0; y < MN; y++)
                {
                    var c = C(x, y);
                    if (x < MN - 1 && east[x, y]) Wall(c + new Vector3(Cell / 2, 0, 0), new Vector3(th, h, Cell + th));
                    if (y < MN - 1 && north[x, y]) Wall(c + new Vector3(0, 0, Cell / 2), new Vector3(Cell + th, h, th));
                }
            float half = MN * Cell / 2;
            Vector3 mid = C(MN / 2, 0) + new Vector3(0, 0, (MN - 1) * Cell / 2);
            Wall(mid + new Vector3(-half, 0, 0), new Vector3(th, h, MN * Cell + th));
            Wall(mid + new Vector3(half, 0, 0), new Vector3(th, h, MN * Cell + th));
            Wall(mid + new Vector3(0, 0, half), new Vector3(MN * Cell + th, h, th));
            // the entrance side is open, with a low fence behind the start
            for (int x = 0; x < MN; x++) if (x != MN / 2) Wall(C(x, 0) + new Vector3(0, 0, -Cell / 2), new Vector3(Cell + th, h, th));
            boxes.Add(new Bounds(C(MN / 2, 0) + new Vector3(0, 0, -Cell / 2 - .6f), new Vector3(Cell, 3, 1)));

            // neighbours through open walls, for placing things and for the bot
            List<Vector2Int> Next(Vector2Int c)
            {
                var l = new List<Vector2Int>();
                if (c.x < MN - 1 && !east[c.x, c.y]) l.Add(c + Vector2Int.right);
                if (c.x > 0 && !east[c.x - 1, c.y]) l.Add(c + Vector2Int.left);
                if (c.y < MN - 1 && !north[c.x, c.y]) l.Add(c + Vector2Int.up);
                if (c.y > 0 && !north[c.x, c.y - 1]) l.Add(c + Vector2Int.down);
                return l;
            }
            Dictionary<Vector2Int, Vector2Int> Bfs(Vector2Int from)
            {
                var prev = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
                var q = new Queue<Vector2Int>(); q.Enqueue(from);
                while (q.Count > 0) { var c = q.Dequeue(); foreach (var n in Next(c)) if (!prev.ContainsKey(n)) { prev[n] = c; q.Enqueue(n); } }
                return prev;
            }
            var start = new Vector2Int(MN / 2, 0);
            var all = Bfs(start);
            var order = new List<Vector2Int>(all.Keys);
            order.Sort((a, b) => Dist(all, a).CompareTo(Dist(all, b)));
            var far = order[order.Count - 1];
            var starCells = new List<Vector2Int>();
            for (int i = 1; i < order.Count && starCells.Count < 12; i++) if (order[i] != far && (i % 2 == 1 || order.Count - i <= 12 - starCells.Count)) starCells.Add(order[i]);
            foreach (var c in starCells) Star(C(c.x, c.y));
            // chest at the far end
            chest = new GameObject("chest").transform; chest.SetParent(transform, false);
            chest.localPosition = C(far.x, far.y);
            Toy.Block(chest, Ui.Hex("#B5773E"), new Vector3(0, .5f, 0), new Vector3(1.8f, 1f, 1.2f));
            chestLid = new GameObject("lid").transform; chestLid.SetParent(chest, false); chestLid.localPosition = new Vector3(0, 1f, -.6f);
            Toy.Block(chestLid, Ui.Hex("#C98A4B"), new Vector3(0, .2f, .6f), new Vector3(1.9f, .45f, 1.3f));
            Toy.Block(chest, Ui.Hex("#FFD23F"), new Vector3(0, .65f, .62f), new Vector3(.35f, .45f, .1f), 0, .05f);
            Fx3D.Glow(chest, new Vector3(0, 1.2f, 0), 4, Ui.Gold.A(.6f));
            // bot route: nearest star next, then the chest
            var cur = start;
            var left = new List<Vector2Int>(starCells) { };
            while (left.Count > 0)
            {
                var prev = Bfs(cur);
                left.Sort((a, b) => Dist(prev, a).CompareTo(Dist(prev, b)));
                var goal = left[0]; left.RemoveAt(0);
                AddPath(prev, cur, goal, C);
                cur = goal;
            }
            AddPath(Bfs(cur), cur, far, C);
            pos = C(start.x, start.y) + new Vector3(0, 0, -2.2f);
            bound = 200;
        }

        static void Open(bool[,] east, bool[,] north, Vector2Int a, Vector2Int b)
        {
            if (b.x > a.x) east[a.x, a.y] = false; else if (b.x < a.x) east[b.x, b.y] = false;
            else if (b.y > a.y) north[a.x, a.y] = false; else north[b.x, b.y] = false;
        }

        static int Dist(Dictionary<Vector2Int, Vector2Int> prev, Vector2Int c)
        {
            int n = 0;
            while (prev[c] != c) { c = prev[c]; n++; }
            return n;
        }

        void AddPath(Dictionary<Vector2Int, Vector2Int> prev, Vector2Int from, Vector2Int to, System.Func<int, int, Vector3> C)
        {
            var path = new List<Vector2Int>();
            var c = to;
            while (c != from) { path.Add(c); c = prev[c]; }
            path.Reverse();
            foreach (var p in path) route.Add(C(p.x, p.y));
        }

        // ---------------------------------------------------------------- pieces
        void DrawPath(float width, bool edges = true)
        {
            var m = Toy.Ribbon(pathPts, width, .02f);
            Toy.Mesh(transform, m, Toy.Mat(PathC, .05f));
            var m2 = Toy.Ribbon(pathPts, width + .5f, .01f);
            Toy.Mesh(transform, m2, Toy.Mat(Ui.Hex("#E2C38E"), .05f));
            if (!edges) return;
            for (int i = 0; i < pathPts.Count; i += 2)
            {
                var a = pathPts[i];
                var d = (pathPts[Mathf.Min(pathPts.Count - 1, i + 1)] - pathPts[Mathf.Max(0, i - 1)]).normalized;
                var side = new Vector3(d.z, 0, -d.x);
                Toy.Flower(transform, a + side * (width / 2 + .5f), FlowerC[i % FlowerC.Length]);
                Toy.Flower(transform, a - side * (width / 2 + .5f), FlowerC[(i + 2) % FlowerC.Length]);
            }
        }

        float PathLength() { float l = 0; for (int i = 1; i < pathPts.Count; i++) l += Vector3.Distance(pathPts[i], pathPts[i - 1]); return l; }

        Vector3 PathAt(float dist)
        {
            for (int i = 1; i < pathPts.Count; i++)
            {
                float seg = Vector3.Distance(pathPts[i], pathPts[i - 1]);
                if (dist <= seg) return Vector3.Lerp(pathPts[i - 1], pathPts[i], dist / seg);
                dist -= seg;
            }
            return pathPts[pathPts.Count - 1];
        }

        void Post(Vector3 p)
        {
            Toy.Block(transform, Ui.Hex("#F6E7CF"), p + Vector3.up * .45f, new Vector3(.28f, .9f, .28f), 0, .1f);
            Toy.Ball(transform, Ui.Hex("#F6E7CF"), p + Vector3.up * .95f, .34f);
        }

        void Ring(float r)
        {
            for (int i = 0; i < 26; i++)
            {
                float a = i * Mathf.PI * 2 / 26;
                var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (r + 2);
                Toy.Bush(transform, p, 1.5f, Ui.Hex("#5DB85B"), i % 2 == 0 ? FlowerC[i % FlowerC.Length] : (Color?)null);
            }
        }

        Transform Star(Vector3 p)
        {
            var t = new GameObject("star").transform;
            t.SetParent(transform, false);
            t.localPosition = p + Vector3.up * 1.1f;
            var s = Toy.Part(t, Toy.Star(), Ui.Hex("#FFD23F"), Vector3.zero, Vector3.one * 1.3f, default, .6f, .55f);
            s.AddComponent<Spin>().bob = .15f;
            Fx3D.Glow(t, Vector3.zero, 3f, Ui.Hex("#FFE27A").A(.75f));
            stars.Add(t);
            return t;
        }

        void Decorate(System.Random rnd)
        {
            var leaves = new[] { Ui.Hex("#6CC56A"), Ui.Hex("#83D26B"), Ui.Hex("#5DB85B") };
            for (int i = 0; i < 46; i++)
            {
                var p = new Vector3((float)rnd.NextDouble() * 130 - 65, 0, (float)rnd.NextDouble() * 130 - 35);
                bool near = false;
                foreach (var q in pathPts) if ((q - p).sqrMagnitude < 81) { near = true; break; }
                foreach (var s in stars) if ((s.position - p).sqrMagnitude < 64) { near = true; break; }
                foreach (var b in boxes) if (b.SqrDistance(p) < 49) near = true;
                if (p.sqrMagnitude < 100 || near) continue;
                if (Stage == 7 && Mathf.Abs(p.x) < 22 && p.z > -6 && p.z < 40) continue;
                Toy.Tree(transform, p, 1.4f + (float)rnd.NextDouble(), leaves[i % 3]);
            }
            for (int i = 0; i < 60; i++)
            {
                var p = new Vector3((float)rnd.NextDouble() * 60 - 30, 0, (float)rnd.NextDouble() * 70 - 10);
                bool near = false;
                foreach (var q in pathPts) if ((q - p).sqrMagnitude < 16) { near = true; break; }
                foreach (var b in boxes) if (b.SqrDistance(p) < 2) near = true;
                foreach (var c in circles) if ((c.c - p).sqrMagnitude < 4) near = true;
                if (!near && p.sqrMagnitude > 4) Toy.Flower(transform, p, FlowerC[i % FlowerC.Length]);
            }
        }

        void MakePip()
        {
            pip = new GameObject("pip").transform;
            pip.SetParent(transform, false);
            var skin = Ui.Hex("#F6C7A1"); var shirt = Ui.Hex("#FFF2DD"); var pants = Ui.Hex("#8C6A55"); var hair = Ui.Hex("#9A6A45");
            bodyT = Toy.Ball(pip, shirt, new Vector3(0, .78f, 0), new Vector3(.95f, 1f, .85f)).transform;
            headT = new GameObject("head").transform; headT.SetParent(pip, false); headT.localPosition = new Vector3(0, 1.62f, 0);
            Toy.Ball(headT, skin, Vector3.zero, 1.05f);
            Toy.Ball(headT, hair, new Vector3(0, .38f, -.12f), new Vector3(.8f, .45f, .75f), .2f);
            Toy.Ball(headT, hair, new Vector3(0, .58f, -.05f), .22f, .2f);
            Toy.Ball(headT, hair, new Vector3(.08f, .66f, .02f), .14f, .2f);
            Toy.Ball(headT, skin, new Vector3(.52f, 0, 0), .26f); Toy.Ball(headT, skin, new Vector3(-.52f, 0, 0), .26f);
            foreach (float s in new[] { -1f, 1f })
            {
                Toy.Ball(headT, Ui.Hex("#2B2233"), new Vector3(.2f * s, .06f, .47f), new Vector3(.13f, .17f, .08f), .8f);
                Toy.Ball(headT, Ui.Hex("#FF9AA8"), new Vector3(.32f * s, -.14f, .42f), new Vector3(.16f, .1f, .06f), .1f);
            }
            Toy.Ball(headT, Ui.Hex("#B5525E"), new Vector3(0, -.2f, .49f), new Vector3(.18f, .08f, .05f), .3f);
            footL = Toy.Ball(pip, pants, new Vector3(-.22f, .14f, 0), new Vector3(.32f, .24f, .44f)).transform;
            footR = Toy.Ball(pip, pants, new Vector3(.22f, .14f, 0), new Vector3(.32f, .24f, .44f)).transform;
            armL = Toy.Ball(pip, shirt, new Vector3(-.52f, .85f, 0), new Vector3(.24f, .36f, .24f)).transform;
            armR = Toy.Ball(pip, shirt, new Vector3(.52f, .85f, 0), new Vector3(.24f, .36f, .24f)).transform;
            pip.localPosition = pos;
            facing = 0;
            pip.localRotation = Quaternion.Euler(0, facing, 0);
        }

        // ---------------------------------------------------------------- play
        public override void Tick(PadState p, float dt)
        {
            Vector2 stick = p.ls;
            Vector3 move = Vector3.zero;
            if (Stage == 0) move = Vector3.forward * Mathf.Max(0, stick.y);
            else if (Stage != 4)
            {
                var q = Quaternion.Euler(0, camYaw, 0);
                move = q * new Vector3(stick.x, 0, stick.y);
            }
            float max = 3.7f;
            float want = Mathf.Clamp01(move.magnitude) * max;
            speedNow = Mathf.MoveTowards(speedNow, want, dt * 14);
            if (move.sqrMagnitude > .001f)
            {
                float yaw = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
                facing = Mathf.MoveTowardsAngle(facing, yaw, dt * 540);
            }
            var dir = Quaternion.Euler(0, facing, 0) * Vector3.forward;
            if (Stage == 0) dir = Vector3.forward;
            pos += dir * speedNow * dt;
            if (Stage == 0) pos.x = Mathf.MoveTowards(pos.x, 0, dt);
            Collide();

            // camera
            if (Stage >= 4) camYaw += p.rs.x * 95 * dt;
            if (Stage >= 4) camPitch = Mathf.Clamp(camPitch - p.rs.y * 40 * dt, 8, 38);
            if (Stage >= 1 && Stage <= 3 && speedNow > .3f) camYaw = Mathf.LerpAngle(camYaw, facing, dt * (1.2f + def.assist));
            if ((Stage == 5 || Stage == 6) && speedNow > .3f)
            {
                float pathYaw = PathYawAhead();
                camYaw = Mathf.LerpAngle(camYaw, pathYaw, dt * def.assist * 2.6f);
            }
            if (Stage == 4) Assist(p, dt);
            var look = pos + Vector3.up * 1.4f;
            float dist = Stage == 4 ? 5.5f : 7.5f;
            var want3 = look + Quaternion.Euler(camPitch, camYaw, 0) * new Vector3(0, 0, -dist);
            camPos = Vector3.Lerp(camPos, want3, 1 - Mathf.Exp(-dt * 8));
            if (Stage == 0) camPos = want3;
            cam.transform.position = camPos;
            cam.transform.LookAt(look + Quaternion.Euler(0, camYaw, 0) * Vector3.forward * 2);

            Animate(dt);
            Stars(dt);
            head = pos + Vector3.up * 2.75f;
            headDir = Stage == 4 ? Vector2.zero : stick;

            // what to ask for now
            if (Stage == 5 || Stage == 6)
            {
                bool turn = NearCorner();
                need = turn ? new Need(Part.RS | Part.LS, Hint.WalkLook, TurnCorner) : new Need(Part.LS | Part.RS, Hint.WalkLook, Stages.WalkPath);
            }
            if (Stage == 7) need = done >= def.goal ? new Need(Part.LS | Part.RS, Hint.WalkLook, ToChest) : new Need(Part.LS | Part.RS, Hint.WalkLook, Stages.Maze);
        }

        void Assist(PadState p, float dt)
        {
            // looking around: when the child turns the right way, the camera helps a little
            if (target == null) return;
            var to = target.Value - pos; to.y = 0;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float diff = Mathf.DeltaAngle(camYaw, yaw);
            if (p.rs.x * diff > 0) camYaw += Mathf.Sign(diff) * def.assist * 45 * dt;
        }

        float PathYawAhead()
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < pathPts.Count; i++) { float d = (pathPts[i] - pos).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            var a = pathPts[best]; var b = pathPts[Mathf.Min(pathPts.Count - 1, best + 2)];
            var d2 = b - a;
            return d2.sqrMagnitude < .01f ? camYaw : Mathf.Atan2(d2.x, d2.z) * Mathf.Rad2Deg;
        }

        bool NearCorner()
        {
            foreach (var c in corners)
            {
                if ((c - pos).sqrMagnitude > 5.5f * 5.5f) continue;
                float diff = Mathf.Abs(Mathf.DeltaAngle(camYaw, PathYawAfter(c)));
                if (diff > 30) return true;
            }
            return false;
        }

        float PathYawAfter(Vector3 corner)
        {
            for (int i = 0; i < pathPts.Count - 1; i++)
                if ((pathPts[i] - corner).sqrMagnitude < .01f) { var d = pathPts[Mathf.Min(pathPts.Count - 1, i + 2)] - corner; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
            return camYaw;
        }

        void Collide()
        {
            const float R = .5f;
            foreach (var (c, r) in circles)
            {
                var d = pos - c; d.y = 0;
                float m = d.magnitude, min = r + R;
                if (m < min && m > 1e-4f) pos = c + d / m * min;
            }
            foreach (var b in boxes)
            {
                var cl = b.ClosestPoint(new Vector3(pos.x, b.center.y, pos.z));
                var d = new Vector3(pos.x - cl.x, 0, pos.z - cl.z);
                float m = d.magnitude;
                if (m < R)
                {
                    if (m > 1e-4f) pos += d / m * (R - m);
                    else
                    {
                        // inside: push out on the shortest axis
                        var e = b.extents; var o = pos - b.center;
                        float px = e.x - Mathf.Abs(o.x), pz = e.z - Mathf.Abs(o.z);
                        if (px < pz) pos.x = b.center.x + Mathf.Sign(o.x) * (e.x + R); else pos.z = b.center.z + Mathf.Sign(o.z) * (e.z + R);
                    }
                }
            }
            if (Stage == 1 || Stage == 4) { var f = new Vector3(pos.x, 0, pos.z); if (f.magnitude > bound) pos = f.normalized * bound; }
        }

        void Animate(float dt)
        {
            float k = speedNow / 3.7f;
            walkPhase += dt * (4 + 7 * k) * (k > .05f ? 1 : 0);
            float sw = Mathf.Sin(walkPhase) * k;
            pip.localPosition = pos + Vector3.up * Mathf.Abs(Mathf.Sin(walkPhase)) * .12f * k;
            pip.localRotation = Quaternion.Euler(0, facing, sw * 4);
            footL.localPosition = new Vector3(-.22f, .14f + Mathf.Max(0, sw) * .15f, sw * .3f);
            footR.localPosition = new Vector3(.22f, .14f + Mathf.Max(0, -sw) * .15f, -sw * .3f);
            armL.localPosition = new Vector3(-.52f, .85f, -sw * .2f);
            armR.localPosition = new Vector3(.52f, .85f, sw * .2f);
            headT.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 1.5f) * 3);
            bodyT.localScale = new Vector3(.95f, 1f + .03f * Mathf.Sin(Time.time * 3), .85f);
        }

        void Stars(float dt)
        {
            target = null;
            float best = float.MaxValue;
            for (int i = stars.Count - 1; i >= 0; i--)
            {
                var s = stars[i];
                if (!s.gameObject.activeSelf) continue;
                var d = s.position - pos; d.y = 0;
                bool got = Stage == 4 ? Looking(s) : d.magnitude < 1.6f;
                if (got)
                {
                    stars.RemoveAt(i);
                    flying.Add((s, 0));
                    Fx3D.Burst(s.position, Ui.Hex("#FFE27A"), 30, 4, .2f);
                    Sound.Play("collect", 1, 1 + done * .04f);
                    Collect();
                    if (Stage == 4) foreach (var n in stars) if (!n.gameObject.activeSelf) { n.gameObject.SetActive(true); Ui.Tween(.4f, t => { if (n != null) n.localScale = Vector3.one * Ui.Back(t); }, null, false); break; }
                    continue;
                }
                if (d.sqrMagnitude < best) { best = d.sqrMagnitude; target = s.position; }
            }
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var (t, age) = flying[i];
                age += dt;
                if (t == null) { flying.RemoveAt(i); continue; }
                t.position = Vector3.Lerp(t.position, pos + Vector3.up * 2.4f, dt * 10);
                t.localScale = Vector3.one * Mathf.Max(0, 1 - age * 2.5f);
                if (age > .4f) { Destroy(t.gameObject); flying.RemoveAt(i); }
                else flying[i] = (t, age);
            }
            if (Stage == 7 && done >= def.goal && chest != null)
            {
                target = chest.position;
                if (!chestOpen && (chest.position - pos).magnitude < 2.3f)
                {
                    chestOpen = true;
                    Sound.Play("chest");
                    Fx3D.Burst(chest.position + Vector3.up, null, 120, 7, .25f);
                    Ui.Tween(.6f, t => { if (chestLid != null) chestLid.localRotation = Quaternion.Euler(-100 * Ui.EaseOut(t), 0, 0); }, () => complete = true, false);
                }
            }
            else if (done >= def.goal && Stage != 7 && !complete) complete = true;
        }

        float lookTime;
        bool Looking(Transform s)
        {
            var to = s.position - cam.transform.position;
            float ang = Vector3.Angle(cam.transform.forward, to);
            onTarget = ang < 16;
            lookTime = onTarget ? lookTime + Time.deltaTime : 0;
            if (lookTime > .3f) { lookTime = 0; return true; }
            return false;
        }

        // ---------------------------------------------------------------- self-test bot
        public override PadState Bot(float dt)
        {
            var p = new PadState();
            if (Stage == 0) { p.ls = new Vector2(0, 1); return p; }
            if (Stage == 4)
            {
                if (target == null) return p;
                var to = target.Value - pos;
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                p.rs = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(camYaw, yaw) / 25, -1, 1), 0);
                return p;
            }
            if (Stage == 7 && done < def.goal && routeIndex >= route.Count) routeIndex = 0;
            while (routeIndex < route.Count && Flat(route[routeIndex] - pos).magnitude < 1.0f) routeIndex++;
            Vector3 goal = routeIndex < route.Count ? route[routeIndex] : target ?? pos;
            if (Stage == 7 && done >= def.goal && chest != null && routeIndex >= route.Count) goal = chest.position;
            var d = Flat(goal - pos);
            if (d.sqrMagnitude < .01f) return p;
            float dyaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            var local = Quaternion.Euler(0, -camYaw, 0) * d.normalized;
            p.ls = new Vector2(local.x, local.z).normalized;
            if (Stage >= 5) p.rs = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(camYaw, dyaw) / 30, -1, 1), 0);
            return p;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    }
}
