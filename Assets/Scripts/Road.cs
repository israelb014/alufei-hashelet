using System.Collections.Generic;
using UnityEngine;

namespace Alufei
{
    /// Driving track: a chunky toy car on very wide rainbow roads. The car lives in road coordinates (distance
    /// along the loop and offset from the middle), so it can never leave the road and never reach an end.
    public class Road : World
    {
        public const string StopHere = "עצרו על הקו הצהוב";

        readonly List<Vector3> pts = new List<Vector3>();
        float[] yaw, curve;   // degrees, and radians per metre
        float length, width;
        Transform car, body;
        readonly List<Transform> wheels = new List<Transform>();
        float s, d, err, v, wheelSpin, bumpAt = -10, carYawSmooth;
        Vector3 camPos;
        bool auto, brakeStage, gasStage;
        float vmax = 5, release = 3.5f;
        int Stage => def.index;

        class Coin { public float s, d; public Transform t; }
        readonly List<Coin> coins = new List<Coin>();
        class Line { public float s; public Transform t; }
        readonly List<Line> lines = new List<Line>();
        int linesLeft;
        float stoppedFor;

        public override void Build()
        {
            Setup();
            if (data == null) Layout(); else Load(data);
            Dynamic();
        }

        void Setup()
        {
            auto = Stage <= 1;
            gasStage = !auto;
            brakeStage = Stage == 5 || Stage == 7;
            width = Stage == 6 ? 7.5f : Stage == 7 ? 8.5f : 10.5f;
            vmax = new[] { 9f, 9f, 10, 8, 10, 10, 13, 12 }[Stage];   // twice the speeds of 1.0
            release = brakeStage ? 1.6f : 7f;   // quick but smooth slow-down when the trigger is let go
        }

        /// The static part: the loop, the road, the town round it. The composer builds it into the scene.
        public void Layout()
        {
            if (yaw == null) Setup();
            var sun = Toy.Environment(Ui.Hex("#8FD0FF"), Ui.Hex("#D6EEFF"), Ui.Hex("#83C964"), Ui.Hex("#DCEFFF"), 50, 180, new Vector3(48, -40, 0));
            sun.transform.SetParent(transform, false);
            MakeTrack();
            DrawTrack();
        }

        public void Export(StageData d)
        {
            d.track = 1; d.index = Stage; d.width = width;
            d.trackPts.AddRange(pts);
            for (int i = 0; i < cheerSpots.Count; i++) { d.cheerModels.Add(cheerSpots[i].model); d.cheers.Add(cheerSpots[i].at); }
        }

        void Load(StageData d)
        {
            pts.AddRange(d.trackPts);
            float total = 0;
            for (int i = 0; i < pts.Count; i++) total += Vector3.Distance(pts[i], pts[(i + 1) % pts.Count]);
            Prepare(total / pts.Count);
            for (int i = 0; i < d.cheers.Count; i++) cheerSpots.Add((d.cheerModels[i], d.cheers[i]));
        }

        readonly List<(string model, Vector4 at)> cheerSpots = new List<(string, Vector4)>();

        void Dynamic()
        {
            foreach (var (m, at) in cheerSpots) Cheer.Make(transform, m, at, at.w);
            MakeCar();
            if (Stage == 2 || Stage == 5) { linesLeft = def.goal; AddLine(26); }
            else if (Stage == 7) { linesLeft = 2; AddLine(110); }
            if (Stage != 2 && Stage != 5) for (int i = 0; i < 6; i++) AddCoin(26 + i * 18, i);
            camPos = Pos(s - 8, 0) + Vector3.up * 3.5f;
            need = Stage <= 1 ? new Need(Part.LS, Hint.LeftLR, def.intro) : Stage == 2 ? new Need(Part.R2, Hint.R2Press, Stages.Gas) : new Need(Part.LS | Part.R2, Hint.GasSteer, Stages.GasSteer);
        }

