using System.Collections.Generic;
using UnityEngine;

namespace Alufei
{
    /// Aiming track: a sunny fairground seen through the child's own eyes, with big slowly floating balloons.
    public class Fair : World
    {
        class Balloon { public Transform t; public Vector3 basePos, drift; public float r, phase; }

        readonly List<Balloon> balloons = new List<Balloon>();
        float yaw, pitch = 12;
        Vector3 pos;
        float lookOn, prevR2, lastStick = -10, stageTime;
        int visible;
        float yawRange = 32, pitchMin = 8, pitchMax = 24, dist = 10, radius = .95f, driftAmt = .3f, magnet;
        bool autoPop;
        readonly List<Vector3> stands = new List<Vector3>();
        readonly List<Transform> standGlow = new List<Transform>();
        int stand, standPopped;
        float bound = 14;
        int Stage => def.index;

        // candy pastels
        static readonly Color[] colors = { Ui.Hex("#FF8FB8"), Ui.Hex("#FFD27A"), Ui.Hex("#8FCBFF"), Ui.Hex("#9BE3AE"), Ui.Hex("#C9A8FF"), Ui.Hex("#FFB094"), Ui.Hex("#FFE57F") };

        public override void Build()
        {
            Setup();
            if (data == null) Layout(); else Load(data);
            Dynamic();
        }

        bool setUp;
        void Setup()
        {
            if (setUp) return;
            setUp = true;
            crosshair = true;
            float[] mag = { 22, 16, 25, 11, 9, 9, 5, 0 };
            magnet = mag[Stage];
            autoPop = Stage <= 1;
            switch (Stage)
            {
                case 0: visible = 3; break;
                case 1: visible = 3; yawRange = 42; driftAmt = .9f; radius = .9f; break;
                case 2: visible = 3; radius = .85f; break;
                case 3: visible = 3; radius = .6f; yawRange = 45; break;
                case 4: visible = 3; yawRange = 150; pitchMin = 0; pitchMax = 40; radius = .8f; break;
                case 5: visible = 0; radius = .8f; break;
                case 6: visible = 4; radius = .8f; break;
                default: visible = 5; radius = .75f; yawRange = 180; pitchMin = 4; pitchMax = 36; break;
            }
        }

        /// The static part: ground, stalls, rides, bunting. The composer builds it into the scene.
        public void Layout()
        {
            Setup();
            var sun = Toy.Environment(Ui.Hex("#86CCFF"), Ui.Hex("#FFF0D8"), Ui.Hex("#E8CFA0"), Ui.Hex("#FBEFD9"), 40, 140, new Vector3(42, 30, 0));
            sun.transform.SetParent(transform, false);
            Scenery();
            if (Stage == 5)
            {
                stands.Add(new Vector3(-7, 0, 9)); stands.Add(new Vector3(0, 0, 15)); stands.Add(new Vector3(7, 0, 9));
                foreach (var s in stands) Stall(s + new Vector3(0, 0, 10f), 0, colors[stands.IndexOf(s)]);
            }
            if (Stage == 6)
            {
                var walk = new List<Vector3>();
                for (int z = 0; z <= 80; z += 2) walk.Add(new Vector3(0, 0, z));
                Toy.Mesh(transform, Toy.Ribbon(walk, 6, .03f), Toy.Mat(Ui.Hex("#F9E7C4"), .05f));
            }
        }

        public void Export(StageData d)
        {
            d.track = 2; d.index = Stage;
            d.stands.AddRange(stands); d.stalls.AddRange(stallSpots);
        }

        void Load(StageData d)
        {
            stands.AddRange(d.stands); stallSpots.AddRange(d.stalls);
        }

