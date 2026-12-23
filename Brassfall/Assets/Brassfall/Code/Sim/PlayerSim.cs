using UnityEngine;

namespace Brassfall.Sim
{
    /// <summary>Fixed-tick movement. The same state, input and level always give the same result.</summary>
    public static class PlayerSim
    {
        const float Skin = 0.015f, ProbeRadius = 0.05f;
        const int MaxBounces = 4;

        public static PlayerState Step(PlayerState s, in PlayerInput i, float dt, MoveConfig c, ICollisionWorld w)
        {
            s.Yaw = i.Yaw;
            s.Pitch = Mathf.Clamp(i.Pitch, -89f, 89f);
            if (s.Height <= 0f) s.Height = c.StandHeight;
            Vector2 move = Vector2.ClampMagnitude(i.Move, 1f);
            Vector3 wish = Quaternion.Euler(0, s.Yaw, 0) * new Vector3(move.x, 0, move.y);

            UpdateStance(ref s, i, wish, dt, c, w);
            float targetLean = (i.Has(Buttons.LeanRight) ? 1f : 0f) - (i.Has(Buttons.LeanLeft) ? 1f : 0f);
            s.Lean = Mathf.MoveTowards(s.Lean, targetLean, c.LeanSpeed * dt);

            bool jump = i.Has(Buttons.Jump) && !s.JumpHeld;
            s.JumpHeld = i.Has(Buttons.Jump);
            Vector3 flat = new(s.Velocity.x, 0, s.Velocity.z);
            float vertical = s.Velocity.y;

            if (s.Grounded)
            {
                if (s.SlideTime > 0f) flat = Vector3.MoveTowards(flat, Vector3.zero, 5f * dt);
                else
                {
                    // Running starts at once, but getting from a run into a sprint takes a moment.
                    float most = Mathf.Max(c.Run, flat.magnitude + c.SprintAccel * dt); flat = Vector3.ClampMagnitude(Vector3.MoveTowards(flat, wish * TargetSpeed(s, i, move, c), (wish.sqrMagnitude > 0.001f ? c.GroundAccel : c.Friction * c.Run) * dt), most);
                }
                vertical = 0f;
                if (jump && s.Stance != Stance.Prone) { vertical = c.JumpVelocity; s.Grounded = false; s.SlideTime = 0f; }
            }
            else
            {
                float along = Vector3.Dot(flat, wish);
                float add = Mathf.Clamp(c.AirSpeed * wish.magnitude - along, 0f, c.AirAccel * dt);
                flat += wish * add;
            }

            // Averaging the vertical speed over the tick makes jump height exact at any tick rate.
            float rise = vertical * dt;
            if (!s.Grounded) { rise -= 0.5f * c.Gravity * dt * dt; vertical -= c.Gravity * dt; }

            Vector3 before = s.Position;
            bool wasGrounded = s.Grounded;
            Slide(ref s.Position, flat * dt, s.Height, c, w, wasGrounded);
            if (rise > 0f)
            {
                if (w.Sweep(s.Position, c.Radius, s.Height, Vector3.up, rise + Skin, out var roof)) { rise = Mathf.Max(0f, roof.Distance - Skin); vertical = 0f; }
                s.Position += Vector3.up * rise;
            }

            float probe = wasGrounded ? c.StepHeight : Mathf.Max(0f, -rise);
            s.Grounded = false;
            if (vertical <= 0f)
            {
                if (w.Sweep(s.Position, c.Radius, s.Height, Vector3.down, probe + Skin * 2f, out var floor) &&
                    (Walkable(floor.Normal, c) || (wasGrounded && Supported(s.Position, s.Height, c, w))))
                {
                    s.Position += Vector3.down * (floor.Distance - Skin);
                    s.Grounded = true;
                    vertical = 0f;
                }
                else if (!wasGrounded) Slide(ref s.Position, Vector3.down * probe, s.Height, c, w, false);
            }

            // Speed after hitting a wall is the distance actually covered, never more than intended.
            Vector3 moved = (s.Position - before) / dt;
            Vector3 real = new(moved.x, 0, moved.z);
            if (real.sqrMagnitude < flat.sqrMagnitude) flat = real;
            s.Velocity = new Vector3(flat.x, vertical, flat.z);
            s.AirTime = s.Grounded ? 0f : s.AirTime + dt;
            return s;
        }

        /// <summary>Speed over the ground that this input leads to if it is held.</summary>
        public static float TargetSpeed(in PlayerState s, in PlayerInput i, Vector2 move, MoveConfig c)
        {
            float v = s.Stance == Stance.Prone ? c.Prone : s.Stance == Stance.Crouch ? c.Crouch : i.Has(Buttons.Sprint) && move.y > 0.5f && !i.Has(Buttons.Aim) ? c.Sprint : i.Has(Buttons.Walk) || i.Has(Buttons.Aim) ? c.Walk : c.Run;
            float ahead = move.sqrMagnitude > 1e-4f ? move.y / move.magnitude : 1f; return v * (i.Slow > 0f ? i.Slow : 1f) * Mathf.Lerp(c.Sideways, ahead > 0f ? 1f : c.Backwards, Mathf.Abs(ahead));
        }