        // ---------------------------------------------------------------- the loop
        void MakeTrack()
        {
            var raw = new List<Vector3>();
            int n = 2000;
            if (Stage == 0 || Stage == 2)
            {
                // a stadium: two long straights and wide turns; the stage happens on the first straight
                float L = 420, R = 46;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n * (2 * L + 2 * Mathf.PI * R);
                    Vector3 p;
                    if (u < L) p = new Vector3(0, 0, u);
                    else if (u < L + Mathf.PI * R) { float a = (u - L) / R; p = new Vector3(R - R * Mathf.Cos(a), 0, L + R * Mathf.Sin(a)); }
                    else if (u < 2 * L + Mathf.PI * R) p = new Vector3(2 * R, 0, L - (u - L - Mathf.PI * R));
                    else { float a = (u - 2 * L - Mathf.PI * R) / R; p = new Vector3(R + R * Mathf.Cos(a), 0, -R * Mathf.Sin(a)); }
                    raw.Add(p);
                }
            }
            else
            {
                float R0 = new[] { 0, 72f, 0, 70f, 58f, 64f, 54f, 33f }[Stage];
                float A = new[] { 0, 9f, 0, 9f, 13f, 10f, 13f, 6f }[Stage];
                int k = new[] { 0, 3, 0, 3, 4, 3, 5, 3 }[Stage];
                for (int i = 0; i < n; i++)
                {
                    float a = -i / (float)n * Mathf.PI * 2;
                    float r = R0 + A * Mathf.Sin(k * a + 1);
                    raw.Add(new Vector3(Mathf.Cos(a) * r - R0, 0, Mathf.Sin(a) * r * 1.15f));
                }
            }
            // resample every metre
            float total = 0;
            for (int i = 0; i < raw.Count; i++) total += Vector3.Distance(raw[i], raw[(i + 1) % raw.Count]);
            int count = Mathf.RoundToInt(total);
            float step = total / count, acc = 0;
            int j = 0;
            pts.Add(raw[0]);
            for (int c = 1; c < count; c++)
            {
                float want = c * step;
                while (true)
                {
                    float seg = Vector3.Distance(raw[j], raw[(j + 1) % raw.Count]);
                    if (acc + seg >= want) { pts.Add(Vector3.Lerp(raw[j], raw[(j + 1) % raw.Count], (want - acc) / seg)); break; }
                    acc += seg; j++;
                }
            }
            Prepare(step);
        }

        /// Length, heading and curvature of the loop, from its points (also for a loop read from the scene).
        void Prepare(float step)
        {
            length = pts.Count * step;
            yaw = new float[pts.Count]; curve = new float[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                var t = pts[(i + 1) % pts.Count] - pts[(i - 1 + pts.Count) % pts.Count];
                yaw[i] = Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg;
            }
            for (int i = 0; i < pts.Count; i++)
            {
                float dy = Mathf.DeltaAngle(yaw[(i - 2 + pts.Count) % pts.Count], yaw[(i + 2) % pts.Count]);
                curve[i] = dy * Mathf.Deg2Rad / (4 * step);
            }
        }

        float Wrap(float x) { x %= length; return x < 0 ? x + length : x; }
        int Idx(float at) => Mathf.FloorToInt(Wrap(at) / length * pts.Count) % pts.Count;

        float YawAt(float at)
        {
            float f = Wrap(at) / length * pts.Count;
            int i = Mathf.FloorToInt(f) % pts.Count;
            return Mathf.LerpAngle(yaw[i], yaw[(i + 1) % pts.Count], f - Mathf.Floor(f));
        }

        Vector3 Pos(float at, float off)
        {
            float f = Wrap(at) / length * pts.Count;
            int i = Mathf.FloorToInt(f) % pts.Count;
            var p = Vector3.Lerp(pts[i], pts[(i + 1) % pts.Count], f - Mathf.Floor(f));
            float y = YawAt(at) * Mathf.Deg2Rad;
            var right = new Vector3(Mathf.Cos(y), 0, -Mathf.Sin(y));
            return p + right * off;
        }