        void Dynamic()
        {
            // the glowing rings that show which stand to walk to
            foreach (var st in stands)
            {
                var g = new GameObject("standRing").transform; g.SetParent(transform, false); g.position = st + Vector3.up * .05f;
                Toy.Part(g, Toy.Prim(PrimitiveType.Cylinder), Ui.Hex("#FFE27A"), Vector3.zero, new Vector3(4.4f, .02f, 4.4f), default, .3f, .9f, false);
                Fx3D.Glow(g, Vector3.up * 1.5f, 5, Ui.Gold.A(.6f));
                standGlow.Add(g);
            }
            if (stands.Count > 0) Stands();
            for (int i = 0; i < visible; i++) Spawn();
            Aim();
            need = Stage <= 1 ? new Need(Part.RS, Hint.RightAim, Stages.Aim)
                : Stage <= 3 ? new Need(Part.RS | Part.R2, Hint.AimShoot, Stages.AimShoot)
                : Stage == 4 ? new Need(Part.RS | Part.R2, Hint.AimShoot, Stages.AimWide)
                : Stage == 5 ? new Need(Part.LS, Hint.LeftAny, Stages.WalkToStand)
                : new Need(Part.LS | Part.RS | Part.R2, Hint.WalkAim, Stages.WalkAim);
        }

