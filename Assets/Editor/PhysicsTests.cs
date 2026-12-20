using System;
using UnityEditor;
using UnityEngine;

namespace Kickback
{
    // Exercises the shipping field, motor and opening stretch of the level.
    // Runs without loading a scene, modifying assets, or advancing game time.
    public static class PhysicsTests
    {
        const float Dt = 1f / 120f;
        const float Floor = 3f;
        static readonly Vector2 Spawn = new Vector2(15f, 3.7f);

        static void Check(bool ok, string failure)
        {
            if (!ok) throw new InvalidOperationException("Physics test failed: " + failure);
        }

        [MenuItem("Kickback/Run physics tests")]
        public static void Run()
        {
            var g = new Ground();
            var m = new Motor();
            void Tick(float axis = 0f, bool press = false, bool hold = false, bool thrust = false)
                => m.Step(g, axis, press, hold, thrust, false, Dt);
            void Settle()
            {
                m.Reset(Spawn);
                for (int i = 0; i < 30; ++i) Tick();
                Check(m.Grounded && Mathf.Abs(m.Pos.y - Motor.HalfHeight - Floor) < .04f,
                      $"expected a stable spawn on y={Floor}, got {m.Pos}");
            }
            float Jump(int heldTicks)
            {
                Settle();
                float y = m.Pos.y, peak = y;
                for (int i = 0; i < 160; ++i)
                {
                    Tick(press: i == 0, hold: i < heldTicks);
                    peak = Mathf.Max(peak, m.Pos.y);
                }
                Check(m.Grounded, "jump did not return to spawn floor");
                return peak - y;
            }

            float tap = Jump(3), full = Jump(90);
            Check(tap > .4f && tap < full * .7f && Mathf.Abs(full - m.JumpHeight) < .1f,
                  $"jump heights were {tap:F2} and {full:F2} m");
            Debug.Log($"[Physics] Tap jump {tap:F2} m, held jump {full:F2} m");

            Settle();
            float startY = m.Pos.y;
            for (int i = 0; i < 60; ++i) Tick(thrust: true);
            float rise = m.Pos.y - startY;
            Check(m.Jetting && rise > 2f && m.Fuel < .9f, "jet failed to lift or burn fuel");
            for (int i = 0; i < 240; ++i) Tick();
            Check(m.Grounded && m.Fuel > .99f && !m.Jetting, "jet landing or recharge");
            Debug.Log($"[Physics] Jet rose {rise:F2} m in 0.50 s and fully recharged after landing");

            m.Reset(new Vector2(15f, 7f));
            m.Kick(Vector2.down * m.FallSpeed);
            float impact = 0f;
            for (int i = 0; i < 30; ++i)
            {
                Tick();
                impact = Mathf.Max(impact, m.LandSpeed);
                Check(m.Pos.y >= Floor + Motor.HalfHeight - .02f, "high-speed floor penetration");
            }
            Check(m.Grounded && impact >= m.FallSpeed - .1f, "high-speed landing");
            m.Kick(Vector2.up * 27f);
            Tick();
            Check(!m.Grounded && m.Vel.y > 26f, "kick did not break ground contact");
            Debug.Log($"[Physics] Downward impact {impact:F1} m/s, upward boost {m.Vel.y:F1} m/s");

            // Put the right boundary on flat ground to test a 90 degree
            // inside corner. A blended normal can turn it into a launch ramp.
            Settle();
            float limit = g.Limit;
            g.Limit = 17f;
            m.Kick(Vector2.right * m.MaxSpeed);
            for (int i = 0; i < 40; ++i)
            {
                Tick(1f);
                Check(m.Pos.x + Motor.Radius < g.Limit + .01f, "wall penetration");
                Check(m.Grounded, "wall redirected horizontal impulse upward");
            }
            Check(m.Pos.x > g.Limit - Motor.Radius - .05f, "failed to reach the wall");
            Debug.Log($"[Physics] {m.MaxSpeed:F0} m/s corner impact, stopped at x={m.Pos.x:F3}");
            g.Limit = limit;

            Settle();
            int contacts = 0;
            for (int i = 0; i < 180 && m.Pos.x < 25f; ++i)
            {
                Tick(1f);
                if (m.Grounded && m.Normal.y < .98f) ++contacts;
            }
            Check(m.Pos.x >= 25f && contacts > 10 && m.Pos.y < 1.4f,
                  $"slope traversal ended at {m.Pos} with {contacts} inclined contacts");
            Debug.Log($"[Physics] Ran down the ramp to {m.Pos}, {contacts} ticks on the incline");

            Settle();
            Vector2 origin = m.Pos;
            Check(g.Ray(origin, Vector2.down, 4f, 0f, out var before), "missing original floor");
            g.Cut(new Vector2(Spawn.x, Floor), 1.4f);
            Tick();
            Check(!m.Grounded && m.Vel.y < 0f, "destroyed floor supported player for another tick");
            Check(g.Ray(origin, Vector2.down, 4f, 0f, out var after) && before.y - after.y > 1.2f,
                  "projectile sweep still hit the removed floor");
            for (int i = 0; i < 4; ++i) Tick();
            Tick(press: true, hold: true);
            Check(m.Jumped && m.Vel.y > 0f, "jump grace after losing support");
            Debug.Log($"[Physics] Blast removed {before.y - after.y:F2} m, next-tick fall and grace jump passed");
        }
    }
}