        List<Vector3> Offset(float off)
        {
            var l = new List<Vector3>(pts.Count);
            for (int i = 0; i < pts.Count; i++) { float y = yaw[i] * Mathf.Deg2Rad; l.Add(pts[i] + new Vector3(Mathf.Cos(y), 0, -Mathf.Sin(y)) * off); }
            return l;
        }

        void DrawTrack()
        {
            Ground.Disc(transform, new Vector3(0, -.06f, 0), 900, Ground.Make(Ui.Hex("#7CC85A"), Ui.Hex("#A6DB78"), 120, .04f));
            var lanes = Toy.Stripes(new[] { Ui.Hex("#FF5A5A"), Ui.Hex("#FFD23F"), Ui.Hex("#43C463"), Ui.Hex("#3D8BFF") }, 64, 4);   // bright primaries
            Toy.Mesh(transform, Toy.Ribbon(pts, width, .03f, true), Toy.TexLit(lanes, .15f));
            var curbTex = new Texture2D(4, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            curbTex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white, Ui.Hex("#FF7A7A"), Ui.Hex("#FF7A7A"), Ui.Hex("#FF7A7A"), Ui.Hex("#FF7A7A") });
            curbTex.Apply();
            var curbMat = Toy.TexLit(curbTex, .2f);
            foreach (float side in new[] { -1f, 1f })
            {
                var edge = Offset(side * (width / 2 + .45f));
                var m = Toy.Ribbon(edge, .9f, .12f, true, .25f);
                Toy.Mesh(transform, m, curbMat);
            }
            // cones and trees along the outside
            var rnd = new System.Random(20 + Stage);
            for (int i = 0; i < pts.Count; i += 16)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    var p = Pos(i, side * (width / 2 + 1.6f));
                    Models.Fit("car/item-cone", Toy.Decor(transform), p, 1.05f, i * 13, true, .01f);
                }
                var tp = Pos(i + 8, (rnd.Next(2) == 0 ? -1 : 1) * (width / 2 + 7 + (float)rnd.NextDouble() * 10));
                if (FarFromRoad(tp, width / 2 + 5)) Toy.Tree(transform, tp, 1.6f + (float)rnd.NextDouble(), rnd.Next(2) == 0 ? Ui.Hex("#6CC56A") : Ui.Hex("#83D26B"));
                if (i % 48 == 0)
                {
                    var bp = Pos(i + 20, (rnd.Next(2) == 0 ? -1 : 1) * (width / 2 + 4));
                    if (FarFromRoad(bp, width / 2 + 3)) Toy.Bush(transform, bp, 1.2f, Ui.Hex("#5DB85B"), Ui.Hex("#FF7EB6"));
                }
            }
            for (int i = 0; i < 10; i++) Toy.Cloud(transform, new Vector3(-150 + i * 40, 35 + (i % 3) * 5, 120 + (i % 2) * 60), 6 + i % 3);
            Town(rnd);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                Toy.Ball(transform, Ui.Hex("#9ED98A"), new Vector3(Mathf.Cos(a) * 260, -10, Mathf.Sin(a) * 260 + 150), new Vector3(120, 50, 90), .05f);
            }
        }

        /// A toy town round the road: houses, bridges over the road, flags, and little people cheering.
        void Town(System.Random rnd)
        {
            var decor = Toy.Decor(transform);
            string[] houses = { "city/building-type-a", "city/building-type-b", "city/building-type-c", "city/building-type-d", "city/building-type-e", "city/building-type-f", "city/building-type-g", "city/building-type-h" };
            int k = 0;
            for (int i = 10; i < pts.Count; i += 26)
            {
                float side = (k++ % 2 == 0) ? 1 : -1;
                float off = side * (width / 2 + 15 + (float)rnd.NextDouble() * 6);
                var p = Pos(i, off);
                if (!FarFromRoad(p, width / 2 + 11)) continue;
                Models.Fit(houses[k % houses.Length], decor, p, 7.5f + (float)rnd.NextDouble() * 2, YawAt(i) + (side > 0 ? -90 : 90), true, .02f);
            }
            // bridges the car drives under
            foreach (float f in new[] { .3f, .68f })
            {
                float at = length * f;
                var c = Pos(at, 0);
                var q = Quaternion.Euler(0, YawAt(at), 0);
                var b = new GameObject("bridge").transform; b.SetParent(decor, false); b.position = c; b.rotation = q;
                float span = width + 6;
                foreach (float sx in new[] { -1f, 1f })
                {
                    Toy.Block(b, Ui.Hex("#FFB547"), new Vector3(sx * span / 2, 3.4f, 0), new Vector3(1.4f, 6.8f, 2.2f), 0, .35f);
                    Toy.Block(b, Ui.Hex("#FF8A3D"), new Vector3(sx * span / 2, 7.2f, 0), new Vector3(1.8f, .8f, 2.6f), 0, .3f);
                }
                Toy.Block(b, Ui.Hex("#4FA8FF"), new Vector3(0, 7.1f, 0), new Vector3(span + 1, .9f, 2.4f), 0, .35f);
                for (int r = -6; r <= 6; r++) Toy.Block(b, Color.white, new Vector3(r * span / 13f, 7.95f, 1.05f), new Vector3(.18f, .9f, .18f), 0, .08f);
                Toy.Block(b, Color.white, new Vector3(0, 8.35f, 1.05f), new Vector3(span, .18f, .18f), 0, .08f);
                Models.Fit("plat/flag", b, new Vector3(-span / 2, 7.6f, 0), 2.4f, 90);
                Models.Fit("plat/flag", b, new Vector3(span / 2, 7.6f, 0), 2.4f, -90);
            }
            // flags and banners along the road
            for (int i = 6; i < pts.Count; i += 22)
            {
                float side = (i / 22) % 2 == 0 ? 1 : -1;
                var p = Pos(i, side * (width / 2 + 3.2f));
                Models.Fit(i % 44 == 6 ? "town/banner-red" : "plat/flag", decor, p, 2.6f, YawAt(i) + (side > 0 ? -90 : 90), true, .015f);
            }
            // little people cheering in groups
            string[] people = { "mini/character-female-a", "mini/character-male-a", "mini/character-female-b", "mini/character-male-b", "mini/character-male-c", "mini/character-female-c" };
            int g = 0;
            for (int i = 40; i < pts.Count; i += 64)
            {
                float side = (g++ % 2 == 0) ? -1 : 1;
                for (int j = 0; j < 3; j++)
                {
                    var p = Pos(i + j * 1.6f, side * (width / 2 + 4.6f + (j % 2) * .8f));
                    cheerSpots.Add((people[(g * 3 + j) % people.Length], new Vector4(p.x, p.y, p.z, YawAt(i) + (side > 0 ? -90 : 90))));
                }
            }
        }

        bool FarFromRoad(Vector3 p, float min)
        {
            for (int i = 0; i < pts.Count; i += 3) if ((pts[i] - p).sqrMagnitude < min * min) return false;
            return true;
        }

        void MakeCar()
        {
            car = new GameObject("car").transform;
            car.SetParent(transform, false);
            body = new GameObject("body").transform; body.SetParent(car, false);
            var model = Models.FitLength("car/vehicle-suv", body, Vector3.zero, 3.5f, 0);
            Models.Tint(model, Color.white);
            // the wheels become their own pivots on the car, so they can spin and steer while the body wobbles
            var found = new List<Transform>();
            foreach (var n in new[] { "wheel-fl", "wheel-fr", "wheel-bl", "wheel-br" })
                foreach (var t in model.GetComponentsInChildren<Transform>()) if (t.name.StartsWith(n)) { found.Add(t); break; }
            foreach (var w in found)
            {
                var r = w.GetComponent<Renderer>();
                var pivot = new GameObject("wheel").transform;
                pivot.SetParent(car, false);
                pivot.position = r != null ? r.bounds.center : w.position;
                pivot.rotation = car.rotation;
                w.SetParent(pivot, true);
                wheels.Add(pivot);
                wheelRest.Add(pivot.localPosition);
            }
            s = 2; d = 0; err = 0; v = auto ? vmax : 0;
        }

        readonly List<Vector3> wheelRest = new List<Vector3>();
        float pitchV, pitchNow, rollNow, puffAt, lastV, windAt;
        public float SpeedFrac => Mathf.Clamp01(v / Mathf.Max(1, vmax));

        void AddCoin(float at, int k)
        {
            float off = Stage == 0 ? (k % 2 == 0 ? 2.6f : -2.6f) : Mathf.Clamp(1.8f * Mathf.Sin(k * 1.3f), -width / 2 + 1.6f, width / 2 - 1.6f);
            var t = new GameObject("coin").transform;
            t.SetParent(transform, false);
            t.position = Pos(at, off) + Vector3.up * 1.1f;
            t.rotation = Quaternion.Euler(0, YawAt(at), 0);
            var inner = new GameObject("spin").transform; inner.SetParent(t, false);
            var coin = Models.Fit("quat/Coin", inner, new Vector3(0, -.7f, 0), 1.4f);
            Models.Tint(coin, Ui.Hex("#FFC93C"), .35f);
            inner.gameObject.AddComponent<Spin>().speed = 160;
            Fx3D.Glow(t, Vector3.zero, 2.8f, Ui.Hex("#FFE27A").A(.7f));
            coins.Add(new Coin { s = at, d = off, t = t });
        }

        int coinK = 6;

        void AddLine(float at)
        {
            var t = new GameObject("stopLine").transform;
            t.SetParent(transform, false);
            t.position = Pos(at, 0) + Vector3.up * .06f;
            t.rotation = Quaternion.Euler(0, YawAt(at), 0);
            Toy.Part(t, Toy.Prim(PrimitiveType.Cube), Ui.Hex("#FFFFFF"), Vector3.zero, new Vector3(width, .05f, 1.3f), default, .3f, .9f, false);
            Toy.Part(t, Toy.Prim(PrimitiveType.Cube), Ui.Hex("#FFD23F"), new Vector3(0, .01f, 0), new Vector3(width, .05f, .5f), default, .3f, 1.2f, false);
            foreach (float side in new[] { -1f, 1f })
            {
                Toy.Part(t, Toy.Prim(PrimitiveType.Cylinder), Ui.Hex("#FFFFFF"), new Vector3(side * (width / 2 + .9f), 1.2f, 0), new Vector3(.3f, 1.2f, .3f));
                Toy.Ball(t, Ui.Hex("#FFD23F"), new Vector3(side * (width / 2 + .9f), 2.6f, 0), .8f, .6f);
                Fx3D.Glow(t, new Vector3(side * (width / 2 + .9f), 2.6f, 0), 3, Ui.Gold.A(.8f));
            }
            Fx3D.Glow(t, new Vector3(0, .6f, 0), width * .9f, Ui.Gold.A(.35f));
            lines.Add(new Line { s = at, t = t });
        }

        // ---------------------------------------------------------------- play
        public override void Tick(PadState p, float dt)
        {
            float steer = p.ls.x;
            float k = curve[Idx(s)];
            // speed
            if (auto) v = Mathf.MoveTowards(v, vmax, dt * vmax / 1.5f);
            else
            {
                float gas = p.r2 >= .08f ? p.r2 : 0;
                float targetV = gas * vmax;
                if (targetV > v) v = Mathf.MoveTowards(v, targetV, dt * vmax / 1.5f);   // full speed in about 1.5 s
                else v = Mathf.MoveTowards(v, targetV, dt * release);
                if (brakeStage && p.l2 > .05f) v = Mathf.MoveTowards(v, 0, dt * 14 * p.l2);
            }
            // heading in road coordinates
            float turn = 1.05f * Mathf.Clamp(v / 3, .35f, 1);
            if (Stage == 2) steer = 0;
            err += steer * turn * dt;
            float a = def.assist * (1 - Mathf.Abs(steer) * .75f);
            if (Stage == 2) a = 1;
            float wantErr = Mathf.Atan(-d * .12f);
            err += (wantErr - err) * Mathf.Clamp01(a * 2.6f * dt);
            float ds = Mathf.Cos(err) * v * dt / Mathf.Max(.3f, 1 - k * d);
            err -= k * ds;
            err = Mathf.Clamp(err, -.8f, .8f);
            d += Mathf.Sin(err) * v * dt;
            s = Wrap(s + ds);
            float half = width / 2 - 1.15f;
            if (Mathf.Abs(d) > half)
            {
                // soft bumper: just slows down gently and turns the car back in
                d = Mathf.Sign(d) * half;
                err *= .3f;
                if (Mathf.Sign(err) == Mathf.Sign(d)) err = 0;
                v *= Mathf.Exp(-dt * 1.8f);
                if (Time.time - bumpAt > .8f) { bumpAt = Time.time; Sound.Play("bump", .7f); }
            }

            // place the car
            float roadYaw = YawAt(s);
            float carYaw = roadYaw + err * Mathf.Rad2Deg;
            carYawSmooth = Mathf.LerpAngle(carYawSmooth, carYaw, 1 - Mathf.Exp(-dt * 12));
            car.position = Pos(s, d);
            car.rotation = Quaternion.Euler(0, carYawSmooth, 0);
            float squash = Time.time - bumpAt < .3f ? Mathf.Sin((Time.time - bumpAt) / .3f * Mathf.PI) * .08f : 0;
            body.localScale = new Vector3(1 + squash, 1 - squash, 1);
            // suspension: the body pitches with speeding up and slowing down, rolls into turns, then settles
            float accel = (v - lastV) / Mathf.Max(dt, 1e-4f);
            lastV = v;
            pitchV += (-accel * .9f - pitchNow * 60 - pitchV * 9) * dt;
            pitchNow += pitchV * dt;
            rollNow = Mathf.Lerp(rollNow, steer * Mathf.Clamp01(v / 3) * 4, 1 - Mathf.Exp(-dt * 6));
            body.localRotation = Quaternion.Euler(Mathf.Clamp(pitchNow, -6, 6), 0, -rollNow);
            body.localPosition = Vector3.up * (Mathf.Sin(Time.time * 9) * .015f * Mathf.Clamp01(v / 4));
            // dust puffs behind the wheels when the car pulls away, turns hard or bumps
            if (v > 1.2f && (accel > 1 || Mathf.Abs(steer) > .6f || Time.time - bumpAt < .3f) && Time.time > puffAt)
            {
                puffAt = Time.time + .1f;
                for (int i = 2; i < wheels.Count; i++) Fx3D.Puff(wheels[i].position + Vector3.up * .1f);
            }
            wheelSpin += v * dt / .42f * Mathf.Rad2Deg;
            for (int i = 0; i < wheels.Count; i++)
                wheels[i].localRotation = Quaternion.Euler(0, i < 2 ? steer * 25 : 0, 0) * Quaternion.Euler(wheelSpin, 0, 0);

            // chase camera
            var fwd = Quaternion.Euler(0, carYawSmooth, 0) * Vector3.forward;
            // a sense of speed: the camera pulls back a little and the view widens as the car goes faster
            float frac = SpeedFrac;
            var want = car.position - fwd * (7.8f + 1.8f * frac) + Vector3.up * (3.4f + .4f * frac);
            camPos = Vector3.Lerp(camPos, want, 1 - Mathf.Exp(-dt * 7));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 55 + 13 * frac, 1 - Mathf.Exp(-dt * 4));
            Sound.Engine(frac, v > .3f || auto);
            if (frac > .45f && Time.time > windAt)
            {
                windAt = Time.time + .05f;
                var c = cam.transform;
                Fx3D.Wind(c.position + c.forward * Random.Range(10f, 18f) + c.right * Random.Range(-6f, 6f) + c.up * Random.Range(-1.5f, 3.5f), -fwd * (v * 1.6f + 6));
            }
            cam.transform.position = camPos;
            cam.transform.LookAt(car.position + fwd * 4 + Vector3.up * .8f);

            Coins();
            Lines(p, dt);
            ShowWay();
            // failsafe: coin stages always have coins ahead, stop stages always have the next line
            if (Stage != 2 && Stage != 5) { coins.RemoveAll(c => c.t == null); while (coins.Count < 6) Respawn(); }
            if (linesLeft > 0 && lines.Count == 0) AddLine(s + 30);
            // nothing collected for 15 seconds: the next coin drifts towards the car's lane
            if (SinceHit > 15 && coins.Count > 0)
            {
                Coin next = null; float best = float.MaxValue;
                foreach (var c in coins) { float ah = Ahead(c.s); if (ah > 6 && ah < best) { best = ah; next = c; } }
                if (next != null) { next.d = Mathf.MoveTowards(next.d, d, 2 * dt); next.t.position = Pos(next.s, next.d) + Vector3.up * 1.1f; }
            }
            Needs();
            if (done >= def.goal) complete = true;
            target = null;
        }

        float Ahead(float at) { float x = Wrap(at - s); return x > length / 2 ? x - length : x; }

        void Coins()
        {
            for (int i = coins.Count - 1; i >= 0; i--)
            {
                var c = coins[i];
                float da = Ahead(c.s);
                if (Mathf.Abs(da) < 1.8f && Mathf.Abs(c.d - d) < 1.9f)
                {
                    Fx3D.Burst(c.t.position, Ui.Hex("#FFE27A"), 25, 4, .2f);
                    Sound.Play("coin", 1, 1 + (done % 6) * .05f);
                    Destroy(c.t.gameObject); coins.RemoveAt(i);
                    Collect();
                    Respawn();
                }
                else if (da < -3)
                {
                    // missed: it simply comes round again further on
                    Destroy(c.t.gameObject); coins.RemoveAt(i);
                    Respawn();
                }
            }
        }

        void Respawn()
        {
            float far = s + 26;
            foreach (var c in coins) far = Mathf.Max(far, s + Ahead(c.s));
            AddCoin(far + 18, coinK++);
        }

        void Lines(PadState p, float dt)
        {
            if (lines.Count == 0) return;
            var l = lines[0];
            float da = Ahead(l.s);
            float zone = Stage == 7 ? 4.5f : 3.8f;
            if (v < .3f && Mathf.Abs(da) < zone)
            {
                stoppedFor += dt;
                if (stoppedFor > .25f)
                {
                    stoppedFor = 0;
                    Sound.Play("ding");
                    Fx3D.Burst(l.t.position + Vector3.up, null, 60, 6, .22f);
                    Destroy(l.t.gameObject); lines.RemoveAt(0);
                    Collect();
                    linesLeft--;
                    if (linesLeft > 0) AddLine(s + (Stage == 7 ? 120 : 34));
                }
            }
            else stoppedFor = 0;
            if (lines.Count > 0 && Ahead(lines[0].s) < -zone && v > .4f)
            {
                // passed it: the line moves on ahead, try again, nothing lost
                var m = lines[0];
                Destroy(m.t.gameObject); lines.RemoveAt(0);
                Sound.Play("boing", .6f);
                AddLine(s + 30);
            }
        }

        void Needs()
        {
            if (Stage <= 1 || Stage == 3 || Stage == 4 || Stage == 6) return;
            if (lines.Count == 0) { need = Stage == 2 ? new Need(Part.R2, Hint.R2Press, Stages.Gas) : new Need(Part.LS | Part.R2, Hint.GasSteer, Stages.GasSteer); return; }
            float dist = Ahead(lines[0].s);
            float zone = Stage == 7 ? 4.5f : 3.8f;
            float stopDist = v * v / (2 * (brakeStage ? 5 : release)) + 6;
            bool stoppedShort = v < .3f && dist > zone;
            bool approach = !stoppedShort && dist > -zone && dist < Mathf.Max(9, stopDist);
            if (Stage == 2)
                need = approach ? new Need(Part.R2, Hint.R2Release, Stages.Release) : new Need(Part.R2, Hint.R2Press, Stages.Gas);
            else
                need = approach ? new Need(Part.L2 | Part.LS, Hint.L2Press, Stages.Brake) : new Need(Part.LS | Part.R2, Hint.GasSteer, Stages.GasSteer);
        }

        Guide guide;
        readonly List<Vector3> way = new List<Vector3>();

        /// A trail of light dots along the road to the next coin or stop line, a beam above it, an arrow above the car.
        void ShowWay()
        {
            guide ??= Guide.Make(transform);
            float goalS = float.MaxValue, goalD = 0; Vector3? goal = null;
            foreach (var c in coins) { float a = Ahead(c.s); if (a > 2 && a < goalS) { goalS = a; goalD = c.d; goal = c.t.position; } }
            if (lines.Count > 0) { float a = Ahead(lines[0].s); if (a > -2 && a < goalS) { goalS = a; goalD = 0; goal = Pos(lines[0].s, 0); } }
            way.Clear();
            if (goal.HasValue)
                for (float k = 0; k <= 1.001f; k += 1f / 14) way.Add(Pos(s + goalS * k, Mathf.Lerp(d, goalD, Mathf.SmoothStep(0, 1, k))));
            guide.Show(way, goal, car.position + Vector3.up * 3.1f, 2.2f, .9f);
        }

        public override string CheckTargets()
        {
            float half = width / 2 - .9f;
            foreach (var c in coins)
            {
                if (c.t == null) return "a coin is gone";
                if (Mathf.Abs(c.d) > half) return "coin off the road, offset " + c.d.ToString("0.0");
                float a = Ahead(c.s);
                if (a < -4 || a > 200) return "coin out of reach, " + a.ToString("0") + " m ahead";
                if (c.t.position.y < .5f || c.t.position.y > 2.5f) return "coin at a bad height";
            }
            if (Stage != 2 && Stage != 5 && coins.Count == 0 && !complete) return "no coins on the road";
            if (linesLeft > 0 && lines.Count == 0 && !complete) return "no stop line";
            return null;
        }

        public override bool Satisfied(PadState p)
        {
            if (need.hint == Hint.L2Press) return p.l2 >= Pad.TriggerOn;
            return base.Satisfied(p);
        }

        // ---------------------------------------------------------------- self-test bot
        public override PadState Bot(float dt)
        {
            var p = new PadState();
            float targetD = 0;
            float best = 30;
            foreach (var c in coins) { float da = Ahead(c.s); if (da > 0 && da < best) { best = da; targetD = c.d; } }
            float wantErr = Mathf.Atan2(targetD - d, 5.5f);
            float k = curve[Idx(s)];
            float turn = 1.05f * Mathf.Clamp(v / 3, .35f, 1);
            p.ls.x = Mathf.Clamp(((wantErr - err) * 3f + k * v / turn), -1, 1);
            if (!auto)
            {
                p.r2 = .85f;
                if (lines.Count > 0)
                {
                    float dist = Ahead(lines[0].s);
                    float decel = brakeStage ? 8 : release;
                    float stop = v * v / (2 * decel);
                    if (dist > -1 && dist < stop + 1.2f) { p.r2 = 0; if (brakeStage) p.l2 = 1; }
                    if (dist < 1.5f && dist > -3 && v < .4f) { p.r2 = 0; if (brakeStage) p.l2 = 1; }
                }
            }
            return p;
        }
    }
}