        static void UpdateStance(ref PlayerState s, in PlayerInput i, Vector3 wish, float dt, MoveConfig c, ICollisionWorld w)
        {
            bool crouch = i.Has(Buttons.Crouch), pressed = crouch && !s.CrouchHeld;
            s.CrouchHeld = crouch;
            s.SlideTime = Mathf.Max(0f, s.SlideTime - dt);
            float speed = new Vector2(s.Velocity.x, s.Velocity.z).magnitude;
            if (pressed && s.Grounded && s.SlideTime <= 0f && speed > c.Run + 0.8f && wish.sqrMagnitude > 0.1f)
            {
                s.SlideTime = c.SlideDuration;
                s.Velocity = wish.normalized * c.SlideSpeed;
            }
            Stance want = i.Has(Buttons.Prone) ? Stance.Prone : crouch || s.SlideTime > 0f ? Stance.Crouch : Stance.Stand;
            // Never stand up into a ceiling: fall back to the tallest stance that fits.
            while (want < s.Stance && w.Overlaps(s.Position + Vector3.up * Skin, c.Radius - Skin, c.HeightOf(want))) want++;
            s.Stance = want;
            s.Height = Mathf.MoveTowards(s.Height, c.HeightOf(want), (want == Stance.Prone ? c.ProneSpeed : s.Height < c.CrouchHeight - 0.01f ? c.RiseSpeed : c.HeightSpeed) * dt);
        }

        static void Slide(ref Vector3 pos, Vector3 delta, float height, MoveConfig c, ICollisionWorld w, bool canStep)
        {
            Vector3 firstNormal = Vector3.zero;
            for (int n = 0; n < MaxBounces; n++)
            {
                float dist = delta.magnitude;
                if (dist < 1e-5f) return;
                Vector3 dir = delta / dist;
                if (!w.Sweep(pos, c.Radius, height, dir, dist + Skin, out var hit)) { pos += delta; return; }
                float go = Mathf.Clamp(hit.Distance - Skin, 0f, dist);
                pos += dir * go;
                Vector3 rest = dir * (dist - go);
                bool wall = Vector3.Angle(hit.Normal, Vector3.up) > c.MaxSlope;
                if (canStep && wall && TryStep(ref pos, rest, height, c, w)) return;
                Vector3 normal = hit.Normal;
                if (canStep && wall) normal = new Vector3(normal.x, 0, normal.z).normalized;
                delta = Vector3.ProjectOnPlane(rest, normal);
                // In a corner, move only along the crease between the two walls.
                if (n > 0 && Vector3.Dot(delta, firstNormal) < 0f) delta = Vector3.Project(delta, Vector3.Cross(firstNormal, normal));
                if (n == 0) firstNormal = normal;
            }
        }

        static bool Walkable(Vector3 normal, MoveConfig c) => Vector3.Angle(normal, Vector3.up) <= c.MaxSlope;

        /// <summary>True when resting on a step edge with walkable ground no more than one step below the player's centre.</summary>
        static bool Supported(Vector3 pos, float height, MoveConfig c, ICollisionWorld w) =>
            w.Sweep(pos, ProbeRadius, height, Vector3.down, c.StepHeight + Skin * 2f, out var below) && Walkable(below.Normal, c);

        static bool TryStep(ref Vector3 pos, Vector3 rest, float height, MoveConfig c, ICollisionWorld w)
        {
            Vector3 raised = pos + Vector3.up * c.StepHeight;
            float forward = Mathf.Max(rest.magnitude, 0.03f);
            Vector3 dir = rest.normalized;
            if (w.Sweep(pos, c.Radius, height, Vector3.up, c.StepHeight, out _) || w.Sweep(raised, c.Radius, height, dir, forward + Skin, out _)) return false;
            // The capsule's round base meets a step edge at a steep angle, so judge the step by its flat top just ahead.
            if (!w.Sweep(raised + dir * (c.Radius + ProbeRadius), ProbeRadius, height, Vector3.down, c.StepHeight + Skin, out var top) || !Walkable(top.Normal, c)) return false;
            Vector3 over = raised + dir * forward;
            if (!w.Sweep(over, c.Radius, height, Vector3.down, c.StepHeight + Skin, out var floor)) return false;
            pos = over + Vector3.down * Mathf.Max(0f, floor.Distance - Skin);
            return true;
        }
    }
}