        void Scenery()
        {
            Ground.Disc(transform, new Vector3(0, -.05f, 0), 170, Ground.Make(Ui.Hex("#E9B49C"), Ui.Hex("#F2CBB3"), 34, .02f));
            var rnd = new System.Random(30 + Stage);
            for (int i = 0; i < 30; i++)
                Toy.Ball(transform, Ui.Hex("#9ED98A"), new Vector3((float)rnd.NextDouble() * 140 - 70, -.1f, (float)rnd.NextDouble() * 140 - 70), new Vector3(7, .25f, 5), .05f)
                    .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // stalls in a ring round the play area
            int n = 12;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n + .2f;
                var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (Stage == 6 ? 26 : 23);
                if (Stage == 6 && Mathf.Abs(p.x) < 6) continue;
                Stall(p, a * Mathf.Rad2Deg + 180, colors[i % colors.Length]);
                stallSpots.Add(p);
            }
            FerrisWheel(new Vector3(30, 0, 48));
            FerrisWheel(new Vector3(-40, 0, -30));
            Carousel(Stage == 6 ? new Vector3(-17, 0, 30) : new Vector3(-19, 0, 15));
            // Kenney stalls, benches and lanterns between the striped stalls
            string[] kstalls = { "fair/stall-food", "fair/stall-drinks", "town/stall-red", "fair/stall-information", "town/stall-green" };
            for (int i = 0; i < 10; i++)
            {
                float a = (i + .5f) * Mathf.PI * 2 / 10 + .2f;
                var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (Stage == 6 ? 31 : 28);
                if (Stage == 6 && Mathf.Abs(p.x) < 7) continue;
                Models.Fit(kstalls[i % kstalls.Length], Toy.Decor(transform), p, 4.2f, a * Mathf.Rad2Deg + 180, true, .02f);
                stallSpots.Add(p);
                var bp = new Vector3(Mathf.Sin(a + .14f), 0, Mathf.Cos(a + .14f)) * (Stage == 6 ? 24 : 20);
                if (Stage == 6 && Mathf.Abs(bp.x) < 6) continue;
                Models.FitLength(i % 2 == 0 ? "fair/bench" : "fair/trash", Toy.Decor(transform), bp, i % 2 == 0 ? 2.2f : .9f, a * Mathf.Rad2Deg + 180, true, .015f);
                var lp = new Vector3(Mathf.Sin(a - .14f), 0, Mathf.Cos(a - .14f)) * (Stage == 6 ? 24 : 20);
                if (!(Stage == 6 && Mathf.Abs(lp.x) < 6))
                {
                    Models.Fit("town/lantern", Toy.Decor(transform), lp, 3.2f, a * Mathf.Rad2Deg, true, .015f);
                    Fx3D.Glow(transform, lp + Vector3.up * 2.9f, 2.2f, Ui.Hex("#FFD27A").A(.7f));
                }
            }
            Models.FitLength("fair/park-entrance", Toy.Decor(transform), new Vector3(0, 0, -22), 12, 0);
            for (int i = 0; i < 36; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2, r = 34 + (float)rnd.NextDouble() * 30;
                Toy.Tree(transform, new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r), 1.6f + (float)rnd.NextDouble(), i % 2 == 0 ? Ui.Hex("#6CC56A") : Ui.Hex("#83D26B"));
            }
            for (int i = 0; i < 10; i++) Toy.Cloud(transform, new Vector3(-90 + i * 20, 28 + (i % 3) * 5, 60 + (i % 2) * 30), 5 + i % 3);
            // bunting between poles
            for (int k = 0; k < 4; k++)
            {
                float a0 = k * Mathf.PI / 2 + .6f;
                var p0 = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)) * 17; var p1 = new Vector3(Mathf.Sin(a0 + .9f), 0, Mathf.Cos(a0 + .9f)) * 17;
                Toy.Part(transform, Toy.Prim(PrimitiveType.Cylinder), Color.white, p0 + Vector3.up * 3, new Vector3(.2f, 3, .2f));
                Toy.Part(transform, Toy.Prim(PrimitiveType.Cylinder), Color.white, p1 + Vector3.up * 3, new Vector3(.2f, 3, .2f));
                for (int f = 1; f < 12; f++)
                {
                    float t = f / 12f;
                    var fp = Vector3.Lerp(p0, p1, t) + Vector3.up * (5.6f - Mathf.Sin(t * Mathf.PI) * 1.2f);
                    var flag = Toy.Part(transform, Toy.Cone(), colors[f % colors.Length], fp, new Vector3(.5f, -.7f, .1f), new Vector3(0, Mathf.Atan2(p1.x - p0.x, p1.z - p0.z) * Mathf.Rad2Deg + 90, 0), .5f, 0, false);
                    Toy.Part(transform, Toy.Prim(PrimitiveType.Sphere), f % 2 == 0 ? Ui.Hex("#FFE9A8") : Ui.Hex("#FFB8D8"), fp + Vector3.up * .32f, Vector3.one * .16f, default, .8f, 2.2f, false);
                }
            }
        }

        void Stall(Vector3 p, float facing, Color c)
        {
            var t = new GameObject("stall").transform; t.SetParent(transform, false); t.position = p; t.rotation = Quaternion.Euler(0, facing, 0);
            Toy.Block(t, Color.white, new Vector3(0, .6f, 0), new Vector3(4, 1.2f, 1.6f), 0, .2f);
            Toy.Block(t, c, new Vector3(0, .62f, .82f), new Vector3(4.05f, .5f, .05f), 0, .02f);
            foreach (float x in new[] { -1.9f, 1.9f }) Toy.Part(t, Toy.Prim(PrimitiveType.Cylinder), Color.white, new Vector3(x, 1.7f, .7f), new Vector3(.16f, 1.7f, .16f));
            for (int i = 0; i < 8; i++)
                Toy.Block(t, i % 2 == 0 ? c : Color.white, new Vector3(-1.75f + i * .5f, 3.3f, .2f), new Vector3(.5f, .14f, 2.2f), 0, .05f).transform.localRotation = Quaternion.Euler(-14, 0, 0);
            for (int i = 0; i < 8; i++)
                Toy.Ball(t, i % 2 == 0 ? c : Color.white, new Vector3(-1.75f + i * .5f, 3.02f, 1.32f), new Vector3(.5f, .4f, .2f));
            Toy.Ball(t, colors[(int)(Mathf.Abs(facing) / 30) % colors.Length], new Vector3(-1.2f, 1.6f, 0), .5f, .7f);
            Toy.Ball(t, colors[((int)(Mathf.Abs(facing) / 30) + 2) % colors.Length], new Vector3(1.1f, 1.55f, .1f), .45f, .7f);
        }

        /// A carousel turning slowly: a striped canopy, golden poles and ponies going up and down.
        void Carousel(Vector3 p)
        {
            var t = new GameObject("carousel").transform; t.SetParent(transform, false); t.position = p;
            Toy.Part(t, Toy.Prim(PrimitiveType.Cylinder), Ui.Hex("#FFF2DD"), new Vector3(0, .25f, 0), new Vector3(9, .25f, 9), default, .6f);
            Toy.Part(t, Toy.Prim(PrimitiveType.Cylinder), Ui.Hex("#FF8FB8"), new Vector3(0, .55f, 0), new Vector3(8.4f, .08f, 8.4f), default, .6f);
            var turn = new GameObject("turn").transform; turn.SetParent(t, false);
            Toy.Part(turn, Toy.Prim(PrimitiveType.Cylinder), Ui.Hex("#FFD23F"), new Vector3(0, 2.6f, 0), new Vector3(.6f, 2.2f, .6f), default, .85f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2 / 12;
                var wedge = Toy.Part(turn, Toy.Cone(), i % 2 == 0 ? Ui.Hex("#FF5D73") : Color.white, new Vector3(Mathf.Sin(a) * 2.2f, 4.7f, Mathf.Cos(a) * 2.2f), new Vector3(3.2f, 1.6f, 2.4f), new Vector3(0, a * Mathf.Rad2Deg, 0), .6f);
                Toy.Part(turn, Toy.Prim(PrimitiveType.Sphere), Ui.Hex("#FFE9A8"), new Vector3(Mathf.Sin(a) * 4.4f, 4.6f, Mathf.Cos(a) * 4.4f), Vector3.one * .25f, default, .8f, 2.5f, false);
            }
            Toy.Ball(turn, Ui.Hex("#FFD23F"), new Vector3(0, 6.4f, 0), .7f, .85f);
            var ponies = new List<Transform>();
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2 / 6;
                var pos = new Vector3(Mathf.Sin(a) * 3.1f, 0, Mathf.Cos(a) * 3.1f);
                Toy.Part(turn, Toy.Prim(PrimitiveType.Cylinder), Ui.Hex("#FFD23F"), pos + Vector3.up * 2.6f, new Vector3(.12f, 2.1f, .12f), default, .9f);
                var pony = new GameObject("pony").transform; pony.SetParent(turn, false); pony.localPosition = pos + Vector3.up * 1.8f;
                pony.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg + 90, 0);
                var col = colors[i % colors.Length];
                Toy.Block(pony, col, Vector3.zero, new Vector3(.5f, .55f, 1.2f), 0, .25f);
                Toy.Block(pony, col, new Vector3(0, .45f, .55f), new Vector3(.4f, .6f, .45f), 0, .2f);
                Toy.Block(pony, Color.white, new Vector3(0, .5f, .25f), new Vector3(.12f, .5f, .3f), 0, .05f);
                ponies.Add(pony);
            }
            var c = turn.gameObject.AddComponent<CarouselTurn>();
            c.ponies = ponies.ToArray();
            circlesFair.Add((p, 5));
        }

        readonly List<(Vector3 c, float r)> circlesFair = new List<(Vector3, float)>();

        void FerrisWheel(Vector3 p)
        {
            var t = new GameObject("wheel").transform; t.SetParent(transform, false); t.position = p;
            foreach (float x in new[] { -1.2f, 1.2f })
            {
                Toy.Block(t, Ui.Hex("#B6C2D9"), new Vector3(x, 6, -2.5f), new Vector3(.5f, 13, .5f), 0, .2f).transform.localRotation = Quaternion.Euler(-20, 0, 0);
                Toy.Block(t, Ui.Hex("#B6C2D9"), new Vector3(x, 6, 2.5f), new Vector3(.5f, 13, .5f), 0, .2f).transform.localRotation = Quaternion.Euler(20, 0, 0);
            }
            var rim = new GameObject("rim").transform; rim.SetParent(t, false); rim.localPosition = new Vector3(0, 12, 0);
            rim.localRotation = Quaternion.Euler(0, 90, 0);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2 / 24;
                Toy.Block(rim, Ui.Hex("#FF8FB8"), new Vector3(Mathf.Cos(a) * 10, Mathf.Sin(a) * 10, 0), new Vector3(.4f, 2.7f, .4f), 0, .1f).transform.localRotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg);
                if (i % 3 == 0)
                {
                    Toy.Block(rim, Color.white, new Vector3(Mathf.Cos(a) * 5, Mathf.Sin(a) * 5, 0), new Vector3(.18f, 10, .18f), 0, .05f).transform.localRotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg + 90);
                    Toy.Block(rim, colors[i / 3 % colors.Length], new Vector3(Mathf.Cos(a) * 10, Mathf.Sin(a) * 10 - 1, 0), new Vector3(1.3f, 1.1f, 1.3f), 0, .3f);
                }
            }
            rim.gameObject.AddComponent<WheelTurn>();
        }

        // ---------------------------------------------------------------- balloons
        const float MinY = 1.8f, MaxY = 7.2f, MaxUp = 36, MaxDown = 6;
        readonly List<Vector3> stallSpots = new List<Vector3>();
        bool standSpawned;

        /// Keeps a balloon inside the play area, above the ground, below the sky limit, out of the stalls and
        /// within the angles the camera can turn to; a drifting balloon bounces back from these limits.
        void Keep(Balloon b)
        {
            var p = b.basePos;
            if (p.y < MinY) { p.y = MinY; b.drift.y = Mathf.Abs(b.drift.y); }
            if (p.y > MaxY) { p.y = MaxY; b.drift.y = -Mathf.Abs(b.drift.y); }
            var flat = new Vector3(p.x, 0, p.z);
            if (Stage == 6)
            {
                if (Mathf.Abs(p.x) > 7.5f) { p.x = Mathf.Sign(p.x) * 7.5f; b.drift.x = -b.drift.x; }
                p.z = Mathf.Clamp(p.z, pos.z + 4, Mathf.Min(pos.z + 20, 84));
            }
            else if (flat.magnitude > 15)
            {
                flat = flat.normalized * 15; p.x = flat.x; p.z = flat.z;
                b.drift = Vector3.Reflect(b.drift, -flat.normalized);
            }
            // not too close, not too steep above or below the eye
            var eye = pos + Vector3.up * 1.5f;
            var d = p - eye; var dh = new Vector3(d.x, 0, d.z);
            if (dh.magnitude < 4.5f) { var dir = dh.sqrMagnitude > 1e-4f ? dh.normalized : Quaternion.Euler(0, yaw, 0) * Vector3.forward; p = new Vector3(eye.x, p.y, eye.z) + dir * 4.5f; dh = dir * 4.5f; }
            float up = Mathf.Tan(MaxUp * Mathf.Deg2Rad) * dh.magnitude, down = Mathf.Tan(MaxDown * Mathf.Deg2Rad) * dh.magnitude;
            p.y = Mathf.Clamp(p.y, Mathf.Max(MinY, eye.y - down), Mathf.Min(MaxY, eye.y + up));
            foreach (var st in stallSpots)
            {
                var o = new Vector3(p.x - st.x, 0, p.z - st.z);
                if (o.magnitude < 4) { var n = o.sqrMagnitude > 1e-4f ? o.normalized : Vector3.forward; p.x = st.x + n.x * 4; p.z = st.z + n.z * 4; }
            }
            b.basePos = p;
        }

        /// The counter always matches the balloons that exist: missing ones are replaced at once.
        void Maintain()
        {
            balloons.RemoveAll(b => b.t == null);
            if (Stage != 5)
            {
                int want = Mathf.Min(visible, def.goal - done);
                for (int i = balloons.Count; i < want; i++) { if (i == 0 && done > 0) SpawnInView(); else Spawn(); }
            }
            else if (standSpawned && balloons.Count < 4 - standPopped) SpawnInView();
        }

        /// A balloon in view for the failsafe: well away from the crosshair, so the child still aims at it.
        void SpawnInView()
        {
            float side = Random.value < .5f ? -1 : 1;
            var at = pos + Vector3.up * 1.5f + Quaternion.Euler(-Random.Range(10f, 22f), yaw + side * Random.Range(26f, 34f), 0) * Vector3.forward * 8;
            Spawn(at);
        }

        /// No balloon may appear on or near the crosshair: it is turned aside round the eye until it is clear.
        float Clear => Mathf.Max(24, magnet + 14);
        void AwayFromCrosshair(Balloon b)
        {
            var eye = pos + Vector3.up * 1.5f;
            var fwd = Quaternion.Euler(-pitch, yaw, 0) * Vector3.forward;
            for (int i = 0; i < 8; i++)
            {
                var d = b.basePos - eye;
                float ang = Vector3.Angle(fwd, d);
                if (ang >= Clear) return;
                float sign = Vector3.Cross(fwd, d).y >= 0 ? 1 : -1;
                b.basePos = eye + Quaternion.Euler(0, sign * (Clear - ang + 4), 0) * d;
                Keep(b);
            }
        }

        void Spawn() => Spawn(null);

        void Spawn(Vector3? fixedAt)
        {
            Vector3 at;
            if (fixedAt.HasValue) at = fixedAt.Value;
            else if (Stage == 5)
            {
                var s = stands[stand];
                int k = standPopped + balloons.Count;
                at = s + new Vector3((k % 4 - 1.5f) * 1.9f, 3.2f + (k % 2) * 1.2f, 6.5f);
            }
            else if (Stage == 6)
            {
                at = new Vector3(Random.Range(-9f, 9f), Random.Range(2.2f, 4.5f), pos.z + Random.Range(10f, 18f));
            }
            else
            {
                Vector3 best = Vector3.zero; float bestScore = -1;
                for (int tries = 0; tries < 12; tries++)
                {
                    float y = Random.Range(-yawRange, yawRange), p = Random.Range(pitchMin, pitchMax);
                    var cand = pos + Vector3.up * 1.5f + Quaternion.Euler(-p, y, 0) * Vector3.forward * (dist + Random.Range(-1.5f, 2f));
                    float score = 100;
                    foreach (var b in balloons) score = Mathf.Min(score, (b.basePos - cand).magnitude);
                    if (Stage >= 4) score += Mathf.Abs(Mathf.DeltaAngle(yaw, y)) * .05f;   // make the child turn
                    if (score > bestScore) { bestScore = score; best = cand; }
                }
                at = best;
            }
            var t = new GameObject("balloon").transform;
            t.SetParent(transform, false);
            t.position = at;
            var c = colors[Random.Range(0, colors.Length)];
            var skin = Toy.Part(t, Toy.Prim(PrimitiveType.Sphere), c, Vector3.zero, new Vector3(radius * 2, radius * 2.3f, radius * 2), default, .93f, .12f);
            skin.name = "skin";
            Toy.Part(t, Toy.Cone(), Color.Lerp(c, Color.black, .15f), new Vector3(0, -radius * 1.15f - .12f, 0), new Vector3(.3f, .22f, .3f), default, .7f, 0, false);
            BalloonString.Make(t, radius);
            var drift = Stage == 6 ? new Vector3(Random.value < .5f ? -1.2f : 1.2f, 0, 0) : Stage == 7 ? Vector3.Scale(Random.insideUnitSphere, new Vector3(.8f, .25f, .8f)) : Vector3.zero;
            var nb = new Balloon { t = t, basePos = at, drift = drift, r = radius, phase = Random.value * 6 };
            Keep(nb);
            AwayFromCrosshair(nb);
            t.position = nb.basePos;
            balloons.Add(nb);
            Ui.Tween(.5f, k => { if (t != null) t.localScale = Vector3.one * Ui.Back(k); }, null, false);
        }

        void Pop(Balloon b)
        {
            Fx3D.Burst(b.t.position, null, 70, 6, .2f);
            Fx3D.Burst(b.t.position, Color.white, 18, 3.5f, .3f);
            for (int i = 0; i < 6; i++) Fx3D.Puff(b.t.position + Random.insideUnitSphere * b.r);
            Sound.Play("pop", 1, Random.Range(.9f, 1.15f));
            Destroy(b.t.gameObject);
            balloons.Remove(b);
            Collect();
            if (Stage == 5)
            {
                standPopped++;
                if (standPopped >= 4 && stand < stands.Count - 1) { stand++; standPopped = 0; standSpawned = false; Stands(); Sound.Play("ding"); }
            }
            Maintain();
        }

        void Stands()
        {
            for (int i = 0; i < standGlow.Count; i++) standGlow[i].gameObject.SetActive(i == stand);
        }

        // ---------------------------------------------------------------- play
        public override void Tick(PadState p, float dt)
        {
            // walking (stages 6 to 8): the left stick moves where the camera looks
            if (Stage >= 5)
            {
                var m = Quaternion.Euler(0, yaw, 0) * new Vector3(p.ls.x, 0, p.ls.y);
                pos += m * 3.2f * dt;
                if (Stage == 6) { pos.x = Mathf.Clamp(pos.x, -2.6f, 2.6f); pos.z = Mathf.Clamp(pos.z, 0, 78); }
                else { var f = new Vector3(pos.x, 0, pos.z); if (f.magnitude > bound) pos = f.normalized * bound; }
            }
            yaw += p.rs.x * 85 * dt;
            pitch = Mathf.Clamp(pitch + p.rs.y * 55 * dt, -12, 45);

            // float the balloons
            float t = Time.time;
            foreach (var b in balloons)
            {
                float amt = Stage == 1 ? driftAmt : .3f;
                b.basePos += b.drift * dt;
                Keep(b);
                b.t.position = b.basePos + new Vector3(Mathf.Sin(t * .7f + b.phase) * amt, Mathf.Sin(t * 1.1f + b.phase) * .25f, 0);
                b.t.rotation = Quaternion.Euler(Mathf.Sin(t * 1.3f + b.phase * 2) * 7, 0, Mathf.Sin(t + b.phase) * 9);
                var sk = b.t.Find("skin");
                if (sk != null) sk.localScale = new Vector3(b.r * 2 * (1 + .03f * Mathf.Sin(t * 3 + b.phase)), b.r * 2.3f * (1 - .03f * Mathf.Sin(t * 3 + b.phase)), b.r * 2);
            }
            // failsafe: the counter always matches the balloons that exist; a lost one comes back in view
            Maintain();
            // nobody hit for 15 seconds: the nearest balloon floats gently to the middle of the view
            if (SinceHit > 15 && balloons.Count > 0)
            {
                var nb = Nearest(out _);
                var goal = cam.transform.position + Quaternion.Euler(-pitch + 9, yaw + 11, 0) * Vector3.forward * 7.5f;
                nb.basePos = Vector3.MoveTowards(nb.basePos, goal, 1.3f * dt);
                nb.drift = Vector3.zero;
            }

            // at a stand in stage 6, the balloons rise as the child arrives
            bool atStand = false;
            if (Stage == 5)
            {
                atStand = (Flat(stands[stand] - pos)).magnitude < 2.4f;
                if (atStand && !standSpawned && standPopped < 4) { standSpawned = true; for (int i = 0; i < 4 - standPopped; i++) Spawn(); }
                need = atStand || balloons.Count > 0 && Flat(stands[stand] - pos).magnitude < 4 ? new Need(Part.RS | Part.R2, Hint.AimShoot, Stages.AimShoot) : new Need(Part.LS, Hint.LeftAny, Stages.WalkToStand);
            }

            Aim();
            // the magnet pulls the crosshair onto a nearby balloon
            var tb = Nearest(out float ang);
            bool stickMoving = p.rs.magnitude > .15f;
            if (stickMoving) lastStick = Time.time;
            stageTime += dt;
            if (tb != null && magnet > 0 && ang < magnet && stickMoving)
            {
                var to = tb.t.position - cam.transform.position;
                float wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float wantPitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                float rate = def.assist * 160 * (1.1f - ang / magnet) * dt;
                yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, rate);
                pitch = Mathf.MoveTowards(pitch, wantPitch, rate);
                Aim();
            }
            onTarget = tb != null && ang < Mathf.Atan2(tb.r * 1.3f, (tb.t.position - cam.transform.position).magnitude) * Mathf.Rad2Deg + 2.5f;
            target = tb != null ? tb.t.position : Stage == 5 ? stands[stand] + Vector3.up : (Vector3?)null;
            if (Stage == 5 && !atStand && balloons.Count == 0) target = stands[stand] + Vector3.up;

            bool grace = stageTime < 2;   // nothing can pop in the first two seconds
            if (autoPop)
            {
                // pops only when the child's own stick brought the crosshair onto the balloon
                bool aimedByChild = Time.time - lastStick < .5f;
                lookOn = onTarget && aimedByChild && !grace ? lookOn + dt : 0;
                if (lookOn > .15f && tb != null) { lookOn = 0; Pop(tb); }
            }
            else if (p.r2 >= Pad.TriggerOn && prevR2 < Pad.TriggerOn && !grace)
            {
                if (onTarget && tb != null) Pop(tb);
                else { Fx3D.Burst(cam.transform.position + cam.transform.forward * 5, Color.white, 12, 1.5f, .12f); Sound.Play("puff", .6f); }
            }
            prevR2 = p.r2;
            if (done >= def.goal && !complete)
            {
                complete = true;
                for (int i = 0; i < 6; i++) Fx3D.Burst(cam.transform.position + cam.transform.forward * 8 + Random.insideUnitSphere * 4, null, 80, 7, .25f);
                Sound.Play("confetti");
            }
        }

        void Aim()
        {
            cam.transform.position = pos + Vector3.up * 1.5f;
            cam.transform.rotation = Quaternion.Euler(-pitch, yaw, 0);
            cam.fieldOfView = 60;
        }

        public override string CheckTargets()
        {
            var eye = pos + Vector3.up * 1.5f;
            foreach (var b in balloons)
            {
                if (b.t == null) return "a balloon is gone but not counted";
                var p = b.t.position;
                var d = p - eye; float h = new Vector2(d.x, d.z).magnitude;
                float elev = Mathf.Atan2(d.y, h) * Mathf.Rad2Deg;
                if (p.y < 1) return "balloon too low " + p;
                if (p.y > 9) return "balloon too high " + p;
                if (elev > 44 || elev < -11) return "balloon outside the camera range, elevation " + elev.ToString("0");
                if (Stage != 6 && new Vector2(p.x, p.z).magnitude > 17) return "balloon outside the play area " + p;
                if (Stage == 6 && Mathf.Abs(p.x) > 9) return "balloon off the walkway " + p;
                foreach (var st in stallSpots) if (new Vector2(p.x - st.x, p.z - st.z).magnitude < 3.5f) return "balloon inside a stall " + p;
            }
            int left = def.goal - done;
            int expected = Stage == 5 ? (standSpawned ? 4 - standPopped : 0) : Mathf.Min(visible, left);
            if (!complete && balloons.Count < expected) return "counter " + done + "/" + def.goal + " but only " + balloons.Count + " balloons";
            return null;
        }

        Balloon Nearest(out float ang)
        {
            Balloon best = null; ang = 999;
            foreach (var b in balloons)
            {
                float a = Vector3.Angle(cam.transform.forward, b.t.position - cam.transform.position);
                if (a < ang) { ang = a; best = b; }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        // ---------------------------------------------------------------- self-test bot
        bool shotLast;
        float botRest;
        int botDone;
        public override PadState Bot(float dt)
        {
            var p = new PadState();
            // a short pause after each pop, closer to how a child plays (and the screenshots show balloons)
            if (done != botDone) { botDone = done; botRest = .6f; }
            if (botRest > 0) { botRest -= dt; return p; }
            if (Stage == 5 && balloons.Count == 0)
            {
                var to = Flat(stands[stand] - pos);
                float wy = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                p.rs.x = Mathf.Clamp(Mathf.DeltaAngle(yaw, wy) / 25, -1, 1);
                var local = Quaternion.Euler(0, -yaw, 0) * to.normalized;
                if (to.magnitude > 1.2f) p.ls = new Vector2(local.x, local.z).normalized;
                return p;
            }
            if (Stage == 6) p.ls = new Vector2(0, .4f);
            var b = Nearest(out float ang);
            if (b == null) return p;
            var d = b.t.position - cam.transform.position;
            float wantYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float wantPitch = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            p.rs = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(yaw, wantYaw) / 12, -1, 1), Mathf.Clamp((wantPitch - pitch) / 12, -1, 1));
            // a child's thumb is never perfectly still: keep a gentle push towards the balloon while aiming
            if (p.rs.magnitude < .25f && ang > .3f) p.rs = p.rs.sqrMagnitude > 1e-6f ? p.rs.normalized * .25f : p.rs;
            if (onTarget && !autoPop) { p.r2 = shotLast ? 0 : 1; shotLast = !shotLast; }
            else shotLast = false;
            return p;
        }
    }


}
