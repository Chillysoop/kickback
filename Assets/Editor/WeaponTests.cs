using System;
using UnityEditor;
using UnityEngine;

namespace Kickback
{
    // Edit-mode regression checks using the real opening platforms and firing code.
    public static class WeaponTests
    {
        const float Dt = 1f / 120f;

        static void Check(bool success, string detail)
        {
            if (!success) throw new InvalidOperationException("Weapon test failed: " + detail);
        }

        [MenuItem("Kickback/Run weapon tests")]
        public static void Run()
        {
            var host = new GameObject("Weapon test fixture") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var guns = host.AddComponent<Arsenal>();
                guns.Muted = true;
                Exercise(guns, new Ground(), new Motor());
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        static void Exercise(Arsenal guns, Ground g, Motor m)
        {
            int hits = 0;
            Vector2 hit = Vector2.zero;
            float radius = 0;
            guns.Impact = (p, r) => { ++hits; hit = p; radius = r; };
            void Tick() => m.Step(g, 0, false, false, false, false, Dt);
            void Settle(float x, int gun)
            {
                guns.Clear();
                guns.Weapon = gun;
                hits = 0;
                m.Reset(new Vector2(x, 3.7f));
                for (int i = 0; i < 30; ++i) Tick();
                Check(m.Grounded && Mathf.Abs(m.Pos.y - 3f - Motor.HalfHeight) < .04f,
                    $"expected flat ground at x={x}, got {m.Pos}");
            }

            // Use separate spots on the same platform, without resetting the level.
            Settle(13, 0);
            Vector2 probe = m.Pos;
            float lastY = 3.15f;
            for (int i = 0; i < 48; ++i)
            {
                int before = hits;
                guns.Step(g, m, Vector2.down, true, Dt);
                if (hits > before)
                {
                    Check(hit.y < lastY - .06f, $"round {hits} hit old surface at {hit.y:F3}");
                    lastY = hit.y;
                }
                Tick();
            }
            Check(hits == 4, $"automatic rifle fired {hits} rounds instead of four");
            Check(g.Ray(probe, Vector2.down, 2f, 0f, out Vector2 dent), "rifle removed entire platform");
            float drilled = 3f - dent.y;
            Check(drilled > .32f && drilled < .65f, $"rifle chip depth {drilled:F3} m");
            Debug.Log($"[Weapons] Rifle held 0.40 s, {hits} rounds chipped {drilled:F2} m");

            Settle(17, 1);
            float floorY = m.Pos.y;
            guns.Step(g, m, Vector2.down, true, Dt);
            float recoil = m.Vel.y;
            Check(hits == 9 && !m.Grounded && recoil > 10 && recoil < 15, "shotgun fan or recoil");
            float peak = floorY;
            for (int i = 0; i < 120; ++i)
            {
                Tick();
                guns.Step(g, m, Vector2.down, false, Dt);
                peak = Mathf.Max(peak, m.Pos.y);
            }
            Check(peak - floorY > 1.65f && m.Grounded && hits == 9, "shotgun jump or trigger release");
            Debug.Log($"[Weapons] Shotgun {hits} pellets, {recoil:F1} m/s kick, {peak - floorY:F2} m rise");

            Settle(15, 2);
            probe = m.Pos;
            guns.Step(g, m, Vector2.down, true, Dt);
            float launch = m.Vel.y;
            Check(guns.RocketCount == 0 && hits == 1 && radius > 2 && launch > 24 && launch < 31,
                $"underfoot rocket failed, {hits} hits and {launch:F2} m/s");
            Check(g.Ray(probe, Vector2.down, 12, 0, out Vector2 bottom) && bottom.y < 1f,
                "underfoot blast did not immediately clear at least 2 m");
            peak = probe.y;
            for (int i = 0; i < 360; ++i)
            {
                Tick();
                guns.Step(g, m, Vector2.down, false, Dt);
                peak = Mathf.Max(peak, m.Pos.y);
            }
            Check(peak - probe.y > 8 && peak - probe.y < 13 && m.Grounded && m.Pos.y < probe.y - 1.8f,
                $"failed to launch or settle in crater, peak y={peak:F2}, ended at {m.Pos}");
            Debug.Log($"[Weapons] Rocket jump {launch:F1} m/s, {peak - probe.y:F2} m rise, " +
                $"floor lowered {3f - bottom.y:F2} m");

            // A distant platform must survive until the projectile physically reaches it.
            guns.Clear();
            hits = 0;
            m.Reset(new Vector2(32, 20));
            Vector2 origin = m.Pos + Vector2.up * .12f;
            Check(g.Ray(origin, Vector2.down, 15, .105f, out Vector2 expected), "missing upper platform");
            int revision = g.Revision;
            guns.Step(g, m, Vector2.down, true, Dt);
            Check(guns.RocketCount == 1 && hits == 0, "projectile acted as hitscan");
            int ticks = 0;
            while (guns.RocketCount > 0 && ticks < 90)
            {
                Check(g.Revision == revision, "terrain changed before rocket contact");
                Tick();
                guns.Step(g, m, Vector2.down, false, Dt);
                ++ticks;
            }
            float travel = origin.y - expected.y;
            Check(hits == 1 && guns.RocketCount == 0 && Vector2.Distance(hit, expected) < .04f
                && Mathf.Abs(1 + ticks * guns.RocketSpeed * Dt - travel) < .4f
                && g.Distance(expected) > 1, "rocket overshot, hit early, or did not dig");
            Debug.Log($"[Weapons] Rocket travelled {travel:F2} m in {ticks} flight ticks, impact y={hit.y:F2}");

            // Isolate radial falloff from projectile recoil. Co-located origins must
            // produce a finite escape impulse, and out-of-range blasts conserve velocity.
            float Shock(float offset)
            {
                m.Reset(new Vector2(15, 17));
                m.Kick(Vector2.right * 3);
                guns.Blast(g, m, m.Pos + Vector2.up * (.12f - offset));
                Check(Mathf.Abs(m.Vel.x - 3) < .01f, "vertical shock changed horizontal momentum");
                return m.Vel.y;
            }
            float same = Shock(0), mid = Shock(guns.ForceRadius * .6f), far = Shock(guns.ForceRadius + .5f);
            Check(same > 20 && same < 31 && mid > 2 && mid < same && far == 0, "invalid blast falloff");
            Debug.Log($"[Weapons] Blast impulse at centre, 60% and beyond range: {same:F2}, {mid:F2}, {far:F2} m/s");
        }
    }
}
