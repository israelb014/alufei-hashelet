using System.Collections.Generic;
using UnityEngine;

namespace Alufei
{
    /// Walking track: a cozy garden, a round little character seen from behind, big stars to collect.
    public class Garden : World
    {
        public const string TurnCorner = "יש פה פינה. סובבו את המבט עם האגודל הימני";
        public const string ToChest = "עכשיו לכו אל האוצר!";

        Transform pip;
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

        static readonly Color Grass = Ui.Hex("#8FD16E"), Grass2 = Ui.Hex("#A5DC7E"), PathC = Ui.Hex("#F3D9A8"), Glow = Ui.Hex("#3DFF8C");
        static Material grassMat;
        static Material GrassMat => grassMat != null ? grassMat : (grassMat = Ground.Make(Ui.Hex("#3E8A2A"), Ui.Hex("#67AE3C"), 30, .06f));
        static readonly Color[] FlowerC = { Ui.Hex("#FFD166"), Ui.Hex("#FFF2A8"), Ui.Hex("#FF9F6B"), Ui.Hex("#FFB547"), Ui.Hex("#FFFFFF") };

        readonly List<Vector3> starSpots = new List<Vector3>(), butterflySpots = new List<Vector3>();
        readonly List<(string model, Vector3 at, float yaw)> swaySpots = new List<(string, Vector3, float)>();
        bool hasChest;
        Vector3 chestSpot;

        public override void Build()
        {
            if (data == null) Layout(); else Load(data);
            Dynamic();
        }

        /// The static part of the stage: the composer builds it into the scene, then lighting is baked on it.
        public void Layout()
        {
            Toy.Accent = Glow;
            Tech.Environment(transform, Ui.Hex("#7FE0B0"), Ui.Hex("#8FA6C8"), Ui.Hex("#6C8296"), Ui.Hex("#3E4A3A"), Ui.Hex("#0D1A1E"), 45, 150, new Vector3(52, -35, 0));
            // a dark glossy tech floor to the horizon; the garden's grass lies on it round the play area
            Ground.Disc(transform, new Vector3(0, -.08f, 30), 340, Tech.Circuit(Ui.Hex("#1A2630"), Glow, .55f, .8f, 60));
            var rnd = new System.Random(10 + Stage);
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
            Life(rnd);
        }

        public void Export(StageData d)
        {
            d.track = 0; d.index = Stage; d.start = pos; d.bound = bound;
            d.path.AddRange(pathPts); d.route.AddRange(route); d.corners.AddRange(corners);
            d.stars.AddRange(starSpots); d.butterflies.AddRange(butterflySpots);
            foreach (var (m, at, y) in swaySpots) { d.swayModels.Add(m); d.sway.Add(new Vector4(at.x, at.y, at.z, y)); }
            foreach (var (c, r) in circles) d.circles.Add(new Vector4(c.x, c.y, c.z, r));
            d.boxes.AddRange(boxes);
            d.hasChest = hasChest; d.chest = chestSpot;
            if (mEast != null) for (int x = 0; x < MN; x++) for (int y = 0; y < MN; y++) { d.mazeEast.Add(mEast[x, y]); d.mazeNorth.Add(mNorth[x, y]); }
        }

        void Load(StageData d)
        {
            pos = d.start; bound = d.bound;
            pathPts.AddRange(d.path); route.AddRange(d.route); corners.AddRange(d.corners);
            starSpots.AddRange(d.stars); butterflySpots.AddRange(d.butterflies);
            for (int i = 0; i < d.sway.Count; i++) swaySpots.Add((d.swayModels[i], d.sway[i], d.sway[i].w));
            foreach (var c in d.circles) circles.Add((c, c.w));
            boxes.AddRange(d.boxes);
            hasChest = d.hasChest; chestSpot = d.chest;
            if (d.mazeEast.Count == MN * MN)
            {
                mEast = new bool[MN, MN]; mNorth = new bool[MN, MN];
                int k = 0;
                for (int x = 0; x < MN; x++) for (int y = 0; y < MN; y++) { mEast[x, y] = d.mazeEast[k]; mNorth[x, y] = d.mazeNorth[k]; k++; }
            }
        }

