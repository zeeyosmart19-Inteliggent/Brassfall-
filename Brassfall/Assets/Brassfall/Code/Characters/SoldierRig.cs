using System.Collections.Generic;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>
    /// Moves a soldier's skeleton from the simulated state: planted feet, bent knees, aiming spine, hands on the gun, flinches and a ragdoll.
    /// Everything is computed in world space from the imported rest pose, so it works for any body with the same bone names.
    /// </summary>
    public sealed class SoldierRig : MonoBehaviour
    {
        sealed class Bone { public Transform T; public Quaternion Rest; public Vector3 At; }
        sealed class Foot
        {
            public Bone Thigh, Calf, Ankle, Ball; public int Side; public Vector3 Planted, From, Now; public Quaternion PlantedTurn, FromTurn, NowTurn; public float Swing = -1f, Length = 0.3f, Lift; public bool Down => Swing < 0f;
        }
        sealed class Finger { public Transform T; public Quaternion Rest; public Vector3 Hinge; public bool Left, Thumb; public int Joint; }

        /// <summary>Weapon-space places for the two wrists and the shoulder end of the stock.</summary>
        [System.Serializable] public struct Grip { public Vector3 Right, Left, Butt, Muzzle; public Vector3 LeftFingers; }

        public Fighter Fighter; public CombatEffects Effects;
        /// <summary>Interpolation between simulation ticks, supplied by the match.</summary>
        public System.Func<float> Blend = () => 1f;
        public Transform Gun; public Grip Hold = DefaultGrip;
        public static Grip DefaultGrip => new() { Right = new Vector3(0.012f, -0.055f, -0.175f), Left = new Vector3(-0.045f, -0.045f, 0.20f), Butt = new Vector3(0f, -0.03f, -0.36f), Muzzle = new Vector3(0f, 0.034f, 0.62f), LeftFingers = new Vector3(0.62f, 0.25f, 0.74f) };
        /// <summary>For the no-sliding test: is this foot on the ground, and where is its ankle bone really?</summary>
        public bool FootDown(int i) => feet[i].Down && feet[i].Lift <= 0f; public Vector3 FootAt(int i) => feet[i].Ankle.T.position;
        public Transform BoneOf(string n) => bones[n].T;

        readonly Dictionary<string, Bone> bones = new(); readonly Foot[] feet = new Foot[2]; readonly List<Finger> fingers = new(); readonly List<Rigidbody> ragdoll = new();
        Bone pelvis, spine1, spine2, spine3, neck, head, upperL, lowerL, handL, upperR, lowerR, handR; Bone clavL, clavR;
        float hipYaw, phase, dip, dipSpeed, roll, sinceShot = 9f, deadFor = -1f, landed; Vector3 flinch, flinchSpeed, lean, lastVelocity; bool ready, limp; float reload; Transform gunHome; Vector3 lastHit, lastHitPoint; bool wasGrounded = true;

        public void Init()
        {
            if (ready) return; ready = true;
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = new Bone { T = t, Rest = Quaternion.Inverse(transform.rotation) * t.rotation, At = transform.InverseTransformPoint(t.position) };
            Bone B(string n) => bones.TryGetValue(n, out var b) ? b : throw new MissingReferenceException("Soldier bone " + n);
            pelvis = B("pelvis"); spine1 = B("spine_01"); spine2 = B("spine_02"); spine3 = B("spine_03"); neck = B("neck_01"); head = B("head"); clavL = B("clavicle_l"); clavR = B("clavicle_r"); upperL = B("upperarm_l"); lowerL = B("lowerarm_l"); handL = B("hand_l"); upperR = B("upperarm_r"); lowerR = B("lowerarm_r"); handR = B("hand_r");
            for (int i = 0; i < 2; i++) { string s = i == 0 ? "_l" : "_r"; feet[i] = new Foot { Thigh = B("thigh" + s), Calf = B("calf" + s), Ankle = B("foot" + s), Ball = B("ball" + s), Side = i == 0 ? -1 : 1 }; }
            foreach (string s in new[] { "_l", "_r" }) foreach (string f in new[] { "thumb", "index", "middle", "ring", "pinky" })
            {
                Bone a = B(f + "_01" + s), b = B(f + "_02" + s), c = B(f + "_03" + s); var hand = s == "_l" ? handL : handR;
                // The finger hinge runs across the palm.
                var across = (B("index_01" + s).At - B("pinky_01" + s).At).normalized; if (f == "thumb") across = Vector3.Cross(b.At - a.At, c.At - b.At).sqrMagnitude > 1e-9f ? Vector3.Cross(b.At - a.At, c.At - b.At).normalized : across;
                var palm = PalmOf(s == "_l"); if (f != "thumb" && Vector3.Dot(Quaternion.AngleAxis(30f, across) * (B("middle_01" + s).At - hand.At), palm) < 0f) across = -across;
                foreach (var (bone, j) in new[] { (a, 0), (b, 1), (c, 2) }) fingers.Add(new Finger { T = bone.T, Rest = bone.T.localRotation, Hinge = Quaternion.Inverse(bone.T.parent.rotation) * (transform.rotation * across), Left = s == "_l", Thumb = f == "thumb", Joint = j });
            }
            Curl();
        }

        /// <summary>Direction the palm faces in the rest pose, found from the thumb side and the fingers.</summary>
        Vector3 PalmOf(bool left)
        {
            string s = left ? "_l" : "_r"; Bone h = left ? handL : handR; var along = bones["middle_01" + s].At - h.At; var across = bones["index_01" + s].At - bones["pinky_01" + s].At;
            var n = Vector3.Cross(along, across).normalized; return left ? -n : n;
        }

        public void Bind(Fighter f)
        {
            Init(); Fighter = f; f.Shooter.Fired += () => { sinceShot = 0f; flinchSpeed += new Vector3(-55f, Random.Range(-12f, 12f), 0f); if (Effects != null && Gun != null && visible) Effects.Muzzle(Gun.TransformPoint(Hold.Muzzle), Gun.forward, 1f); };
            f.Hurt += (_, hit, d) => { var local = Quaternion.Inverse(Quaternion.Euler(0f, f.State.Yaw, 0f)) * hit.Direction; flinchSpeed += new Vector3(local.z, local.x * 0.6f, -local.x) * Mathf.Min(d, 60f) * 5f; lastHit = hit.Direction * Mathf.Clamp(d, 20f, 120f); lastHitPoint = hit.Point; };
            Place(f.State);
        }
        bool visible = true;

        /// <summary>Puts another gun in the soldier's hands. The old one is hidden and kept for later.</summary>
        public void Carry(Transform gun, Grip hold) { if (Gun != null && Gun != gun) Gun.gameObject.SetActive(false); Gun = gun; Hold = hold; if (gun != null) gun.gameObject.SetActive(true); }
        /// <summary>Your own body only casts a shadow while you look out of its eyes.</summary>
        public void ShadowOnly(bool on) { visible = !on; foreach (var r in GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On; }

        /// <summary>Stands the body up at a new place, for example at the start of a round.</summary>
        public void Place(in PlayerState s)
        {
            Init(); if (limp) StandUp(); deadFor = -1f; hipYaw = s.Yaw; flinch = flinchSpeed = lean = default; dip = dipSpeed = 0f; lastVelocity = default;
            foreach (var f in feet) { f.Swing = -1f; f.Planted = f.Now = Rest(f, s.Position, hipYaw); f.PlantedTurn = f.NowTurn = Quaternion.Euler(0f, hipYaw + f.Side * 9f, 0f); }
        }

        static Vector3 Rest(Foot f, Vector3 at, float yaw) => at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(f.Side * 0.115f, 0f, f.Side * -0.07f + 0.02f);

        void LateUpdate()
        {
            if (Fighter == null || !ready) return;
            if (!Fighter.Alive) { if (!limp) GoLimp(); deadFor += Time.deltaTime; if (deadFor > 6f) foreach (var r in ragdoll) r.isKinematic = true; return; }
            float b = Mathf.Clamp01(Blend()); var s = Fighter.State; var p = Fighter.Previous;
            var at = Vector3.Lerp(p.Position, s.Position, b); float yaw = Mathf.LerpAngle(p.Yaw, Fighter.Input.Yaw, b), height = Mathf.Lerp(p.Height, s.Height, b);
            Pose(at, s.Velocity, yaw, Fighter.Input.Pitch, height, Mathf.Lerp(p.Lean, s.Lean, b), s.Grounded, Mathf.Min(Time.deltaTime, 0.05f));
        }

        /// <summary>Computes one frame. Public so tests and photo tools can drive it without a match.</summary>
        public void Pose(Vector3 at, Vector3 velocity, float yaw, float pitch, float height, float side, bool grounded, float dt)
        {
            Init(); var flat = new Vector3(velocity.x, 0f, velocity.z); float speed = flat.magnitude; sinceShot += dt;
            transform.SetPositionAndRotation(at, Quaternion.identity);
            // Hips turn towards the walking direction, at most 50 degrees from where the gun points. Walking backwards keeps them forward.
            float want = yaw;
            if (speed > 0.5f) { float dir = Mathf.DeltaAngle(yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg); if (Mathf.Abs(dir) > 100f) dir = Mathf.DeltaAngle(180f, dir); want = yaw + Mathf.Clamp(dir, -50f, 50f); }
            else if (Mathf.Abs(Mathf.DeltaAngle(hipYaw, yaw)) < 38f) want = hipYaw;
            hipYaw = Mathf.LerpAngle(hipYaw, want, 1f - Mathf.Exp(-9f * dt)); float gap = Mathf.DeltaAngle(yaw, hipYaw); if (Mathf.Abs(gap) > 62f) hipYaw = yaw + Mathf.Sign(gap) * 62f;
            var hips = Quaternion.Euler(0f, hipYaw, 0f); var aimFlat = Quaternion.Euler(0f, yaw, 0f);

            var accel = dt > 1e-5f ? (flat - lastVelocity) / dt : default; lastVelocity = flat; lean = Vector3.Lerp(lean, Vector3.ClampMagnitude(accel * 0.006f + flat * 0.018f, 0.20f), 1f - Mathf.Exp(-8f * dt));
            if (grounded && !wasGrounded) dipSpeed -= 1.6f; wasGrounded = grounded; dipSpeed += (-190f * dip - 20f * dipSpeed) * dt; dip += dipSpeed * dt;
            flinchSpeed += (-170f * flinch - 17f * flinchSpeed) * dt; flinch += flinchSpeed * dt;

            StepFeet(at, flat, speed, hips, grounded, dt);
            float crouch = Mathf.InverseLerp(1.8f, 1.25f, height), run = Mathf.InverseLerp(2.2f, 6f, speed), bob = Mathf.Abs(Mathf.Sin(phase * Mathf.PI)) * 0.035f * Mathf.Clamp01(speed / 4f);
            float hipHeight = pelvis.At.y - 0.035f - 0.40f * crouch - Mathf.Max(0f, 1.25f - height) * 0.45f - 0.045f * run + bob + dip;
            // Never lift the hips further than the legs can reach.
            var centre = at + Vector3.up * hipHeight + new Vector3(lean.x, 0f, lean.z) * 0.25f - hips * Vector3.forward * (0.10f * crouch) + aimFlat * Vector3.right * (side * 0.10f);
            foreach (var f in feet)
            {
                float reach = (Vector3.Distance(f.Thigh.At, f.Calf.At) + Vector3.Distance(f.Calf.At, f.Ankle.At)) * 0.992f; var ankle = AnkleOf(f); var hipJoint = centre + hips * (f.Thigh.At - pelvis.At); var d = ankle - hipJoint; float flatD = new Vector2(d.x, d.z).magnitude;
                float highest = ankle.y + Mathf.Sqrt(Mathf.Max(0.01f, reach * reach - flatD * flatD)); if (hipJoint.y > highest) centre.y -= hipJoint.y - highest;
            }
            float sway = Mathf.Sin(phase * Mathf.PI) * Mathf.Clamp01(speed / 3f), breath = Mathf.Sin(Time.time * 1.7f + GetHashCode() % 7) * 0.6f;
            var tilt = Quaternion.AngleAxis(lean.magnitude * 55f, Vector3.Cross(Vector3.up, lean.sqrMagnitude > 1e-6f ? lean.normalized : Vector3.forward));
            Set(pelvis, centre, tilt * hips * Quaternion.Euler(6f + 24f * crouch, sway * 5f, -sway * 3f));
            // The spine twists from the hips to the aim and takes its share of looking up or down.
            float stoop = 7f + 6f * run + 4f * crouch + breath * 0.4f, twist = Mathf.DeltaAngle(hipYaw, yaw) + 20f; reload = Mathf.MoveTowards(reload, Fighter != null && Fighter.Shooter.State.Phase == WeaponPhase.Reloading ? 1f : 0f, dt * 4f);
            for (int i = 0; i < 3; i++)
            {
                var bone = i == 0 ? spine1 : i == 1 ? spine2 : spine3; float k = (i + 1) / 3f;
                var q = Quaternion.Euler(0f, hipYaw + twist * k, 0f) * Quaternion.Euler(Mathf.Lerp(6f + 24f * crouch, stoop + pitch * 0.42f, k) + flinch.x * 0.35f * k, flinch.y * 0.3f * k, -side * 17f * k + flinch.z * 0.3f * k); bone.T.rotation = q * bone.Rest;
            }
            var chest = spine3.T.rotation * Quaternion.Inverse(spine3.Rest);
            // Head stays level and looks exactly where the player aims, cheek near the stock.
            var gaze = Quaternion.Euler(pitch, yaw, 0f); neck.T.rotation = Quaternion.Slerp(chest, gaze, 0.55f) * neck.Rest; head.T.rotation = gaze * Quaternion.Euler(flinch.x * 0.4f + 4f, 0f, 7f - side * 6f) * head.Rest;

            PlaceGun(chest, gaze, speed, sway, dt);
            foreach (var f in feet) SolveLeg(f, hips);
        }

        Vector3 AnkleOf(Foot f) => f.Now + Vector3.up * (f.Ankle.At.y + f.Lift) - f.NowTurn * Vector3.forward * (0.045f * f.Lift * 4f);

        void StepFeet(Vector3 at, Vector3 velocity, float speed, Quaternion hips, bool grounded, float dt)
        {
            // A stride grows with speed. A foot on the ground never moves: only the swinging foot does.
            float stride = Mathf.Lerp(0.55f, 1.32f, Mathf.InverseLerp(0.8f, 6.2f, speed)), stepTime = speed > 0.25f ? Mathf.Clamp(stride / speed, 0.19f, 0.52f) : 0.30f; phase += dt / stepTime * (speed > 0.25f ? 1f : 0f);
            for (int i = 0; i < 2; i++)
            {
                var f = feet[i]; var other = feet[1 - i]; var home = Rest(f, at, hipYaw);
                if (!grounded) { f.Swing = -1f; f.Planted = f.Now = Vector3.Lerp(f.Now, home + Vector3.up * 0.10f + hips * Vector3.forward * (f.Side * 0.16f), 1f - Mathf.Exp(-12f * dt)); f.Lift = 0.05f; f.NowTurn = f.PlantedTurn = hips; continue; }
                if (f.Down)
                {
                    f.Lift = Mathf.MoveTowards(f.Lift, 0f, dt);
                    float behind = speed > 0.25f ? Vector3.Dot(home - f.Planted, velocity / Mathf.Max(speed, 0.01f)) : 0f, off = Vector3.Distance(new Vector3(home.x, 0f, home.z), new Vector3(f.Planted.x, 0f, f.Planted.z)), turned = Quaternion.Angle(f.PlantedTurn, hips * Quaternion.Euler(0f, f.Side * 9f, 0f));
                    bool drop = Mathf.Abs(f.Planted.y - at.y) > 0.45f, go = speed > 0.25f ? behind > stride * 0.42f || off > stride * 0.85f : off > 0.16f || turned > 34f;
                    // Running has a moment with both feet in the air. Walking keeps one down.
                    if ((go && (other.Down || other.Swing > (speed > 3.4f ? 0.52f : 0.96f))) || drop || off > 1.1f) { f.Swing = 0f; f.From = f.Planted; f.FromTurn = f.PlantedTurn; f.Length = Mathf.Clamp(stepTime * (speed > 3.4f ? 1.32f : 0.92f), 0.17f, 0.42f); }
                }
                if (f.Down) continue;
                f.Swing += dt / f.Length; float k = Mathf.Clamp01(f.Swing), left = (1f - k) * f.Length; var land = home + velocity * (left + stepTime * 0.45f); land.y = Ground(land, at.y, out var normal);
                f.Now = Vector3.Lerp(f.From, land, k * k * (3f - 2f * k)); f.Lift = Mathf.Sin(k * Mathf.PI) * Mathf.Lerp(0.07f, 0.22f, speed / 6f); f.NowTurn = Quaternion.Slerp(f.FromTurn, hips * Quaternion.Euler(0f, f.Side * 9f, 0f), k);
                if (k < 1f) continue; f.Swing = -1f; f.Lift = 0f; f.Planted = f.Now = land; f.PlantedTurn = f.NowTurn = Quaternion.FromToRotation(Vector3.up, normal) * f.NowTurn;
            }
        }

        static float Ground(Vector3 p, float level, out Vector3 normal)
        {
            if (Physics.Raycast(new Vector3(p.x, level + 0.55f, p.z), Vector3.down, out var h, 1.2f, 1, QueryTriggerInteraction.Ignore)) { normal = h.normal.y > 0.7f ? h.normal : Vector3.up; return h.point.y; }
            normal = Vector3.up; return level;
        }

        void Set(Bone b, Vector3 at, Quaternion turn) => b.T.SetPositionAndRotation(at, turn * b.Rest);

        void SolveLeg(Foot f, Quaternion hips)
        {
            var ankle = AnkleOf(f); float tip = f.Down ? 0f : Mathf.Lerp(32f, -14f, Mathf.Clamp01(f.Swing)) * Mathf.Clamp01(f.Lift * 9f); var foot = f.NowTurn * Quaternion.Euler(tip, 0f, 0f);
            Limb(f.Thigh, f.Calf, f.Ankle, ankle, hips * new Vector3(f.Side * 0.16f, 0f, 1f), Vector3.forward); f.Ankle.T.rotation = foot * f.Ankle.Rest;
        }

        /// <summary>Two-bone reach. The middle joint bends towards the pole.</summary>
        void Limb(Bone a, Bone b, Bone c, Vector3 goal, Vector3 pole, Vector3 restPole)
        {
            float l1 = Vector3.Distance(a.At, b.At), l2 = Vector3.Distance(b.At, c.At); var start = a.T.position; var to = goal - start; float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.999f); var dir = to.normalized;
            float cos = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f), sin = Mathf.Sqrt(1f - cos * cos); var side = Vector3.ProjectOnPlane(pole, dir).normalized; var mid = start + dir * (cos * l1) + side * (sin * l1); var end = start + dir * d;
            a.T.rotation = Between(b.At - a.At, restPole, mid - start, side) * a.Rest; b.T.rotation = Between(c.At - b.At, restPole, end - mid, side) * b.Rest;
        }
        static Quaternion Between(Vector3 fromDir, Vector3 fromPole, Vector3 toDir, Vector3 toPole) => Quaternion.LookRotation(toDir, toPole) * Quaternion.Inverse(Quaternion.LookRotation(fromDir, fromPole));

        void PlaceGun(Quaternion chest, Quaternion gaze, float speed, float sway, float dt)
        {
            var shoulder = spine3.T.position + chest * (upperR.At - spine3.At); bool sprint = Fighter != null && Fighter.Input.Has(Buttons.Sprint) && speed > 5f; carry = Mathf.MoveTowards(carry, sprint && sinceShot > 0.4f ? 1f : 0f, dt * 5f); float c = Mathf.SmoothStep(0f, 1f, carry), kick = Mathf.Exp(-sinceShot * 16f) * Mathf.Clamp01(sinceShot * 60f);
            // At the ready the stock sits in the shoulder and the sights are in front of the eyes. Sprinting carries the gun across the chest.
            var aimTurn = gaze * Quaternion.Euler(-kick * 4f, 0f, 0f); var carryTurn = Quaternion.Euler(0f, gaze.eulerAngles.y, 0f) * Quaternion.Euler(24f, -52f + sway * 6f, 12f); var turn = Quaternion.Slerp(aimTurn, carryTurn, c) * Quaternion.Euler(-14f * reload, -10f * reload, -22f * reload);
            var butt = Vector3.Lerp(head.T.position + gaze * new Vector3(0.075f, -0.085f, 0.055f), shoulder + chest * new Vector3(-0.04f, -0.20f, 0.17f), Mathf.Max(c, reload * 0.35f)); butt = Vector3.Lerp(butt, shoulder + chest * new Vector3(-0.055f, -0.035f, 0.10f), 0.45f * (1f - c)) - turn * Vector3.forward * (kick * 0.03f);
            var origin = butt - turn * Hold.Butt; if (Gun != null) Gun.SetPositionAndRotation(origin, turn);
            // Right hand: palm on the grip from the right. Left hand: palm up under the fore-end, or working at the magazine while reloading.
            clavR.T.rotation = chest * Quaternion.Euler(0f, -9f, 5f) * clavR.Rest; clavL.T.rotation = chest * Quaternion.Euler(0f, 13f, -4f) * clavL.Rest;
            Hand(upperR, lowerR, handR, origin + turn * Hold.Right, turn, new Vector3(-0.10f, -0.42f, 0.90f), new Vector3(-0.96f, 0f, -0.1f), gaze * new Vector3(0.75f, -1f, -0.35f), false);
            float work = reload * (0.5f + 0.5f * Mathf.Sin(Time.time * 7f)); var left = Vector3.Lerp(Hold.Left, new Vector3(-0.05f, -0.16f, 0.0f), reload * 0.6f + work * 0.4f);
            Hand(upperL, lowerL, handL, origin + turn * left, turn, Hold.LeftFingers, new Vector3(0.35f, 0.9f, -0.35f), gaze * new Vector3(-0.45f, -1f, -0.1f), true);
        }
        float carry;

        void Hand(Bone upper, Bone lower, Bone hand, Vector3 wrist, Quaternion gun, Vector3 fingersDir, Vector3 palmDir, Vector3 pole, bool left)
        {
            // Elbows bend outwards and down from the rest pose, whose forearms bend forwards.
            Limb(upper, lower, hand, wrist, pole, Vector3.back); string s = left ? "_l" : "_r"; var along = bones["middle_01" + s].At - hand.At;
            var turn = Quaternion.LookRotation(gun * fingersDir, gun * palmDir) * Quaternion.Inverse(Quaternion.LookRotation(along, PalmOf(left))); hand.T.rotation = turn * hand.Rest;
        }

        void Curl() { foreach (var f in fingers) f.T.localRotation = Quaternion.AngleAxis(f.Thumb ? 12f + f.Joint * 10f : (f.Joint == 0 ? 42f : 52f) * (f.Left ? 0.72f : 1f), f.Hinge) * f.Rest; }

        // ---------------------------------------------------------------- ragdoll
        void BuildRagdoll()
        {
            (string bone, string end, float radius, float mass, string parent, float swing, float twist)[] parts =
            {
                ("pelvis", "spine_02", 0.13f, 14f, null, 0, 0), ("spine_02", "neck_01", 0.15f, 20f, "pelvis", 22, 18), ("head", null, 0.105f, 5f, "spine_02", 35, 30), ("upperarm_l", "lowerarm_l", 0.05f, 3f, "spine_02", 75, 40), ("lowerarm_l", "hand_l", 0.045f, 2f, "upperarm_l", 60, 10), ("upperarm_r", "lowerarm_r", 0.05f, 3f, "spine_02", 75, 40), ("lowerarm_r", "hand_r", 0.045f, 2f, "upperarm_r", 60, 10),
                ("thigh_l", "calf_l", 0.075f, 9f, "pelvis", 50, 20), ("calf_l", "foot_l", 0.06f, 5f, "thigh_l", 55, 5), ("thigh_r", "calf_r", 0.075f, 9f, "pelvis", 50, 20), ("calf_r", "foot_r", 0.06f, 5f, "thigh_r", 55, 5)
            };
            Physics.IgnoreLayerCollision(RagdollLayer, Fighter.BodyLayer, true); Physics.IgnoreLayerCollision(RagdollLayer, RagdollLayer, false);
            foreach (var p in parts)
            {
                var t = bones[p.bone].T; t.gameObject.layer = RagdollLayer; var r = t.gameObject.AddComponent<Rigidbody>(); r.mass = p.mass; r.linearDamping = 0.08f; r.angularDamping = 0.6f; r.interpolation = RigidbodyInterpolation.Interpolate; r.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; r.maxDepenetrationVelocity = 2f;
                if (p.end == null) { var c = t.gameObject.AddComponent<SphereCollider>(); c.radius = p.radius; c.center = t.InverseTransformVector(Vector3.up * 0.09f); }
                else { var c = t.gameObject.AddComponent<CapsuleCollider>(); var v = t.InverseTransformPoint(bones[p.end].T.position); int axis = Mathf.Abs(v.x) > Mathf.Abs(v.y) ? (Mathf.Abs(v.x) > Mathf.Abs(v.z) ? 0 : 2) : (Mathf.Abs(v.y) > Mathf.Abs(v.z) ? 1 : 2); c.direction = axis; c.center = v * 0.5f; c.radius = p.radius; c.height = v.magnitude + p.radius * 0.9f; }
                if (p.parent != null)
                {
                    var j = t.gameObject.AddComponent<CharacterJoint>(); j.connectedBody = bones[p.parent].T.GetComponent<Rigidbody>(); j.enableProjection = true; j.enablePreprocessing = false; var along = p.end != null ? t.InverseTransformPoint(bones[p.end].T.position).normalized : Vector3.up; j.axis = along; j.swingAxis = Vector3.Cross(along, Mathf.Abs(along.x) < 0.8f ? Vector3.right : Vector3.forward).normalized;
                    j.lowTwistLimit = new SoftJointLimit { limit = -p.twist }; j.highTwistLimit = new SoftJointLimit { limit = p.twist }; j.swing1Limit = new SoftJointLimit { limit = p.swing }; j.swing2Limit = new SoftJointLimit { limit = p.swing * 0.7f };
                }
                r.isKinematic = true; ragdoll.Add(r);
            }
        }
        public const int RagdollLayer = 9;

        void GoLimp()
        {
            limp = true; deadFor = 0f; if (ragdoll.Count == 0) BuildRagdoll(); var v = Fighter.State.Velocity;
            foreach (var r in ragdoll) { r.isKinematic = false; r.linearVelocity = v * 0.8f + lastHit.normalized * 0.7f; r.angularVelocity = Random.insideUnitSphere; r.GetComponent<Collider>().enabled = true; }
            Rigidbody near = null; float best = 9f; foreach (var r in ragdoll) { float d = Vector3.Distance(r.worldCenterOfMass, lastHitPoint); if (d < best) { best = d; near = r; } }
            if (near != null) near.AddForceAtPosition(lastHit * Mathf.Min(near.mass, 9f) * 0.055f, lastHitPoint, ForceMode.Impulse);
            if (Gun != null) { gunHome = Gun.parent; var g = Gun.gameObject.GetComponent<Rigidbody>(); if (g == null) { g = Gun.gameObject.AddComponent<Rigidbody>(); var c = Gun.gameObject.AddComponent<BoxCollider>(); c.center = new Vector3(0f, 0f, 0.1f); c.size = new Vector3(0.05f, 0.12f, 0.85f); Gun.gameObject.layer = RagdollLayer; g.mass = 3.4f; } g.isKinematic = false; g.linearVelocity = v + Vector3.up * 0.8f; g.angularVelocity = Random.insideUnitSphere * 3f; }
        }

        void StandUp() { limp = false; foreach (var r in ragdoll) { r.isKinematic = true; r.GetComponent<Collider>().enabled = false; } if (Gun != null && Gun.TryGetComponent(out Rigidbody g)) g.isKinematic = true; }
    }
}
