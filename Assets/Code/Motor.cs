using UnityEngine;

namespace Kickback
{
    // Positions are capsule centres. Forces below are in metres and seconds.
    // Drive with fixed ticks; input edges should only be passed on the first tick.
    [System.Serializable]
    public sealed class Motor
    {
        public const float Radius = .32f, HalfHeight = .68f;
        const float Shaft = HalfHeight - Radius;
        const float Skin = .005f, Contact = Radius + Skin;
        const float MaxTravel = .065f;
        const int Spans = 8;

        [Header("Run")]
        public float Speed = 10.5f;
        public float Acceleration = 70f, Brake = 53f, AirControl = 34f;
        [Range(5f, 80f)] public float SlopeLimit = 53f;
        [Range(0f, 1f)] public float SlopeGravity = .45f;
        [Header("Launch")]
        public float Gravity = 36f, JumpHeight = 3.8f;
        public float CoyoteTime = .095f, BufferTime = .115f;
        [Range(.1f, 1f)] public float ShortJumpFactor = .56f;
        public float MaxSpeed = 48f, FallSpeed = 35f;
        [Header("Jetpack")]
        public float ClimbSpeed = 11.5f, Lift = 32f;
        public float BurnSeconds = 1.26f, RefillSeconds = 1.15f;

        [System.NonSerialized] public Vector2 Pos, Vel;
        [System.NonSerialized] public bool Grounded, Jetting, Jumped;
        [System.NonSerialized] public float Fuel = 1f, LandSpeed;
        [System.NonSerialized] public Vector2 Normal = Vector2.up;
        float coyote, buffer, skid, minFloorY;
        bool canCut, empty;

        // Copy the entire controller, including unexpired input edges. Matching
        // position alone loses buffered jumps and the jetpack release latch.
        internal void CopyFrom(Motor source)
        {
            Speed=source.Speed; Acceleration=source.Acceleration;
            Brake=source.Brake; AirControl=source.AirControl;
            SlopeLimit=source.SlopeLimit; SlopeGravity=source.SlopeGravity;
            Gravity=source.Gravity; JumpHeight=source.JumpHeight;
            CoyoteTime=source.CoyoteTime; BufferTime=source.BufferTime;
            ShortJumpFactor=source.ShortJumpFactor; MaxSpeed=source.MaxSpeed; FallSpeed=source.FallSpeed;
            ClimbSpeed=source.ClimbSpeed; Lift=source.Lift;
            BurnSeconds=source.BurnSeconds; RefillSeconds=source.RefillSeconds;
            Pos=source.Pos; Vel=source.Vel; Grounded=source.Grounded;
            Jetting=source.Jetting; Jumped=source.Jumped; Fuel=source.Fuel;
            LandSpeed=source.LandSpeed; Normal=source.Normal;
            coyote=source.coyote; buffer=source.buffer; skid=source.skid;
            minFloorY=source.minFloorY; canCut=source.canCut; empty=source.empty;
        }

        public void Reset(Vector2 pos)
        {
            Pos = pos;
            Vel = Vector2.zero;
            Normal = Vector2.up;
            Fuel = 1f;
            Grounded = Jetting = Jumped = canCut = empty = false;
            coyote = buffer = skid = LandSpeed = 0f;
        }

        public void Kick(Vector2 impulse)
        {
            Vel = Vector2.ClampMagnitude(Vel + impulse, MaxSpeed);
            if (impulse.sqrMagnitude > 4f) skid = .09f;
            if (impulse.y > 1f) canCut = false;
            if (Grounded && Vector2.Dot(Vel, Normal) > .3f)
            {
                Grounded = false;
                coyote = 0f;
                Normal = Vector2.up;
            }
        }