        /// What moves: stars, the chest, butterflies, swaying grass and the character.
        void Dynamic()
        {
            for (int i = 0; i < starSpots.Count; i++)
            {
                var st = MakeStar(starSpots[i]);
                if (Stage == 4) st.gameObject.SetActive(i == 0);
            }
            if (hasChest) MakeChest(chestSpot);
            var wings = new[] { Ui.Hex("#FF8FC7"), Ui.Hex("#FFD166"), Ui.Hex("#FFB547"), Ui.Hex("#FFF2A8"), Ui.Hex("#FF9F6B") };
            for (int i = 0; i < butterflySpots.Count; i++) Butterfly.Make(transform, butterflySpots[i], wings[i % wings.Length]);
            foreach (var (m, at, y) in swaySpots) Models.Fit(m, transform, at, .7f, y, false, .02f).gameObject.AddComponent<Sway>();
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
            for (int i = 0; i < 5; i++) Star(new Vector3(0, 0, 4 + i * 4));
            route.Add(new Vector3(0, 0, 36));
            for (float z = -2; z <= 39; z += 2.4f) { Post(new Vector3(-3.4f, 0, z)); Post(new Vector3(3.4f, 0, z)); }
            // a friendly gate at the end
            Tech.Arch(transform, new Vector3(0, 0, 41), 0, 8.2f, Glow, Color.white);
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
                Star(d * 8 + Vector3.up * 2.1f);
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
                Tech.Lamp(transform, c + new Vector3(-2.6f, 0, 2.6f), 2.4f, Glow);
                Tech.Gadget(transform, c + new Vector3(2.4f, 0, -2.4f), Quaternion.LookRotation(next).eulerAngles.y + 180, 2, Glow, .8f);
                Fx3D.Glow(transform, c + new Vector3(-2.6f, 2.3f, 2.6f), 3f, Ui.Hex("#FFD166").A(.8f));
                var arrow = new GameObject("floorArrow").transform; arrow.SetParent(transform, false);
                arrow.localPosition = c + Vector3.up * .06f;
                arrow.localRotation = Quaternion.LookRotation(next);
                foreach (var piece in new[] {
                    Toy.Block(arrow, Ui.Hex("#FFFFFF"), new Vector3(0, 0, -.4f), new Vector3(.7f, .05f, 1.6f), 0, .02f),
                    Toy.Block(arrow, Ui.Hex("#FFFFFF"), new Vector3(-.45f, 0, .55f), new Vector3(.45f, .05f, 1.2f), 40, .02f),
                    Toy.Block(arrow, Ui.Hex("#FFFFFF"), new Vector3(.45f, 0, .55f), new Vector3(.45f, .05f, 1.2f), -40, .02f) })
                    piece.GetComponent<MeshRenderer>().sharedMaterial = Tech.Led(Glow, 2.4f);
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
            mEast = east; mNorth = north;
            var hedge = Ui.Hex("#4FA94F");
            void Wall(Vector3 a, Vector3 size)
            {
                Tech.Wall(transform, a, size, Glow);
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
            hasChest = true; chestSpot = C(far.x, far.y);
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

        bool[,] mEast, mNorth;
        Vector2Int MazeCell(Vector3 p) => new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(p.x / Cell) + MN / 2, 0, MN - 1), Mathf.Clamp(Mathf.RoundToInt((p.z - 3) / Cell), 0, MN - 1));
        static Vector3 MazeCenter(Vector2Int c) => new Vector3((c.x - MN / 2) * Cell, 0, c.y * Cell + 3);

        /// The corridor centres from the character's cell to the goal's cell (not including either end).
        List<Vector3> MazePath(Vector3 goal)
        {
            var res = new List<Vector3>();
            if (mEast == null) return res;
            var from = MazeCell(pos); var to = MazeCell(goal);
            var prev = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var q = new Queue<Vector2Int>(); q.Enqueue(from);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                if (c == to) break;
                var nb = new List<Vector2Int>();
                if (c.x < MN - 1 && !mEast[c.x, c.y]) nb.Add(c + Vector2Int.right);
                if (c.x > 0 && !mEast[c.x - 1, c.y]) nb.Add(c + Vector2Int.left);
                if (c.y < MN - 1 && !mNorth[c.x, c.y]) nb.Add(c + Vector2Int.up);
                if (c.y > 0 && !mNorth[c.x, c.y - 1]) nb.Add(c + Vector2Int.down);
                foreach (var n in nb) if (!prev.ContainsKey(n)) { prev[n] = c; q.Enqueue(n); }
            }
            if (!prev.ContainsKey(to)) return res;
            for (var c = prev[to]; c != from; c = prev[c]) res.Insert(0, MazeCenter(c));
            if (from != to) res.Insert(0, MazeCenter(from));
            return res;
        }

