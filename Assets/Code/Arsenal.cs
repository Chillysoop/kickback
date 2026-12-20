using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kickback
{
    // All distances and velocities are in world units. Gameplay advances solely
    // through Step. LateUpdate turns the current effects into a single draw call.
    public sealed class Arsenal : MonoBehaviour
    {
        [Range(0, 2)] public int Weapon;
        public bool Muted;
        [Header("Recoil impulse (m/s)")]
        public float RifleKick = .24f;
        public float ScatterKick = 12f;
        public float LauncherKick = 1.9f;
        public float BlastKick = 25.5f;
        [Header("Rocket")]
        public float RocketSpeed = 39f;
        public float CraterRadius = 2.35f;
        public float ForceRadius = 4.75f;

        public float Shake { get; private set; }
        public float Flash { get; private set; }
        public int RocketCount => rocketCount;
        public float Cycle => Period[Weapon];
        public float Cooldown => waits[Weapon];
        public float Ready(int slot)=>Mathf.Clamp01(1-waits[slot]/Period[slot]);
        public Action<Vector2, float> Impact;
        public Motor[] Squad;
        public void MatchTuning(Arsenal source)
        {
            RifleKick=source.RifleKick;ScatterKick=source.ScatterKick;
            LauncherKick=source.LauncherKick;BlastKick=source.BlastKick;
            RocketSpeed=source.RocketSpeed;CraterRadius=source.CraterRadius;ForceRadius=source.ForceRadius;
        }
        // Pure ray query. Return the nearest target distance, capped at length.
        public Func<Vector2, Vector2, float, float, float> PropDistance;

        static readonly float[] Period = { .1f, .55f, .825f };
        readonly float[] waits = new float[3];
        static readonly Vector2 Hand = new Vector2(0f, .12f);
        const float RocketRadius = .105f;
        const int Pellets = 9;
        struct Rocket { public Vector2 head, dir; public float age; }
        struct Pellet { public bool hit; public Vector2 point, normal; }
        readonly Rocket[] rockets = new Rocket[16];
        readonly Pellet[] scatter = new Pellet[Pellets];
        int rocketCount, lastWeapon, facing = 1;
        bool triggerDown;
        float buffered, jetDust, flashRange;
        Vector2 muzzle, flashAim, listener;
        float lastStepTime;
        Foley sound;

        public void Clear()
        {
            Shake = Flash = buffered = jetDust = 0;
            triggerDown = false;
            rocketCount = active = 0;
            Array.Clear(waits, 0, waits.Length);
            sound?.Stop();
            if (mesh) mesh.Clear();
        }

        public void Step(Ground ground, Motor motor, Vector2 aim, bool fire, float dt)
        {
            listener = motor.Pos;
            lastStepTime = Time.unscaledTime;
            if (aim.sqrMagnitude < .01f) aim = new Vector2(facing, 0f);
            else aim.Normalize();
            if (Mathf.Abs(aim.x) > .035f) facing = aim.x > 0 ? 1 : -1;
            Flash = Mathf.Max(0, Flash - dt * 17);
            Shake = Mathf.Max(0, Shake - dt * (4.3f + Shake * 2.3f));
            for (int i = 0; i < waits.Length; ++i)
                waits[i] = Mathf.Max(0, waits[i] - dt);
            if (Weapon != lastWeapon)
            {
                Flash = buffered = 0;
                lastWeapon = Weapon;
            }

            UpdateFX(ground, motor, dt);
            sound?.Thrust(motor.Jetting, motor.Vel.y, Muted, dt);
            for (int i = rocketCount - 1; i >= 0; --i)
            {
                Rocket r = rockets[i];
                float step = RocketSpeed * dt;
                if (Sweep(ground, r.head, r.dir, step, RocketRadius, out Vector2 end))
                {
                    rockets[i] = rockets[--rocketCount];
                    Blast(ground, motor, end);
                    continue;
                }
                if (r.age > 5f)
                {
                    rockets[i] = rockets[--rocketCount];
                    continue;
                }
                var tail = r.head - .43f * r.dir;
                int puffs = Mathf.Max(1, Mathf.CeilToInt(step / .18f));
                for (int j = 0; j < puffs; ++j)
                    Add(Fx.Trail, tail + r.dir * (j * step / puffs),
                        Jitter(.43f) + new Vector2(0, .45f), Rand(.37f, .58f), Rand(.065f, .14f));
                r.head = end;
                r.age += dt;
                rockets[i] = r;
            }

            // Queue a tap during the last 85 ms of recovery. A held trigger
            // never queues an extra discharge after the player releases it.
            if (fire && !triggerDown) buffered = .085f;
            triggerDown = fire;
            if ((fire || buffered > 0) && Cooldown < .00001f)
            {
                waits[Weapon] = Cycle;
                buffered = 0;
                Fire(ground, motor, aim);
            }
            buffered = Mathf.Max(0, buffered - dt);
            if (Flash > 0)
            {
                // Follow the recoiling barrel even during fast airborne passes.
                flashAim = aim;
                muzzle = motor.Pos + Hand + aim * (.985f - Flash * (Weapon == 0 ? .045f : .091f));
            }
        }

        bool Sweep(Ground g, Vector2 p, Vector2 dir, float length, float radius, out Vector2 end)
        {
            bool hit = g.Ray(p, dir, length, radius, out end);
            if (!hit) end = p + dir * length;
            if (PropDistance != null)
            {
                float limit = hit ? Vector2.Distance(p, end) : length;
                float t = PropDistance(p, dir, limit, radius);
                if (t >= 0 && t < limit)
                {
                    end = p + dir * t;
                    return true;
                }
            }
            return hit;
        }

        void Fire(Ground g, Motor motor, Vector2 aim)
        {
            // Sweep from inside the player, even for rockets. Starting at the
            // muzzle would let shots pass through cover at point-blank range.
            Vector2 start = motor.Pos + Hand;
            Flash = flashRange = 1;
            bool buck = Weapon == 1;
            Shake = Mathf.Max(Shake, Weapon == 0 ? .085f : buck ? .49f : .35f);
            if (!Muted) sound?.Play(Weapon, 0, buck ? .78f : Weapon == 0 ? .52f : .62f);
            motor.Kick(-aim * (Weapon == 0 ? RifleKick : buck ? ScatterKick : LauncherKick));
            if (Weapon == 2)
            {
                if (Sweep(g, start, aim, 1, RocketRadius, out Vector2 tip))
                {
                    flashRange = Vector2.Distance(start, tip);
                    Blast(g, motor, tip);
                }
                else if (rocketCount < rockets.Length)
                {
                    rockets[rocketCount++] = new Rocket { head = tip, dir = aim };
                }
            }
            else
            {
                Add(Fx.Shell, start + aim * .44f, new Vector2(-facing * Rand(1.7f, 4), Rand(3.8f, 5.7f))
                    + motor.Vel * .32f, .93f, buck ? .145f : .095f);
                // Resolve the entire fan against one snapshot before cutting.
                // Otherwise the last pellets can tunnel through the first holes.
                int count = buck ? Pellets : 1;
                for (int i = 0; i < count; ++i)
                {
                    Vector2 dir = buck ? Rotate(aim, (i - Pellets / 2) * .046f) : aim;
                    ref Pellet pellet = ref scatter[i];
                    pellet.hit = Sweep(g, start, dir, buck ? 22f : 65f, .018f, out pellet.point);
                    if (pellet.hit)
                    {
                        pellet.normal = g.Gradient(pellet.point);
                        if (Vector2.Dot(pellet.normal, dir) > -.05f) pellet.normal = -dir;
                    }
                    float d = Vector2.Distance(start, pellet.point);
                    if (i == count / 2) flashRange = Mathf.Min(d, 1f);
                    if (d > 1f)
                        Add(Fx.Tracer, start + dir, pellet.point, buck ? .143f : .157f, buck ? .045f : .073f);
                }
                int closest = -1;
                float nearest = 1e5f;
                for (int i = 0; i < count; ++i)
                {
                    Pellet pellet = scatter[i];
                    if (!pellet.hit) continue;
                    float r = buck ? .21f : .128f;
                    float dsq = (pellet.point - start).sqrMagnitude;
                    if (dsq < nearest) { nearest = dsq; closest = i; }
                    g.Cut(pellet.point, r);
                    Chips(pellet.point, pellet.normal, buck ? 3 : 7, r);
                    Impact?.Invoke(pellet.point, r);
                }
                if (closest >= 0) DistantSound(4, scatter[closest].point, .24f);
            }
            muzzle = start + aim * flashRange;
            for (int i = 0; i < (buck ? 7 : 3); ++i)
                Add(Fx.Trail, muzzle, aim * Rand(1.6f, 4.5f) + Jitter(1.6f),
                    Rand(.12f, .31f), Rand(.04f, .11f));
        }

        public void Blast(Ground ground, Motor motor, Vector2 center)
        {
            Vector2 offset = motor.Pos + Hand - center;
            float dist = offset.magnitude;
            float fraction = Mathf.InverseLerp(ForceRadius, .93f, dist);
            if (fraction > 0)
                motor.Kick((dist > .0001f ? offset / dist : Vector2.up) * (BlastKick * fraction));
            // Let a rocket lift the squad without doing friendly damage.
            if (Squad != null) foreach (var other in Squad)
            {
                if (other == null || other == motor) continue;
                Vector2 away=other.Pos+Hand-center;
                float range=away.magnitude;
                if (range<ForceRadius)
                    other.Kick((range>.0001f ? away/range : Vector2.up) *
                        (BlastKick*.68f*Mathf.InverseLerp(ForceRadius,.93f,range)));
            }
            ground.Cut(center, CraterRadius);
            Shake = Mathf.Max(Shake, Mathf.Clamp01(1.12f - dist / 20f));
            DistantSound(3, center, .94f);
            Add(Fx.Burst, center, Vector2.zero, .32f, CraterRadius);
            for (int i = 0; i < 22; ++i)
            {
                Vector2 dir = Rotate(Vector2.right, i * 2.4f);
                Add(Fx.Cloud, center + dir * Rand(.12f, 1.22f),
                    dir * Rand(2, 7f) + Vector2.up * 2, Rand(.4f, .88f), Rand(.33f, .84f));
                Add(Fx.Rock, center + dir * .94f,
                    dir * Rand(6, 18) + Vector2.up * 4, Rand(.45f, 1.13f), Rand(.063f, .238f));
                Add(Fx.Spark, center + dir * .21f, dir * Rand(10, 33f),
                    Rand(.11f, .43f), Rand(.027f, .075f));
            }
            Impact?.Invoke(center, CraterRadius);
        }

        public void ImpactSound(Vector2 p)
        {
            DistantSound(3,p,.5f);
            Shake=Mathf.Max(Shake,.36f*Mathf.Clamp01(1-(p-listener).magnitude/18));
        }
        public void Wreck(Vector2 p)
        {
            Shake=1;
            DistantSound(3,p,1);
            Add(Fx.Burst,p,Vector2.zero,.48f,4);
        }

        void DistantSound(int clip, Vector2 p, float volume)
        {
            if (Muted) return;
            Vector2 delta = p - listener;
            sound?.Play(clip, Mathf.Clamp(delta.x / 16f, -.78f, .78f), volume / (1 + delta.magnitude * .072f));
        }

        // Visual physics. These never feed back into gameplay queries.
        enum Fx { Trail, Jet, Cloud, Spark, Rock, Shell, Tracer, Burst, Hit }
        struct Particle
        {
            public Fx kind;
            public Vector2 p, v;
            public float size, duration, age, spin;
        }
        readonly Particle[] particles = new Particle[768];
        readonly System.Random random = new System.Random(1084);
        int active;
        float Rand(float a, float b) => a + (b - a) * (float)random.NextDouble();
        Vector2 Jitter(float r) => new Vector2(Rand(-r, r), Rand(-r, r));
        static Vector2 Rotate(Vector2 p, float a)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }

        void Add(Fx type, Vector2 p, Vector2 vel, float duration, float size)
        {
            if (active == particles.Length) return;
            particles[active++] = new Particle
            {
                p = p, v = vel, duration = duration, kind = type,
                size = size, spin = Rand(-17, 17)
            };
        }

        void Chips(Vector2 p, Vector2 normal, int count, float r)
        {
            Add(Fx.Hit, p, Vector2.zero, .105f, r * 2.45f);
            Add(Fx.Cloud, p, normal * 2 + Vector2.up, .34f, .27f);
            for (int i = 0; i < count; ++i)
            {
                Vector2 v = Rotate(normal, Rand(-1.35f, 1.35f));
                if ((i & 1) == 1)
                    Add(Fx.Rock, p + v * .05f, v * Rand(1, 7) + Vector2.up, Rand(.22f, .59f), Rand(.033f, .09f));
                else
                    Add(Fx.Spark, p, v * Rand(4, 16), Rand(.08f, .24f), Rand(.015f, .038f));
            }
        }

        void UpdateFX(Ground g, Motor motor, float dt)
        {
            if (motor.LandSpeed > 7f)
            {
                float strength = Mathf.Clamp01(motor.LandSpeed / 24f);
                if (!Muted) sound?.Play(5, 0, strength * .48f);
                for (int i = 0; i < 7; ++i)
                {
                    Vector2 v = new Vector2(Rand(-5, 5), Rand(.6f, 2));
                    Add(Fx.Cloud, motor.Pos - Vector2.up * .63f, v, Rand(.12f, .31f), strength * .23f);
                }
            }
            if (motor.Jetting)
            {
                jetDust -= dt;
                if (jetDust <= 0)
                {
                    jetDust = .014f;
                    Vector2 stream = new Vector2(-motor.Vel.x * .013f, -1).normalized;
                    Vector2 p = motor.Pos + new Vector2(-facing * .31f, -.08f) + stream * .43f;
                    Add(Fx.Jet, p, stream * 4 + Jitter(.62f), Rand(.17f, .33f), Rand(.066f, .137f));
                    if (Rand(0, 1) > .45f) Add(Fx.Spark, p, stream * 8 + Jitter(1), .108f, .026f);
                }
            }
            for (int i = active - 1; i >= 0; --i)
            {
                ref Particle f = ref particles[i];
                f.age += dt;
                if (f.age >= f.duration)
                {
                    f = particles[--active];
                    continue;
                }
                if ((int)f.kind >= (int)Fx.Tracer) continue;
                if (f.kind == Fx.Rock || f.kind == Fx.Shell)
                {
                    f.v.y -= 30 * dt;
                    Vector2 candidate = f.p + f.v * dt;
                    float d = g.Distance(candidate);
                    if (d < 0)
                    {
                        Vector2 n = g.Gradient(candidate);
                        candidate -= n * d;
                        if (Vector2.Dot(n, f.v) < 0)
                            f.v = Vector2.Reflect(f.v, n) * .44f;
                    }
                    f.p = candidate;
                }
                else
                {
                    if (f.kind == Fx.Spark) f.v.y -= 18f * dt;
                    else f.v *= 1 - 3.3f * dt;
                    f.p += f.v * dt;
                }
            }
        }
        readonly List<Vector3> points = new List<Vector3>(8192);
        readonly List<Color32> colors = new List<Color32>(8192);
        readonly List<int> triangles = new List<int>(24576);
        readonly Vector2[] circle = new Vector2[48];
        Mesh mesh;
        GameObject drawing;

        void Awake()
        {
            mesh = new Mesh { name = "Kickback effects", indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            drawing = new GameObject("Tracer and debris pass");
            drawing.transform.SetParent(transform, false);
            drawing.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = drawing.AddComponent<MeshRenderer>();
            renderer.sortingOrder = 24;
            renderer.sharedMaterial = Art.Material(Texture2D.whiteTexture);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            for (int i = 0; i < circle.Length; ++i)
                circle[i] = Rotate(Vector2.right, -i * 2 * Mathf.PI / circle.Length);
            if (!Application.isBatchMode) sound = new Foley(gameObject);
        }

        void OnDestroy()
        {
            sound?.Dispose();
            if (mesh) Destroy(mesh);
            if (drawing) Destroy(drawing);
        }

        void OnDisable()
        {
            sound?.Stop();
            if (mesh) mesh.Clear();
        }

        static Color32 Tint(int rgb, float alpha = 1) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)(255 * Mathf.Clamp01(alpha)));

        void Point(Vector2 p, Color32 c) { points.Add(p); colors.Add(c); }
        void Face(int a, int b, int c) { triangles.Add(a); triangles.Add(b); triangles.Add(c); }

        void Stroke(Vector2 a, Vector2 b, float widthA, float widthB, Color32 ca, Color32 cb)
        {
            int n = points.Count;
            Vector2 side = Vector2.Perpendicular((b - a).normalized) * .5f;
            Point(a + widthA * side, ca); Point(b + widthB * side, cb);
            Point(b - widthB * side, cb); Point(a - widthA * side, ca);
            Face(n, n + 1, n + 2); Face(n, n + 2, n + 3);
        }

        void Disk(Vector2 p, float r, Color32 center, Color32 edge, int step = 4)
        {
            int n = points.Count;
            Point(p, center);
            for (int i = 0; i < circle.Length; i += step)
            {
                int k = points.Count;
                Point(p + circle[i] * r, edge);
                Face(n, k, i + step == circle.Length ? n + 1 : k + 1);
            }
        }

        void Star(Vector2 p, float r, float spin, Color32 center, Color32 tip)
        {
            int n = points.Count;
            Point(p, center);
            Vector2 axis = Rotate(Vector2.right, spin);
            Vector2 perp = Vector2.Perpendicular(axis);
            for (int i = 0; i < circle.Length; i += 2)
            {
                int k = points.Count;
                float radius = (i % 4 == 0 ? .79f : .27f) + (i * 19 % 11) * .031f;
                Point(p + (axis * circle[i].x + perp * circle[i].y) * (r * radius), tip);
                Face(n, k, i == circle.Length - 2 ? n + 1 : k + 1);
            }
        }

        void Explosion(Particle f, float a)
        {
            Vector2 p = f.p;
            float r = f.size * (.34f + 1.05f * (1 - a * a));
            Color32 fire = Tint(0xff5315, 1.6f * a);
            Color32 white = Tint(0xffffee, 2f * a);
            Disk(p, r * 1.7f, Tint(0xffb200, a), Tint(0xff8f00, 0), 2);
            if (f.kind == Fx.Burst)
            {
                float radius = f.size * (1.9f - 1.64f * a * a);
                Color32 rim = Tint(0xfff6b6, a * .88f);
                for (int i = 0; i < circle.Length; ++i)
                    Stroke(p + circle[i] * radius, p + circle[(i + 1) % circle.Length] * radius,
                        .095f * a, .095f * a, rim, rim);
                for (int i = 0; i < 12; ++i)
                {
                    float q = .36f + (i * 7 % 11) * .03f;
                    Vector2 lobe = p + circle[i * 4] * (r * q);
                    float size = r * (.25f + a * .32f) * (1 - q * .32f);
                    Disk(lobe, size, Tint(0xffba20, a * 1.6f), Tint(0xf53506, a * .84f));
                }
            }
            Star(p, r * 1.24f, f.spin, white, fire);
            Star(p, r, f.spin + .08f, white, Tint(0xffe752, a * 1.4f));
            Disk(p, r * .56f, white, Tint(0xfff798, a * .74f), 2);
        }

        void DrawParticle(Particle f)
        {
            float t = f.age / f.duration, a = 1 - t;
            float s = f.size;
            Vector2 p = f.p;
            switch (f.kind)
            {
                case Fx.Trail:
                case Fx.Jet:
                    bool jet = f.kind == Fx.Jet;
                    Disk(p, s * (.55f + 1.63f * t), Tint(0xffffff, .88f * a),
                        Tint(jet ? 0x95fafa : 0xffeedb, .53f * a));
                    break;
                case Fx.Cloud:
                    bool big = s > .32f;
                    Color32 haze = Tint(big ? 0x854936 : 0xb76e47, a * .58f);
                    Disk(p, s * (.52f + t), Tint(0xe3975d, a * .8f), haze);
                    Disk(p + Vector2.up * (.2f * s), s * (.35f + t), Tint(0xffddaa, a * .63f), Tint(0xffcca1, a * .15f));
                    break;
                case Fx.Spark:
                    Stroke(p - f.v * .034f, p, 0, s * 1.55f, Tint(0xdf3500, .26f * a), Tint(0xffba00, 1.45f * a));
                    Stroke(p - f.v * .018f, p, 0, s, Tint(0xffdf25, a), Tint(0xfffece, 1.9f * a));
                    break;
                case Fx.Shell:
                case Fx.Rock:
                    Vector2 q = Rotate(Vector2.right, f.spin * (1 + f.age)) * (s * Mathf.Min(1, a * 3));
                    if (f.kind == Fx.Shell)
                    {
                        Stroke(p - q * .5f, p + q * .5f, s * .59f, s * .55f, Tint(0x4f260c), Tint(0x311b16));
                        Stroke(p - q * .44f, p + q * .44f, s * .38f, s * .38f, Tint(0xffca49), Tint(s > .1f ? 0xe23e1d : 0xffef89));
                    }
                    else
                    {
                        Vector2 side = Vector2.Perpendicular(q);
                        Stroke(p - q, p + q * .67f, q.magnitude * .84f, q.magnitude * 1.34f, Tint(0x9b4629), Tint(0x4f211b));
                        Stroke(p - q * .94f + side * .29f, p + q * .68f + side * .36f,
                            q.magnitude * .24f, q.magnitude * .69f, Tint(0xec9c50), Tint(0xae5936));
                    }
                    break;
                case Fx.Tracer:
                    Vector2 end = f.v;
                    // A warm keyline separates the white-hot core from both sky and rock.
                    // Cap the retreat distance so long shots stay visible near the pilot.
                    Vector2 tail = Vector2.MoveTowards(p,end,Mathf.Min(9f,(end-p).magnitude*.83f)*t*t);
                    float energy = 1f-t*t;
                    Stroke(tail,end,s*2.8f,s*4.5f,Tint(0xffb117,.12f*energy),Tint(0xff9c12,.29f*energy));
                    Stroke(tail,end,s*1.38f,s*2.03f,Tint(0xf87612,.66f*energy),Tint(0xff8715,.90f*energy));
                    Stroke(tail,end,s*.69f,s*1.12f,Tint(0xfff9b6,.98f*energy),Tint(0xfffffe,energy));
                    Disk(end,s*2.5f,Tint(0xfffbd3,energy),Tint(0xff9105,0));
                    break;
                default:
                    Explosion(f, a);
                    break;
            }
        }

        void DrawRocket(Rocket shot)
        {
            Vector2 d = shot.dir, side = Vector2.Perpendicular(d), p = shot.head;
            Vector2 tail = p - d * .55f;
            Color32 ink = Tint(0x221920), red = Tint(0xd82b14), yellow = Tint(0xffce38);
            float nozzle = 1.20f + .15f * Mathf.Sin(shot.age * 102);
            Stroke(tail,p-d*1.94f,.18f,.025f,Tint(0xffaf14,.97f),Tint(0xff7324,0));
            Disk(tail, .42f, Tint(0xffcc10, .8f), Tint(0xff7132, 0));
            Stroke(tail, p - d * nozzle, .24f, .018f, yellow, Tint(0xff7333, .8f));
            Stroke(tail, p - d * (nozzle - .09f), .12f, .006f, Tint(0xffffff), yellow);
            Stroke(p - d * .46f, tail, .14f, .36f, ink, ink);
            Stroke(p - d * .45f, p - d * .52f, .075f, .27f, red, red);
            Stroke(tail, p - d * .17f, .176f, .243f, ink, ink);
            Stroke(p - d * .195f, p, .242f, .035f, ink, ink);
            Stroke(p - d * .50f, p - d * .19f, .096f, .165f, Tint(0x3f434c), Tint(0xa28572));
            Stroke(p - d * .32f, p - d * .243f, .142f, .159f, yellow, yellow);
            Stroke(p - d * .21f, p - d * .045f, .176f, .015f, red, Tint(0xff6c26));
            Stroke(p - d * .42f + side * .037f, p - d * .15f + side * .046f,
                .024f, .032f, Tint(0xffffff, .5f), Tint(0xffffff));
        }

        void LateUpdate()
        {
            if (sound != null) sound.SetMuted(Muted || Time.unscaledTime - lastStepTime > .12f);
            if (active == 0 && rocketCount == 0 && Flash <= 0)
            {
                if (points.Count > 0) { mesh.Clear(); points.Clear(); }
                return;
            }
            points.Clear(); colors.Clear(); triangles.Clear();
            // Keep smoke behind tracers and glowing impacts despite pool swaps.
            for (int pass = 0; pass < 2; ++pass)
                for (int i = 0; i < active; ++i)
                    if (((int)particles[i].kind <= (int)Fx.Cloud) == (pass == 0)) DrawParticle(particles[i]);
            for (int i = 0; i < rocketCount; ++i) DrawRocket(rockets[i]);
            if (Flash > 0 && flashRange > .83f)
            {
                float length = (Weapon == 1 ? 1.14f : .76f) * Mathf.Sqrt(Flash);
                Vector2 tip = muzzle + flashAim * length;
                Disk(muzzle, length * .78f, Tint(0xffe477, Flash), Tint(0xff992c, 0));
                Star(muzzle, length * .37f, 2.9f, Tint(0xffffff), Tint(0xff8712, Flash));
                Stroke(muzzle, tip, length * .3f, 0, Tint(0xfffa50), Tint(0xff6811, Flash));
                Stroke(muzzle, Vector2.Lerp(muzzle, tip, .7f), length * .18f, 0, Tint(0xffffff), Tint(0xffffb3));
            }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, true);
        }

        // Short, mono effects synthesized once, then reused. Voice rotation
        // leaves enough room for impact tails during automatic fire.
        sealed class Foley
        {
            const int Rate = 32000;
            readonly AudioSource[] voices = new AudioSource[12];
            readonly AudioClip[] clips = new AudioClip[7];
            readonly AudioSource jet;
            readonly System.Random noise = new System.Random(92408);
            int voice;
            bool muted;

            public Foley(GameObject root)
            {
                string[] names = { "Carbine", "Scattergun", "Launch", "Detonation", "Stone hit", "Skid", "Nozzle" };
                float[] seconds = { .28f, .63f, .44f, 1.18f, .15f, .23f, .89f };
                for (int i = 0; i < clips.Length; i++) clips[i] = Make(i, names[i], seconds[i]);
                for (int i = 0; i < voices.Length; ++i)
                {
                    voices[i] = root.AddComponent<AudioSource>();
                    voices[i].playOnAwake = false;
                    voices[i].spatialBlend = 0;
                    voices[i].dopplerLevel = 0;
                }
                jet = root.AddComponent<AudioSource>();
                jet.playOnAwake = false;
                jet.clip = clips[6];
                jet.loop = true;
                jet.volume = 0;
            }

            public void SetMuted(bool state)
            {
                if (state == muted) return;
                muted = state;
                if (state) Stop();
            }

            public void Play(int clip, float pan, float volume)
            {
                AudioSource v = voices[voice];
                voice = (voice + 1) % voices.Length;
                v.clip = clips[clip];
                v.panStereo = pan;
                v.volume = volume;
                v.pitch = .94f + .12f * (float)noise.NextDouble();
                v.Play();
            }

            public void Thrust(bool burning, float vy, bool silent, float dt)
            {
                SetMuted(silent);
                if (muted) return;
                jet.volume = Mathf.MoveTowards(jet.volume, burning ? .25f : 0, dt * 3);
                jet.pitch = Mathf.Clamp(.96f + .012f * vy, .84f, 1.17f);
                if (burning && !jet.isPlaying) jet.Play();
                if (!burning && jet.volume <= 0 && jet.isPlaying) jet.Stop();
            }

            public void Stop()
            {
                foreach (var v in voices) if (v) v.Stop();
                if (jet) { jet.volume = 0; jet.Stop(); }
            }

            public void Dispose()
            {
                Stop();
                foreach (var v in voices) if (v) UnityEngine.Object.Destroy(v);
                if (jet) UnityEngine.Object.Destroy(jet);
                foreach (var clip in clips) if (clip) UnityEngine.Object.Destroy(clip);
            }

            static float Tail(float t, float rate) => Mathf.Exp(-rate * t);
            static float Snap(float t, float when) => t < when ? 0 : Tail(t - when, 119f);
            AudioClip Make(int kind, string name, float length)
            {
                float[] samples = new float[(int)(Rate * length)];
                float low = 0, mid = 0, bass = 0, smooth = 0, peak = .01f;
                for (int i = 0; i < samples.Length; ++i)
                {
                    float t = (float)i / Rate;
                    float white = (float)noise.NextDouble() * 2f - 1f;
                    mid += (white - mid) * .38f;
                    low += (mid - low) * .086f;
                    bass += (low - bass) * .027f;
                    smooth += (bass - smooth) * .018f;
                    float rumble = (bass + smooth) * 5f;
                    float hiss = white - mid;
                    float punch = Mathf.Sin(6.2832f * (66 * t + 1.45f * (1 - Tail(t, 102))));
                    float sample;
                    switch (kind)
                    {
                        case 0: // Crisp pressure crack, bolt and short slapback
                            sample = (.9f * punch + .9f * low) * Tail(t, 46)
                                + .86f * white * Tail(t, 109) + .46f * mid * Tail(t, 15)
                                + hiss * (.19f * Snap(t, .032f) + .25f * Snap(t, .069f));
                            break;
                        case 1: // Longer broadband report with its own action
                            sample = (punch * .77f + .87f * rumble) * Tail(t, 22)
                                + .86f * white * Tail(t, 47) + .82f * mid * Tail(t, 11)
                                + low * Tail(t, 6) + (white - low) * (.42f * Snap(t, .25f) + .35f * Snap(t, .331f));
                            break;
                        case 2: // Firing charge followed by motor hiss
                            sample = (.72f * punch + white * .58f) * Tail(t, 48f)
                                + (low * 1.4f + mid * .76f + white * .16f)
                                * Tail(t, 7.2f) * (1 - Tail(t, 49));
                            break;
                        case 3: // Deep blast with a smouldering, rattling decay
                            float thump = Mathf.Sin(6.2832f * (41 * t + 1.11f * (1 - Tail(t, 73))));
                            sample = thump * .74f * Tail(t, 14f) + white * .75f * Tail(t, 63)
                                + (mid * .56f + low * .9f) * Tail(t, 10) + rumble * 1.48f * Tail(t, 4.1f)
                                + hiss * .26f * (Snap(t, .08f) + Snap(t, .15f) + .47f * Snap(t, .348f));
                            break;
                        case 4:
                            sample = hiss * Tail(t, 146) + (white - low) * .32f * Tail(t, 37)
                                + .29f * mid * Snap(t, .039f);
                            break;
                        case 5:
                            sample = rumble * Tail(t, 25) + mid * Tail(t, 36) + hiss * .14f * Tail(t, 23);
                            break;
                        default:
                            sample = .99f * low + .81f * mid + .49f * rumble + .14f * white;
                            break;
                    }
                    sample = sample / (1 + Mathf.Abs(sample));
                    if (kind != 6) sample *= Mathf.Clamp01((length - t) * 30);
                    else sample *= Mathf.Clamp01(Mathf.Min(t, length - t) * 1800);
                    samples[i] = sample;
                    peak = Mathf.Max(peak, Mathf.Abs(sample));
                }
                for (int i = 0; i < samples.Length; ++i) samples[i] *= .91f / peak;
                var clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
                clip.SetData(samples, 0);
                return clip;
            }
        }
    }
}