        public void Step(Ground ground, float moveX, bool jumpPressed, bool jumpHeld,
                         bool thrustHeld, bool crouch, float dt)
        {
            Jumped = false;
            LandSpeed = 0f;
            if (dt <= 0f) return;
            bool flying=ground.Vertical;
            float gravity=flying?Mathf.Lerp(23f,12f,Mathf.InverseLerp(48,205,Pos.y)):Gravity;
            if(flying){Fuel=1;empty=false;}
            moveX = Mathf.Clamp(moveX, -1f, 1f);
            minFloorY = Mathf.Cos(SlopeLimit * Mathf.Deg2Rad);
            skid = Mathf.Max(0f, skid - dt);
            buffer = jumpPressed ? BufferTime : Mathf.Max(0f, buffer - dt);
            coyote = Mathf.Max(0f, coyote - dt);

            // A blast may have removed last tick's support. Use the new field
            // immediately, even if no horizontal motion was requested.
            ProbeFloor(ground, false);
            if (Grounded)
            {
                coyote = CoyoteTime;
                canCut = false;
                Run(moveX, crouch, dt);
            }
            else
            {
                if (moveX * Vel.x < Speed * moveX * moveX)
                    Vel.x = Mathf.MoveTowards(Vel.x, Speed * moveX, AirControl * dt);
                Vel.x *= Mathf.Max(0f, 1f - (crouch ? 2.2f : .115f) * dt);
            }

            if (buffer > 0f && (Grounded || coyote > 0f))
            {
                Jumped = canCut = true;
                Grounded = false;
                coyote = buffer = 0f;
                Normal = Vector2.up;
                float launch = Mathf.Sqrt(2f * Gravity * JumpHeight) + .5f * Gravity * dt;
                Vel.y = launch + Mathf.Max(0f, Vel.y) * .55f;
            }
            if (canCut && (!jumpHeld || Vel.y <= 0f))
            {
                if (Vel.y > 0f) Vel.y *= ShortJumpFactor;
                canCut = false;
            }

            if (!thrustHeld || Fuel >= 1f) empty = false;
            Jetting = thrustHeld && !empty && Fuel > 0f;
            if (Jetting)
            {
                Grounded = canCut = false;
                coyote = 0f;
                Normal = Vector2.up;
                if(!flying)Fuel = Mathf.Max(0f, Fuel - dt / Mathf.Max(.01f, BurnSeconds));
                empty = Fuel <= 0f;
                // Brake a fall quickly. Above cruise speed coast under gravity,
                // rather than truncating jumps and explosive boosts.
                float lift = Vel.y < 0f ? Lift * 1.7f : Lift;
                Vel.y = Mathf.MoveTowards(Vel.y, ClimbSpeed, (Vel.y > ClimbSpeed ? Gravity : lift) * dt);
            }
            else if (Grounded)
                Fuel = Mathf.Min(1f, Fuel + dt / Mathf.Max(.01f, RefillSeconds));
            else if(flying && jumpHeld && !crouch && !canCut)
                Vel.y = Mathf.MoveTowards(Vel.y,0,dt*44f);
            else
                Vel.y = Mathf.Max(flying?-17f:-FallSpeed, Vel.y - gravity * (crouch ? 2f : 1f) * dt);

            Vel = Vector2.ClampMagnitude(Vel, MaxSpeed);
            var incoming = Vel;
            bool riding = Grounded;
            // Bound every integration segment to about one terrain sample. No
            // tick can take the capsule across even a one-sample thin wall.
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vel.magnitude * dt / MaxTravel));
            for (int i = 0; i < steps; ++i)
            {
                if (!Advance(ground, Vel * (dt / steps))) break;
            }
            ProbeFloor(ground, riding);
            if (!riding && Grounded)
                LandSpeed = Mathf.Max(0f, -Vector2.Dot(incoming, Normal));
        }

        void Run(float input, bool brake, float dt)
        {
            Vector2 along = new Vector2(Normal.y, -Normal.x);
            float v = Vector2.Dot(Vel, along);
            if (brake || input == 0f)
            {
                float decel = brake ? 2.3f * Brake : (skid > 0f ? 3f : Brake);
                v = Mathf.MoveTowards(v, 0f, decel * dt);
            }
            else
            {
                float target = input * Speed;
                // Steering into a boost keeps its momentum. Countersteering
                // regains control immediately.
                float accel = v * input < 0f ? 1.55f * Acceleration :
                              (v * input > target * input ? 4f : Acceleration);
                v = Mathf.MoveTowards(v, target, accel * dt);
                v -= along.y * Gravity * SlopeGravity * dt;
            }
            Vel = along * v;
        }

        void ProbeFloor(Ground g, bool follow)
        {
            Vector2 foot = Pos - Vector2.up * Shaft;
            float gap = g.Distance(foot) - Contact;
            Vector2 previous = Normal;
            Grounded = false;
            Normal = Vector2.up;
            // A small downward snap follows convex ground at running speed.
            // Sharp lips, lost support and real upward impulses release us.
            if (gap > (follow ? .055f : .002f)) return;
            // Right against a wall, the distance field's corner bisector can
            // look like a ramp. Read the floor normal closer to the sole.
            bool nearWall = g.Distance(Pos) < Contact + .14f;
            Vector2 n = g.Gradient(nearWall ? foot - Vector2.up * .14f : foot);
            float release = Jetting ? .001f : (follow ? 1.35f : .3f);
            if (n.y < minFloorY || Vector2.Dot(Vel, n) > release) return;
            if (follow && Vector2.Dot(previous, n) < .965f && gap > .002f) return;
            if (gap > .0003f && !Advance(g, new Vector2(0f, -gap / n.y))) return;
            Grounded = true;
            Normal = n;
            Vel -= n * Vector2.Dot(Vel, n);
        }

        bool Advance(Ground g, Vector2 motion)
        {
            Vector2 p = Pos + motion;
            // Test a chain of overlapping discs along the capsule's axis.
            // The maximum scallop is ~3.2 mm, less than the collision skin.
            // Resolve the deepest contact first and repeat for corner manifolds.
            for (int iteration = 0; iteration < 8; ++iteration)
            {
                float torso = g.Distance(p);
                float nearest = Mathf.Min(Contact, torso);
                Vector2 hit = p;
                for (int i = 0; i <= Spans; ++i)
                {
                    if (i == Spans / 2) continue;
                    Vector2 q = new Vector2(p.x, p.y - Shaft + i * (2f * Shaft / Spans));
                    float distance = g.Distance(q);
                    if (distance < nearest) { nearest = distance; hit = q; }
                }
                if (nearest > Contact - .0003f)
                {
                    Pos = p;
                    return true;
                }
                Vector2 n = g.Gradient(hit);
                // Bilinear interpolation rounds an inside corner. Separate
                // orthogonal contacts so they don't steer boosts up a wall.
                if (hit.y < p.y && torso < Contact + .10f && n.y > 0f)
                {
                    Vector2 side = g.Gradient(p);
                    Vector2 sole = g.Gradient(hit - Vector2.up * .14f);
                    if (Mathf.Abs(side.x) > .99f && sole.y > .99f)
                        n = Vector2.Dot(Vel, sole) < Vector2.Dot(Vel, side) ? sole : side;
                }
                if (n.sqrMagnitude < .5f) break;
                float incoming = Vector2.Dot(Vel, n);
                if (incoming < 0f) Vel -= n * incoming;
                p += n * (Contact - nearest);
            }
            // An unresolved pinch is blocked. Keep the last safe pose instead of
            // crossing a narrow ridge or repeatedly accelerating into a wedge.
            Vel = Vector2.zero;
            return false;
        }
    }
}