        float MazeDistance(Vector3 p) => MazePath(p).Count * 100 + Flat(p - pos).sqrMagnitude * .01f;

        void MakeChest(Vector3 at)
        {
            chest = new GameObject("chest").transform; chest.SetParent(transform, false);
            chest.localPosition = at;
            chestLid = new GameObject("lid").transform; chestLid.SetParent(chest, false);
            Tech.Chest(chestLid);
            Fx3D.Glow(chest, new Vector3(0, 1.2f, 0), 4, Ui.Gold.A(.6f));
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
            // a wide glowing circuit path with white curbs and green light lines, on a bed of grass
            Toy.Mesh(transform, Toy.Ribbon(pathPts, width + 9, .012f, false, .1f), GrassMat);
            Toy.Mesh(transform, Toy.Ribbon(pathPts, width + .9f, .04f, false, 1 / (width + .9f)), Tech.Plastic);
            Toy.Mesh(transform, Toy.Ribbon(pathPts, width, .065f, false, 1 / width), Tech.Circuit(Ui.Hex("#123E31"), Glow, 2.2f, .82f));
            foreach (float sd in new[] { -1f, 1f })
                Toy.Mesh(transform, Toy.Ribbon(Tech.Offset(pathPts, sd * (width / 2 + .08f)), .14f, .075f), Tech.Led(Glow, 3f));
            if (!edges) return;
            for (int i = 0; i < pathPts.Count; i += 2)
            {
                var a = pathPts[i];
                var d = (pathPts[Mathf.Min(pathPts.Count - 1, i + 1)] - pathPts[Mathf.Max(0, i - 1)]).normalized;
                var side = new Vector3(d.z, 0, -d.x);
                Toy.Flower(transform, a + side * (width / 2 + .5f), FlowerC[i % FlowerC.Length]);
                Toy.Flower(transform, a - side * (width / 2 + .5f), FlowerC[(i + 2) % FlowerC.Length]);
                // a tech garden along the path: little planters and gadgets with screens, alternating sides
                if (Stage != 0 && i % 8 == 4)
                {
                    float sd = (i / 8) % 2 == 0 ? 1 : -1;
                    if ((i / 8) % 3 == 1) Tech.Gadget(transform, a + side * sd * (width / 2 + 2.4f), Mathf.Atan2(-side.x * sd, -side.z * sd) * Mathf.Rad2Deg + 180, i / 8, Glow, .9f);
                    else Tech.Planter(transform, a + side * sd * (width / 2 + 1.7f), .75f, Glow);
                }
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
            // a Kenney fence piece running along the path
            Tech.Post(transform, p, 90, Glow);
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

        void Star(Vector3 p) => starSpots.Add(p);

        Transform MakeStar(Vector3 p)
        {
            var t = new GameObject("star").transform;
            t.SetParent(transform, false);
            t.localPosition = p + Vector3.up * 1.1f;
            var spin = new GameObject("spin").transform; spin.SetParent(t, false);
            var m = Models.Fit("quat/Star", spin, new Vector3(0, -.65f, 0), 1.35f);
            Models.Tint(m, Ui.Hex("#FFD23F"), .45f);
            spin.gameObject.AddComponent<Spin>().bob = .15f;
            Fx3D.Glow(t, Vector3.zero, 3f, Ui.Hex("#FFE27A").A(.75f));
            stars.Add(t);
            return t;
        }

        /// Composition, not quantity: a treeline that frames the play area, a few bush groups with flowers, a focal
        /// point beyond the end of the path, and small details (stones, grass) along the path edges.
        void Decorate(System.Random rnd)
        {
            var spots = new List<Vector3>(route); spots.AddRange(pathPts); spots.AddRange(starSpots);
            if (spots.Count == 0) spots.Add(Vector3.zero);
            var lo = spots[0]; var hi = spots[0];
            foreach (var q in spots) { lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); }
            var center = (lo + hi) / 2; center.y = 0;
            float radius = Mathf.Max((hi - lo).magnitude / 2, 14) + 12;
            if (Stage == 7) radius = 30;
            bool Clear(Vector3 p, float r)
            {
                foreach (var q in spots) if (Flat(q - p).sqrMagnitude < r * r) return false;
                foreach (var b in boxes) if (b.SqrDistance(p) < (r * .6f) * (r * .6f)) return false;
                foreach (var c in circles) if (Flat(c.c - p).magnitude < c.r + 2) return false;
                return true;
            }
            // 1. a treeline in two rows round the area, bigger towards the back
            var decor = Toy.Decor(transform);
            for (int row = 0; row < 2; row++)
                for (float a = row * 5; a < 360; a += row == 0 ? 9 : 13)
                {
                    var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                    var p = center + dir * (radius + row * 9 + (float)rnd.NextDouble() * 4);
                    if (!Clear(p, 8)) continue;
                    float back = Mathf.Clamp01(Vector3.Dot(dir, Vector3.forward) * .5f + .5f);
                    Toy.Tree(transform, p, 1.5f + back * .8f + row * .3f + (float)rnd.NextDouble() * .3f, Color.green);
                }
            // 2. bush groups with flower beds, between the treeline and the play area
            for (int g = 0; g < 7; g++)
            {
                var dir = Quaternion.Euler(0, g * 51 + 20, 0) * Vector3.forward;
                var c = center + dir * (radius - 5);
                for (int k = 0; k < 3; k++)
                {
                    var p = c + Quaternion.Euler(0, k * 120 + g * 30, 0) * Vector3.forward * 1.7f;
                    if (Clear(p, 5)) Toy.Bush(transform, p, 1.1f + k * .25f, Color.green, FlowerC[(g + k) % FlowerC.Length]);
                }
            }
            // 3. a focal point beyond the end of the path or route
            var end = pathPts.Count > 1 ? pathPts[pathPts.Count - 1] : route.Count > 0 ? route[route.Count - 1] : center;
            var before = pathPts.Count > 1 ? pathPts[pathPts.Count - 2] : center;
            var away = Flat(end - before).sqrMagnitude > .01f ? Flat(end - before).normalized : Vector3.forward;
            if (Stage != 0 && Stage != 7)
            {
                var hp = end + away * 14;
                if (Stage == 1 || Stage == 4) hp = center + Vector3.forward * (radius + 4);
                Tech.Tower(transform, hp, Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg, 11, Glow);
                Tech.Gadget(transform, hp - away * 6 + Vector3.Cross(Vector3.up, away) * 5, Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg, 1, Glow, 1.4f);
            }
            if (Stage == 7) { Tech.Tower(transform, center + Vector3.forward * 24, 0, 12, Glow); }
            // the grass of the garden round the play area, and gadgets and screens round its edge
            Ground.Disc(transform, center + Vector3.up * -.03f, (radius - 2) * 2, GrassMat);
            for (int g = 0; g < 9; g++)
            {
                var dir = Quaternion.Euler(0, g * 40 + 12, 0) * Vector3.forward;
                var gp = center + dir * (radius - 1.5f);
                if (Clear(gp, 3.5f)) Tech.Gadget(transform, gp, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, g, Glow, 1.1f);
            }
            // 4. path edges: stones and soft grass between the flowers
            for (int i = 3; i < pathPts.Count; i += 4)
            {
                var a = pathPts[i];
                var d = (pathPts[Mathf.Min(pathPts.Count - 1, i + 1)] - pathPts[i - 1]).normalized;
                var side = new Vector3(d.z, 0, -d.x) * (i % 8 == 3 ? 1 : -1);
                var p = a + side * 3.4f;
                if (Clear(p, 1.5f) || Stage == 0) { if (i % 8 == 3) Tech.Gadget(transform, p, i * 47, 3, Glow, .7f); else Toy.Flower(transform, p, Color.white); }
            }
        }

        Hero hero;

        void MakePip()
        {
            pip = new GameObject("pip").transform;
            pip.SetParent(transform, false);
            hero = Hero.Make(pip, 2.1f);
            pip.localPosition = pos;
            facing = 0;
            pip.localRotation = Quaternion.Euler(0, facing, 0);
        }

        /// The garden comes alive: a pond, butterflies, swaying grass, mushrooms and rocks, away from the paths.
        void Life(System.Random rnd)
        {
            bool Free(Vector3 p, float r)
            {
                foreach (var q in pathPts) if ((q - p).sqrMagnitude < (r + 3) * (r + 3)) return false;
                foreach (var q in route) if ((q - p).sqrMagnitude < (r + 3) * (r + 3)) return false;
                foreach (var st in starSpots) if ((st - p).sqrMagnitude < (r + 3) * (r + 3)) return false;
                foreach (var b in boxes) if (b.SqrDistance(p) < (r + 1) * (r + 1)) return false;
                foreach (var c in circles) if ((c.c - p).sqrMagnitude < (c.r + r + 1) * (c.r + r + 1)) return false;
                if (Stage == 7 && Mathf.Abs(p.x) < 21 && p.z > -4 && p.z < 37) return false;
                if ((Stage == 1 || Stage == 4) && p.magnitude < 19) return false;
                return true;
            }
            Vector3 Spot(float r, float minD, float maxD)
            {
                for (int i = 0; i < 40; i++)
                {
                    float a = (float)rnd.NextDouble() * Mathf.PI * 2, d = minD + (float)rnd.NextDouble() * (maxD - minD);
                    var p = new Vector3(Mathf.Sin(a) * d, 0, Mathf.Cos(a) * d + (Stage == 0 || Stage == 2 ? 20 : Stage >= 5 ? 18 : 0));
                    if (Free(p, r)) return p;
                }
                return new Vector3(999, 0, 999);
            }
            // a little pond with lily pads and stones
            var pond = Spot(4, 9, 26);
            if (pond.x < 900)
            {
                var water = Ground.Disc(transform, pond + Vector3.up * .02f, 7, Toy.Mat(Ui.Hex("#58B8F0"), .95f));
                Ground.Disc(transform, pond + Vector3.up * .01f, 8.2f, Tech.Plastic);
                Toy.Part(Toy.Decor(transform), Tech.Torus(.5f, .05f), Color.white, pond + Vector3.up * .08f, new Vector3(8.1f, 1, 8.1f), default, .9f);
                Toy.Part(Toy.Decor(transform), Tech.Torus(.5f, .03f), Color.white, pond + Vector3.up * .1f, new Vector3(7.2f, 1, 7.2f), default, .5f, 0, false).GetComponent<MeshRenderer>().sharedMaterial = Tech.Led(Glow, 2.6f);
                for (int i = 0; i < 4; i++)
                {
                    var lp = pond + new Vector3(Mathf.Cos(i * 1.7f), 0, Mathf.Sin(i * 1.7f)) * 1.8f + Vector3.up * .06f;
                    Toy.Part(transform, Toy.Prim(PrimitiveType.Cylinder), Ui.Hex("#5DBB63"), lp, new Vector3(.9f, .02f, .9f), default, .5f, 0, false);
                    if (i % 2 == 0) Models.FitLength("plat/flowers", transform, lp, .5f, i * 40, false);
                }
                circles.Add((pond, 3.6f));
            }
            // butterflies over the flowers
            var wings = new[] { Ui.Hex("#FF8FC7"), Ui.Hex("#FFD166"), Ui.Hex("#9B8CFF"), Ui.Hex("#7FD3FF"), Ui.Hex("#FF9F6B") };
            for (int i = 0; i < 9; i++)
            {
                var p = Spot(1, 6, 22);
                if (p.x < 900) butterflySpots.Add(p + Vector3.up * .6f);
            }
            // tufts of grass that sway, mushrooms, rocks
            for (int i = 0; i < 26; i++)
            {
                var p = Spot(.3f, 4, 22);
                if (p.x > 900) continue;
                swaySpots.Add((Models.Pick(new[] { "quat/Grass_1", "quat/Grass_2", "quat/Grass_3" }, p), p, i * 33));
            }
            // flower beds and grass tufts all over the lawn
            for (int i = 0; i < 46; i++)
            {
                var p = Spot(.4f, 3, 24);
                if (p.x > 900) continue;
                for (int k = 0; k < 3; k++)
                {
                    var q = p + new Vector3(Mathf.Cos(k * 2.1f + i), 0, Mathf.Sin(k * 2.1f + i)) * .55f;
                    if (k == 2) Models.Fit(Models.Pick(new[] { "quat/Grass_1", "quat/Grass_2", "quat/Grass_3" }, q), Toy.Decor(transform), q, .5f, i * 40, false, .02f);
                    else Toy.Flower(transform, q, Color.white);
                }
            }
            for (int i = 0; i < 8; i++)
            {
                var p = Spot(.5f, 8, 26);
                if (p.x > 900) continue;
                if (i % 3 == 2) Models.Fit("quat/Plant_Small", Toy.Decor(transform), p, .7f, i * 71, true, .015f);
                else Tech.Gadget(transform, p, i * 71, i % 2 == 0 ? 3 : 0, Glow, .65f);
            }
        }

        // ---------------------------------------------------------------- play
        public override void Tick(PadState p, float dt)
        {
            Vector2 stick = p.ls;
            Vector3 move = Vector3.zero;
            // stage 1 starts on a line: only forwards and back until three stars are in, then free walking
            bool onLine = Stage == 0 && done < 3;
            if (onLine) move = Vector3.forward * stick.y;
            else if (Stage != 4) move = Quaternion.Euler(0, camYaw, 0) * new Vector3(stick.x, 0, stick.y);
            const float max = 3.7f;
            // instant and camera-relative: the character goes exactly where the stick points and stops when it is let go
            speedNow = Mathf.Clamp01(move.magnitude) * max;
            if (move.sqrMagnitude > .001f)
            {
                float yaw = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
                facing = Mathf.MoveTowardsAngle(facing, yaw, dt * 1080);
                pos += move.normalized * speedNow * dt;
            }
            if (Stage == 0) { pos.x = Mathf.Clamp(pos.x, -2.4f, 2.4f); pos.z = Mathf.Max(pos.z, -1.5f); }
            Collide();

            // camera
            if (Stage >= 4) camYaw += p.rs.x * 95 * dt;
            if (Stage >= 4) camPitch = Mathf.Clamp(camPitch - p.rs.y * 40 * dt, 8, 38);
            // stages 1 to 4: the camera stays behind at one fixed angle, so "forward" never changes
            if ((Stage == 5 || Stage == 6) && speedNow > .3f)
            {
                float pathYaw = PathYawAhead();
                camYaw = Mathf.LerpAngle(camYaw, pathYaw, dt * def.assist * 2.6f);
            }
            if (Stage == 4) Assist(p, dt);
            var look = pos + Vector3.up * 1.4f;
            float dist = Stage == 4 ? 5.5f : 7.5f;
            var want3 = look + Quaternion.Euler(camPitch, camYaw, 0) * new Vector3(0, 0, -dist);
            camPos = Vector3.Lerp(camPos, want3, 1 - Mathf.Exp(-dt * 12));
            if (Stage <= 3) camPos = want3;
            cam.transform.position = camPos;
            cam.transform.LookAt(look + Quaternion.Euler(0, camYaw, 0) * Vector3.forward * 2);

            Animate(dt);
            Stars(dt);
            ShowGuide(stick, dt);
            Failsafe(dt);
            head = null;

            // what to ask for now
            if (Stage == 5 || Stage == 6)
            {
                bool turn = NearCorner();
                need = turn ? new Need(Part.RS | Part.LS, Hint.WalkLook, TurnCorner) : new Need(Part.LS | Part.RS, Hint.WalkLook, Stages.WalkPath);
            }
            if (Stage == 7) need = done >= def.goal ? new Need(Part.LS | Part.RS, Hint.WalkLook, ToChest) : new Need(Part.LS | Part.RS, Hint.WalkLook, Stages.Maze);
            if (Stage == 0) need = onLine ? new Need(Part.LS, Hint.LeftUp, Stages.WalkForward) : new Need(Part.LS, Hint.LeftAny, Stages.WalkAny);
        }

        // ---------------------------------------------------------------- making the goal obvious
        Guide guide;
        Transform nextStar;
        float wrongFor, hintUntil, sayAt = -10;

        /// The next star to go for: the nearest one (along the maze corridors in the maze).
        Transform PickNext()
        {
            Transform best = null; float bd = float.MaxValue;
            foreach (var st in stars)
            {
                if (!st.gameObject.activeSelf) continue;
                float d = Stage == 7 ? MazeDistance(st.position) : Flat(st.position - pos).sqrMagnitude;
                if (d < bd) { bd = d; best = st; }
            }
            return best;
        }

        /// A glowing dotted trail on the ground to the next star, a beam of light above it, and the hint when the
        /// stick is pushed the wrong way for three seconds.
        void ShowGuide(Vector2 stick, float dt)
        {
            if (Stage == 4) { if (guide != null) guide.Show(null, null, pos); return; }
            var next = PickNext();
            Vector3? goal = next != null ? next.position : (Stage == 7 && done >= def.goal && chest != null ? chest.position : (Vector3?)null);
            if (next != nextStar)
            {
                if (nextStar != null) SetBob(nextStar, false);
                nextStar = next;
                if (nextStar != null) SetBob(nextStar, true);
            }
            guide ??= Guide.Make(transform, Glow);
            var path = new List<Vector3>();
            if (goal.HasValue)
            {
                path.Add(Flat(pos));
                if (Stage == 7) path.AddRange(MazePath(goal.Value));
                path.Add(Flat(goal.Value));
            }
            guide.Show(path, goal, pos + Vector3.up * 3.0f, 1.2f, .7f);

            // the stick pushed the wrong way for 3 seconds: show the right way bigger and say it
            hintDir = Vector2.zero;
            if (path.Count > 1 && !(Stage >= 5))
            {
                var wdir = Flat(path[1] - pos);
                if (wdir.sqrMagnitude > .01f)
                {
                    var local = Quaternion.Euler(0, -camYaw, 0) * wdir.normalized;
                    var want = Stage == 0 && done < 3 ? new Vector2(0, Mathf.Sign(local.z)) : new Vector2(local.x, local.z).normalized;
                    if (stick.magnitude > .5f && Vector2.Dot(stick.normalized, want) < -.2f) wrongFor += dt; else wrongFor = Mathf.Max(0, wrongFor - dt * 2);
                    if (wrongFor > 3)
                    {
                        wrongFor = 0;
                        hintUntil = Time.time + 4;
                        if (Time.time - sayAt > 6) { sayAt = Time.time; urgentSay = "דחפו את האגודל השמאלי " + Way(want) + "!"; }
                    }
                    if (Time.time < hintUntil) hintDir = want;
                }
            }
        }

        static string Way(Vector2 v) => Mathf.Abs(v.x) > Mathf.Abs(v.y) ? (v.x > 0 ? "ימינה" : "שמאלה") : (v.y > 0 ? "קדימה" : "אחורה");

        void SetBob(Transform star, bool next)
        {
            var spin = star.Find("spin");
            if (spin != null && spin.TryGetComponent<Spin>(out var sp)) sp.bob = next ? .42f : .15f;
            star.localScale = Vector3.one * (next ? 1.2f : 1f);
        }

        // ---------------------------------------------------------------- never lose a star
        void Failsafe(float dt)
        {
            stars.RemoveAll(st => st == null);
            int exist = 0; foreach (var st in stars) exist++;
            // the counter always matches the stars that exist: a lost one comes back right in front
            for (int i = done + exist; i < def.goal; i++)
            {
                var f = Quaternion.Euler(0, Stage == 4 ? camYaw : facing, 0) * Vector3.forward;
                var at = Stage == 4 ? pos + f * 8 + Vector3.up * 2.1f : FreeNear(pos + f * 3);
                MakeStar(at).gameObject.SetActive(true);
            }
            // nothing collected for 15 seconds: the nearest star floats gently to the middle of the view
            if (SinceHit > 15)
            {
                var st = Stage == 4 ? CurrentLook() : PickNext();
                if (st == null) return;
                if (Stage == 4)
                {
                    var rel = st.position - pos; float y = rel.y; rel.y = 0;
                    var dirNow = Quaternion.RotateTowards(Quaternion.LookRotation(rel), Quaternion.Euler(0, camYaw, 0), 20 * dt) * Vector3.forward;
                    st.position = pos + dirNow * rel.magnitude + Vector3.up * y;
                }
                else
                {
                    var goal = new Vector3(pos.x, st.position.y, pos.z);
                    st.position = Vector3.MoveTowards(st.position, goal, 1.2f * dt);
                }
            }
        }

        Transform CurrentLook() { foreach (var st in stars) if (st.gameObject.activeSelf) return st; return null; }

        /// A free spot near a point (out of hedges, bushes and the pond), on the ground.
        Vector3 FreeNear(Vector3 p)
        {
            p.y = 0;
            for (float r = 0; r < 8; r += .5f)
                for (int i = 0; i < 12; i++)
                {
                    var q = p + new Vector3(Mathf.Cos(i * .52f), 0, Mathf.Sin(i * .52f)) * r;
                    if (!Blocked(q, .9f)) return q;
                }
            return new Vector3(pos.x, 0, pos.z);
        }

        bool Blocked(Vector3 p, float r)
        {
            foreach (var (c, cr) in circles) if (Flat(p - c).magnitude < cr + r) return true;
            foreach (var b in boxes)
            {
                var e = b.extents + new Vector3(r, 0, r);
                if (Mathf.Abs(p.x - b.center.x) < e.x && Mathf.Abs(p.z - b.center.z) < e.z) return true;
            }
            if ((Stage == 1 || Stage == 4) && Flat(p).magnitude > bound) return true;
            if (Stage == 0 && (Mathf.Abs(p.x) > 2.5f || p.z < -1.5f || p.z > 39)) return true;
            return false;
        }

        public override string CheckTargets()
        {
            var cells = Reachable();
            foreach (var st in stars)
            {
                if (st == null) return "a star is gone but not counted";
                if (!st.gameObject.activeSelf) continue;
                var p = st.position;
                if (p.y < .4f || p.y > 4.6f) return "star at a bad height " + p;
                if (Stage == 4)
                {
                    var d = p - cam.transform.position; float elev = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
                    if (elev > 36 || elev < -20) return "star outside the camera range, elevation " + elev.ToString("0");
                    continue;
                }
                bool ok = false;
                for (int i = 0; i < 16 && !ok; i++)
                {
                    var q = Flat(p) + new Vector3(Mathf.Cos(i * .39f), 0, Mathf.Sin(i * .39f)) * 1.3f * ((i % 2) + 1) * .5f;
                    if (!Blocked(q, .5f) && cells.Contains(GridCell(q))) ok = true;
                }
                if (!ok) return "star cannot be reached " + p;
            }
            int exist = 0; foreach (var st in stars) if (st != null) exist++;
            if (done + exist < def.goal) return "counter " + done + "/" + def.goal + " but only " + exist + " stars";
            return null;
        }

        static Vector2Int GridCell(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x * 2), Mathf.RoundToInt(p.z * 2));

        /// Every half-metre cell the character can walk to from where it stands.
        HashSet<Vector2Int> Reachable()
        {
            var seen = new HashSet<Vector2Int>();
            var q = new Queue<Vector2Int>();
            var start = GridCell(pos);
            // only the area round the character and the stars matters
            var lo = start; var hi = start;
            foreach (var st in stars) if (st != null) { var c = GridCell(st.position); lo = Vector2Int.Min(lo, c); hi = Vector2Int.Max(hi, c); }
            lo -= new Vector2Int(16, 16); hi += new Vector2Int(16, 16);
            seen.Add(start); q.Enqueue(start);
            int guard = 0;
            while (q.Count > 0 && guard++ < 60000)
            {
                var c = q.Dequeue();
                foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                {
                    var n = c + d;
                    if (seen.Contains(n) || n.x < lo.x || n.y < lo.y || n.x > hi.x || n.y > hi.y) continue;
                    if (Blocked(new Vector3(n.x * .5f, 0, n.y * .5f), .5f)) continue;
                    seen.Add(n); q.Enqueue(n);
                }
            }
            return seen;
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
            pip.localPosition = pos;
            pip.localRotation = Quaternion.Euler(0, facing, 0);
            hero.Move(speedNow);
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
                    hero.Hop();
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
                    Ui.Tween(.6f, t => { if (chestLid != null) chestLid.localScale = Vector3.one * (1 + .25f * Mathf.Sin(t * Mathf.PI)); }, () => { complete = true; hero.Celebrate(); }, false);
                }
            }
            else if (done >= def.goal && Stage != 7 && !complete) { complete = true; hero.Celebrate(); }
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
