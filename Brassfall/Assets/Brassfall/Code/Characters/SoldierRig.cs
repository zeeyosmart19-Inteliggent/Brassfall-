using System.Collections.Generic;
using Brassfall.Sim;
using Brassfall.World;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Brassfall.Characters
{
    /// <summary>
    /// Moves a soldier's skeleton with recorded human motion. Again and again the recording that best continues the movement is looked up in the
    /// MotionLibrary. The body is then fitted to what the simulation says: a foot stays where it was put down, chest and gun follow the aim,
    /// and the head is as high as the player's eye.
    /// </summary>
    public sealed class SoldierRig : MonoBehaviour
    {
        const int N = MotionLibrary.Bones, Pelvis = 0, Spine1 = 1, Spine3 = 3, Neck = 4, Head = 5, ClavL = 6, UpperL = 7, LowerL = 8, HandL = 9, ClavR = 10, UpperR = 11, LowerR = 12, HandR = 13, ThighL = 14, ThighR = 18;
        sealed class Bone { public Transform T; public Quaternion Rest; public Vector3 At; }
        sealed class Finger { public Transform T; public Quaternion Rest; public Vector3 Hinge; public bool Left, Thumb; public int Joint; }
        sealed class Foot
        {
            public int Thigh; public bool Locked; public Vector3 At, Lock, Gap, Normal = Vector3.up; public float Yaw, LockYaw, YawGap, Level, Hop = 1f; public Vector3 HopGap; public float HopYaw; public Quaternion Turn;
        }

        /// <summary>Weapon-space places for the two wrists and the shoulder end of the stock.</summary>
        [System.Serializable] public struct Grip { public Vector3 Right, Left, Butt, Muzzle; public Vector3 LeftFingers; }

        public Fighter Fighter; public CombatEffects Effects;
        /// <summary>Interpolation between simulation ticks, supplied by the match.</summary>
        public System.Func<float> Blend = () => 1f;
        public Transform Gun; public Grip Hold = DefaultGrip;
        public static Grip DefaultGrip => new() { Right = new Vector3(0.012f, -0.055f, -0.175f), Left = new Vector3(-0.045f, -0.045f, 0.20f), Butt = new Vector3(0f, -0.03f, -0.36f), Muzzle = new Vector3(0f, 0.034f, 0.62f), LeftFingers = new Vector3(0.62f, 0.25f, 0.74f) };
        /// <summary>For the no-sliding test: does this foot carry the body, and where is the ball of it really?</summary>
        public bool FootDown(int i) => feet[i].Locked; public Vector3 FootAt(int i) => body[feet[i].Thigh + 3].T.position;
        public Transform BoneOf(string n) => bones[n].T; public Quaternion RestOf(string n) => bones[n].Rest;
        /// <summary>What is playing, for tools: clip name and second.</summary>
        public string Playing => lib == null ? "" : $"{lib.Clips[now.Clip].Name}{(now.Flip ? "*" : "")}@{now.Frame / MotionLibrary.Hz:F1}";
        public int Switches { get; private set; }
        /// <summary>0 = at the ready, 1 = looking over the sights. Used when no fighter is behind the body.</summary>
        [System.NonSerialized] public float Aiming;

        readonly Dictionary<string, Bone> bones = new(); readonly Bone[] body = new Bone[N]; readonly Foot[] feet = { new() { Thigh = ThighL }, new() { Thigh = ThighR } }; readonly List<Finger> fingers = new();
        MotionLibrary lib; MotionMoment now; bool ready, limp, visible = true;
        // The body in the frame of its own hips (as recorded) and in the world (as shown).
        readonly Quaternion[] shown = new Quaternion[N], shownWas = new Quaternion[N], sample = new Quaternion[N], other = new Quaternion[N], q = new Quaternion[N]; readonly Vector3[] off = new Vector3[N], offSpeed = new Vector3[N], p = new Vector3[N]; Vector3 hip, hipWas, hipOff, hipOffSpeed;
        Vector3 root, rootSpeed, shift; float rootYaw, idleYaw, rate = 1f, stride = 1f, warp, sinceSearch, fade = 0.09f, lastDt = 1f / 60f, taste; Vector2 clipSpeed; bool backwards; Vector3? wish; Vector3 wishWas; MotionKind kindWas;
        float lift, liftSpeed, drop, chestMean, prone, kneel, dip, dipSpeed; bool flying; float air, landing, fallSpeed;
        float sinceShot = 9f, reload, low, carry, aim; Vector3 flinch, flinchSpeed;

        // ---------------------------------------------------------------- setting up

        public void Init()
        {
            if (ready) return; ready = true; lib = MotionLibrary.Get(); taste = Random.Range(-1f, 1f); idleStand = lib.Find("Swat_ID", true); idleKneel = lib.Find("Male2_B24_WalkToCrouch", true); idleLie = lib.Find("Male1_A9_LieDown", true); throwClip = lib.Find("111_33"); slideClip = lib.Find("131_05"); backClip = lib.Find("90_18"); kneesClip = lib.Find("Male2_D14_ReadyToCrouch"); dyingClip = lib.Find("Given_Dying"); reloadClip = lib.Find("Given_Reloading"); strafeWay = lib.Face(new MotionMoment { Clip = lib.Find("Given_Strafe") }); rec = ReloadMotion.Get();
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = new Bone { T = t, Rest = Quaternion.Inverse(transform.rotation) * t.rotation, At = transform.InverseTransformPoint(t.position) };
            Bone B(string n) => bones.TryGetValue(n, out var b) ? b : throw new MissingReferenceException("Soldier bone " + n);
            for (int i = 0; i < N; i++) { body[i] = B(MotionLibrary.Names[i]); shown[i] = shownWas[i] = q[i] = Quaternion.identity; }
            foreach (string s in new[] { "_l", "_r" }) foreach (string f in new[] { "thumb", "index", "middle", "ring", "pinky" })
            {
                Bone a = B(f + "_01" + s), b = B(f + "_02" + s), c = B(f + "_03" + s); var hand = s == "_l" ? body[HandL] : body[HandR];
                // The finger hinge runs across the palm.
                var across = (B("index_01" + s).At - B("pinky_01" + s).At).normalized; if (f == "thumb") across = Vector3.Cross(b.At - a.At, c.At - b.At).sqrMagnitude > 1e-9f ? Vector3.Cross(b.At - a.At, c.At - b.At).normalized : across;
                var palm = PalmOf(s == "_l"); if (f != "thumb" && Vector3.Dot(Quaternion.AngleAxis(30f, across) * (B("middle_01" + s).At - hand.At), palm) < 0f) across = -across;
                foreach (var (bone, j) in new[] { (a, 0), (b, 1), (c, 2) }) fingers.Add(new Finger { T = bone.T, Rest = bone.T.localRotation, Hinge = Quaternion.Inverse(bone.T.parent.rotation) * (transform.rotation * across), Left = s == "_l", Thumb = f == "thumb", Joint = j });
            }
            Curl(); for (int i = 0; i < N; i++) home[i] = body[i].T.localPosition; doll = new Ragdoll(transform, BoneOf);
            // Where in the recording the knees begin to give way.
            var m = new MotionMoment { Clip = kneesClip }; float top = lib.HipAt(m, 0f); while (kneesFrom < lib.Clips[kneesClip].Count - 1 && lib.HipAt(m, kneesFrom / MotionLibrary.Hz) > top - 0.03f) kneesFrom++;
        }

        /// <summary>Direction the palm faces in the rest pose, found from the thumb side and the fingers.</summary>
        Vector3 PalmOf(bool left)
        {
            string s = left ? "_l" : "_r"; Bone h = left ? body[HandL] : body[HandR]; var along = bones["middle_01" + s].At - h.At; var across = bones["index_01" + s].At - bones["pinky_01" + s].At;
            var n = Vector3.Cross(along, across).normalized; return left ? -n : n;
        }
        void Curl() { for (int i = 0; i < fingers.Count; i++) { var f = fingers[i]; f.T.localRotation = Quaternion.AngleAxis((f.Thumb ? 12f + f.Joint * 10f : (f.Joint == 0 ? 42f : 52f) * (f.Left ? 0.72f : 1f)) * (f.Left ? closed : closedRight) + (f.Left ? flex[i] : 0f), f.Hinge) * f.Rest; } }
        /// <summary>What the recorded fingers of the left hand do on top of their grip, in degrees per joint.</summary>
        readonly float[] flex = new float[ReloadMotion.Fingers];
        float closed = 1f, closedRight = 1f;
        /// <summary>Opens and closes the hands. 1 is their grip on the gun.</summary>
        void Fingers(float left, float right = 1f, bool moving = false) { if (!moving && Mathf.Abs(left - closed) + Mathf.Abs(right - closedRight) < 0.02f) return; closed = left; closedRight = right; Curl(); }

        public void Bind(Fighter f)
        {
            Init(); Fighter = f; f.Shooter.Fired += () => { sinceShot = 0f; flinchSpeed += new Vector3(-55f, Random.Range(-12f, 12f), 0f); if (Effects != null && Gun != null && visible) Effects.Muzzle(Gun.TransformPoint(Hold.Muzzle), Gun.forward, 1f); };
            f.Hurt += (_, hit, d) => Struck(hit, d);
            Place(f.State);
        }

        /// <summary>Puts another gun in the soldier's hands. The old one is hidden and kept for later.</summary>
        public void Carry(Transform gun, Grip hold)
        {
            // Somebody who changes guns puts the old one down first.
            if (Gun != null && gun != null && gun != Gun && Fighter != null && Fighter.Alive && !limp && Fighter.Shooter.Swap01 > 0.62f) { gun.gameObject.SetActive(false); next = gun; nextHold = hold; } else Take(gun, hold);
        }
        void Take(Transform gun, Grip hold)
        {
            next = null; if (Gun != null && Gun != gun) Gun.gameObject.SetActive(false); Gun = gun; Hold = hold; parts = null; handKnown = false; if (gun == null) return; gun.gameObject.SetActive(true);
            if (!known.TryGetValue(gun, out parts)) parts = known[gun] = new GunParts(gun, Fighter != null ? GunRig.Of(Fighter.Shooter.Info.Id) : null);
        }
        /// <summary>Your own body only casts a shadow while you look out of its eyes.</summary>
        public void ShadowOnly(bool on) { visible = !on; foreach (var r in GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On; }

        /// <summary>Stands the body up at a new place, for example at the start of a round.</summary>
        public void Place(in PlayerState s)
        {
            Init(); if (limp) StandUp(); if (next != null) Take(next, nextHold); work = 0f; jolt = joltSpeed = push = pushSpeed = default; handKnown = false; flinch = flinchSpeed = default; low = carry = reload = 0f; Stand(s.Position, s.Yaw, s.Velocity);
        }

        void Stand(Vector3 at, float yaw, Vector3 velocity)
        {
            root = at; rootSpeed = Flat(velocity); shift = default; rootYaw = idleYaw = yaw + 50f; rate = stride = 1f; warp = lift = liftSpeed = drop = dip = dipSpeed = prone = kneel = air = landing = 0f; flying = false; sinceSearch = Random.value * 0.1f; clipSpeed = default; wishWas = rootSpeed; kindWas = MotionKind.Stand;
            now = new MotionMoment { Clip = idleStand }; stillFor = 0f; now.Frame = Random.Range(0, lib.Clips[now.Clip].Count); lib.Sample(now, shown, out hip); hipWas = hip; hipOff = hipOffSpeed = default; for (int i = 0; i < N; i++) { shownWas[i] = shown[i]; off[i] = offSpeed[i] = default; } chestMean = YawOf(shown[Spine3]);
            foreach (var f in feet) { f.Locked = false; f.Gap = default; f.YawGap = 0f; f.Hop = 1f; f.Level = at.y; f.Normal = Vector3.up; }
        }

        // ---------------------------------------------------------------- every frame

        void LateUpdate()
        {
            if (Fighter == null || !ready) return;
            if (!Fighter.Alive) { Dead(Mathf.Min(Time.deltaTime, 0.05f)); return; }
            Show(Mathf.Min(Time.deltaTime, 0.05f));
        }

        /// <summary>Shows the fighter as it is between the last two ticks.</summary>
        public void Show(float dt)
        {
            float b = Mathf.Clamp01(Blend()); var s = Fighter.State; var was = Fighter.Previous;
            var at = Vector3.Lerp(was.Position, s.Position, b); float yaw = Mathf.LerpAngle(was.Yaw, Fighter.Input.Yaw, b), height = Mathf.Lerp(was.Height, s.Height, b);
            wish = Wish(s, dt); Pose(at, s.Velocity, yaw, Fighter.Input.Pitch, height, Mathf.Lerp(was.Lean, s.Lean, b), s.Grounded, dt);
        }

        /// <summary>The speed the fighter is about to have. Of somebody on another computer only the past is known, so that one is guessed.</summary>
        Vector3 Wish(in PlayerState s, float dt)
        {
            var v = Flat(s.Velocity); var i = Fighter.Input; if (s.SlideTime > 0f || !s.Grounded) return v; if (Fighter.Puppet) { var a = (v - puppetSpeed) / Mathf.Max(dt, 1e-3f); puppetSpeed = v; puppetPush = Vector3.Lerp(puppetPush, a, 1f - Mathf.Exp(-12f * dt)); return Vector3.ClampMagnitude(v + puppetPush * 0.10f, Mathf.Max(6.2f, v.magnitude)); }
            if (i.Move.sqrMagnitude < 0.01f) return default; var w = Quaternion.Euler(0f, i.Yaw, 0f) * new Vector3(i.Move.x, 0f, i.Move.y);
            // Against a wall nobody gets anywhere, however hard they push.
            return Vector3.ClampMagnitude(w, 1f) * Mathf.Min(PlayerSim.TargetSpeed(s, i, i.Move, human), v.magnitude + 2.6f);
        }
        float strafeWay; Vector3 puppetSpeed, puppetPush; static readonly MoveConfig human = new();

        /// <summary>Computes one frame. Public so tests and photo tools can drive it without a match.</summary>
        public void Pose(Vector3 at, Vector3 velocity, float yaw, float pitch, float height, float side, bool grounded, float dt)
        {
            Init(); if (dt <= 0f) return; doll.Remember(dt); lastDt = dt; sinceShot += dt; sinceSearch += dt; pitch = Mathf.DeltaAngle(0f, pitch); var flat = Flat(velocity); var going = wish ?? flat; wish = null; transform.SetPositionAndRotation(at, Quaternion.identity);
            if ((at - root).sqrMagnitude > 4f) Stand(at, yaw, velocity); Follow(at, flat, grounded, dt); float speed = rootSpeed.magnitude;
            var kind = Fighter != null ? (MotionKind)(int)Fighter.State.Stance : height > 1.5f ? MotionKind.Stand : height > 0.95f ? MotionKind.Crouch : MotionKind.Prone; if (kind == MotionKind.Stand && height < 1.2f && hip.y < 0.34f) kind = MotionKind.Crouch; // up over the knees

            Fly(velocity, grounded, speed, dt); float want = WantedHips(yaw, going, kind);
            Glide(grounded); if (!flying && !sliding) Think(flat, going, speed, want, kind, dt);
            Advance(speed, dt); TurnHips(yaw, want, speed, kind, dt);
            prone = Mathf.MoveTowards(prone, Mathf.InverseLerp(1.05f, 0.70f, height), dt * 4f); kneel = Mathf.MoveTowards(kneel, kind == MotionKind.Crouch && speed < 0.4f && going.sqrMagnitude < 0.1f ? 1f : 0f, dt * 4f); flinchSpeed += (-170f * flinch - 17f * flinchSpeed) * dt; flinch += flinchSpeed * dt;

            Load(dt); Torso(yaw, pitch, side, speed, kind, dt); Heights(at, yaw, height, side, kind, grounded, dt); Legs(at, speed, dt); Arms(yaw, pitch, speed, kind, dt);
            Show();
        }

        /// <summary>Decides whether to look for another recording now, to play on, or to stand still.</summary>
        void Think(Vector3 flat, Vector3 going, float speed, float want, MotionKind kind, float dt)
        {
            bool changed = kind != kindWas || (going - wishWas).sqrMagnitude > 1.7f, still = going.sqrMagnitude < 0.04f && speed < 0.3f; stillFor = still && !changed ? stillFor + dt : 0f; ref var c = ref lib.Clips[now.Clip];
            // Getting up, kneeling down or lying down is played to its end.
            float level = kind == MotionKind.Stand ? 0.91f : kind == MotionKind.Crouch ? 0.39f : 0.12f, gap = Mathf.Abs(lib.HipAt(now, 0f) - level); bool under = !changed && c.Kind == kind && !c.Loop && gap > 0.10f && Mathf.Abs(lib.HipAt(now, 0.3f) - level) < gap - 0.01f && lib.Left(now) > 0.3f && (speed < 1.2f || kind == MotionKind.Prone); if (under) return;
            if (stillFor > 0.45f && !changed && Mathf.Abs(Mathf.DeltaAngle(rootYaw, want)) < 25f)
            {
                int rest = kind == MotionKind.Stand ? idleStand : kind == MotionKind.Crouch ? idleKneel : idleLie; if (now.Clip == rest) return; Switch(new MotionMoment { Clip = rest, Frame = Random.Range(0, lib.Clips[rest].Count), Flip = lib.Clips[rest].OnlyFlip }, 0.16f); return;
            }
            if (changed || sinceSearch > 0.13f + 0.03f * taste || lib.Left(now) < 0.36f) { Choose(flat, going, want, kind); if (changed) wishWas = going; kindWas = kind; }
        }
        float stillFor; int idleStand, idleKneel, idleLie;

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
        static float YawOf(Quaternion t) { var f = t * Vector3.forward; return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }
        static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        static float Near(float halfLife, float dt) => 1f - Mathf.Exp(-0.6931f * dt / halfLife);
        /// <summary>Lets a difference and its speed fade out smoothly, like a damped spring at rest.</summary>
        static void Fade(ref Vector3 x, ref Vector3 v, float halfLife, float dt) { float w = 1.3863f / halfLife, e = Mathf.Exp(-w * dt); var j = v + x * w; x = e * (x + j * dt); v = e * (v - j * (w * dt)); }
        static void Fade(ref float x, ref float v, float halfLife, float dt) { float w = 1.3863f / halfLife, e = Mathf.Exp(-w * dt), j = v + x * w; x = e * (x + j * dt); v = e * (v - j * (w * dt)); }
        static Vector3 Vec(Quaternion t) { if (t.w < 0f) t = new Quaternion(-t.x, -t.y, -t.z, -t.w); var v = new Vector3(t.x, t.y, t.z); float s = v.magnitude; return s < 1e-6f ? v * 2f : v * (2f * Mathf.Atan2(s, t.w) / s); }
        static Quaternion Rot(Vector3 v) { float a = v.magnitude; if (a < 1e-6f) return Quaternion.identity; v *= Mathf.Sin(a * 0.5f) / a; return new Quaternion(v.x, v.y, v.z, Mathf.Cos(a * 0.5f)); }

        /// <summary>The body has weight: it follows the simulated position a few centimetres late, and stairs are climbed smoothly.</summary>
        void Follow(Vector3 at, Vector3 flat, bool grounded, float dt)
        {
            var e = Flat(root - at) + flat * dt; var ev = rootSpeed - flat; Fade(ref e, ref ev, 0.06f, dt); rootSpeed = flat + ev; float up = root.y - at.y; up = Mathf.Clamp(up * Mathf.Exp(-(grounded ? 11f : 26f) * dt), -0.45f, 0.45f); root = new Vector3(at.x + e.x, at.y + up, at.z + e.z);
        }

        /// <summary>Where the hips should face. They turn towards the movement as far as the waist allows while the chest stays with the gun.</summary>
        float WantedHips(float yaw, Vector3 going, MotionKind kind)
        {
            float v = going.magnitude; if (sliding) return idleYaw = rootYaw = yaw + Mathf.Clamp(Mathf.DeltaAngle(yaw, YawOf(rootSpeed)), -60f, 60f); if (kind == MotionKind.Prone) return idleYaw = yaw + 4f;
            if (v < 0.4f) { float ideal = yaw + (kind == MotionKind.Crouch ? 32f : 48f); if (Mathf.Abs(Mathf.DeltaAngle(idleYaw, ideal)) > 34f) idleYaw = ideal; return idleYaw; }
            float d = Mathf.DeltaAngle(yaw, YawOf(going)), across = kind == MotionKind.Stand ? Mathf.InverseLerp(50f, 68f, Mathf.Abs(d)) * Mathf.InverseLerp(128f, 112f, Mathf.Abs(d)) : 0f, crab = strafeWay; backwards = Mathf.Abs(d) > (backwards ? 86f : 106f); if (backwards) d = Mathf.DeltaAngle(180f, d);
            float slow = 18f + Mathf.Clamp(d * 0.55f, -45f, 50f), quick = 8f + Mathf.Clamp(d * 0.75f, -50f, 62f); slow = Mathf.Lerp(slow, crab, across); // slow steps to the side are taken with the hips to the front, as recorded
            idleYaw = rootYaw; return yaw + Mathf.Lerp(slow, quick, Mathf.InverseLerp(2.2f, 3.4f, v));
        }

        /// <summary>Looks for a recording that continues the movement better than the one that plays.</summary>
        void Choose(Vector3 flat, Vector3 going, float want, MotionKind kind)
        {
            // Asked for is a speed that was really recorded. Playing faster and stepping longer does the rest.
            float full = going.magnitude, ease = kind == MotionKind.Crouch ? 0.6f : kind == MotionKind.Prone ? 0.8f : full > 5.2f ? 5.2f / full : Mathf.Lerp(0.8f, 1f, Mathf.InverseLerp(2.2f, 3.4f, full)); going *= ease; flat *= ease;
            sinceSearch = 0f; var ask = lib.Describe(now); ask.Speed = Local(rootSpeed * ease); Vector3 place = default, v = flat;
            for (int i = 1; i <= 13; i++) { v = Vector3.MoveTowards(v, going, 26f * 0.05f); place += v * 0.05f; if (i == 4) ask.At1 = Local(place); else if (i == 8) ask.At2 = Local(place); else if (i == 13) ask.At3 = Local(place); }
            float turn = Mathf.DeltaAngle(rootYaw, want); ask.Face1 = Ahead(turn, MotionLibrary.Ahead.x); ask.Face2 = Ahead(turn, MotionLibrary.Ahead.y); ask.Face3 = Ahead(turn, MotionLibrary.Ahead.z);
            float level = kind == MotionKind.Stand ? 0.91f : kind == MotionKind.Prone ? 0.13f : going.magnitude < 0.4f ? 0.39f : 0.80f; ask.HipSoon = Mathf.MoveTowards(ask.Hip, level, 0.34f);
            bool stay = lib.Clips[now.Clip].Kind == kind && lib.Left(now) >= 0.36f; float limit = stay ? lib.Cost(ask, now) * 0.86f - 0.06f : float.MaxValue; if (limit <= 0f || !lib.Search(ask, kind, limit, out var best, out _)) return;
            if (best.Clip == now.Clip && best.Flip == now.Flip && Mathf.Abs(best.Frame - now.Frame) < 5f) return; Switch(best, lib.Clips[now.Clip].Kind == kind ? 0.09f : 0.15f);
        }
        float2 Local(Vector3 v) => MotionLibrary.Turn(new float2(v.x, v.z), -rootYaw);
        static float2 Ahead(float turn, float seconds) => MotionLibrary.Turn(new float2(0f, 1f), turn * (1f - Mathf.Exp(-6f * seconds)));

        /// <summary>Goes over to another recording. What the body shows and how fast it moves is kept, and the difference fades away.</summary>
        void Switch(MotionMoment to, float halfLife)
        {
            Switches++; fade = halfLife; lib.Sample(to, sample, out var h); var before = to; before.Frame -= rate * lastDt * MotionLibrary.Hz; lib.Sample(before, other, out var hb); float k = 1f / lastDt;
            for (int i = 0; i < N; i++) { off[i] = Vec(shown[i] * Quaternion.Inverse(sample[i])); offSpeed[i] = Vector3.ClampMagnitude((Vec(shown[i] * Quaternion.Inverse(shownWas[i])) - Vec(sample[i] * Quaternion.Inverse(other[i]))) * k, 14f); }
            hipOff = hip - h; hipOffSpeed = Vector3.ClampMagnitude((hip - hipWas - (h - hb)) * k, 2.5f); now = to; clipSpeed = lib.Speed(now, out _);
        }

        /// <summary>Plays on, a little faster or slower and with longer or shorter steps, so that the feet cover exactly the ground the body covers.</summary>
        void Advance(float speed, float dt)
        {
            var cv = lib.Speed(now, out _); clipSpeed = Vector2.Lerp(clipSpeed, cv, 1f - Mathf.Exp(-14f * dt)); float cs = clipSpeed.magnitude, r = 1f, s = 1f;
            if (speed > 0.35f && cs > 0.35f) { float k = speed / cs; r = Mathf.Clamp(Mathf.Pow(k, 0.6f), 0.72f, 1.42f); s = Mathf.Clamp(k / r, 0.55f, 1.6f); } else if (speed > 0.35f) r = 1.35f; else if (cs > 0.35f) { r = 1.3f; s = Mathf.Max(0.3f, speed / cs); }
            // A body that is still much higher or lower than the simulation wants hurries.
            float behind = Mathf.Abs(lift) - 0.16f; if (behind > 0f && !flying) r = Mathf.Max(r, 1f + Mathf.Min(prone > 0.02f ? 2.4f : 1.5f, behind * 6f)); if (GoingToKneel && lift < -0.03f) r = Mathf.Max(r, 2.1f); if (s != stride) stride = Mathf.Lerp(stride, s, Near(0.05f, dt)); rate = Mathf.Lerp(rate, r * (1f + 0.04f * taste), Near(0.04f, dt));
            ref var c = ref lib.Clips[now.Clip]; if ((!flying || landing > 0f) && !sliding) { now.Frame += dt * rate * MotionLibrary.Hz; if (c.Loop) { if (now.Frame >= c.Count) now.Frame -= c.Count; } else now.Frame = Mathf.Min(now.Frame, c.Count - 1); }
            for (int i = 0; i < N; i++) shownWas[i] = shown[i]; hipWas = hip; lib.Sample(now, sample, out hip); for (int i = 0; i < N; i++) { Fade(ref off[i], ref offSpeed[i], fade, dt); shown[i] = Rot(off[i]) * sample[i]; } Fade(ref hipOff, ref hipOffSpeed, fade, dt); hip += hipOff;
        }

        /// <summary>The recorded person is on the way down to a knee.</summary>
        bool GoingToKneel => !flying && lib.Clips[now.Clip].Kind == MotionKind.Crouch && hip.y > 0.44f && lib.HipAt(now, 0.35f) < 0.56f;

        /// <summary>Turns the hips so that the recorded direction of walking is the real one, as far as the waist allows. The legs take the rest.</summary>
        void TurnHips(float yaw, float want, float speed, MotionKind kind, float dt)
        {
            lib.Speed(now, out float spin); float rest = 0f; float low = kind == MotionKind.Prone ? -25f : -62f, high = kind == MotionKind.Prone ? 25f : 92f;
            if (speed > 0.5f && clipSpeed.magnitude > 0.4f && !flying)
            {
                float c = Mathf.Atan2(clipSpeed.x, clipSpeed.y) * Mathf.Rad2Deg, d = YawOf(rootSpeed), ideal = yaw + Mathf.Clamp(Mathf.DeltaAngle(yaw, d - c), low, high); rootYaw += Mathf.Clamp(Mathf.DeltaAngle(rootYaw, ideal) * Near(0.09f, dt), -460f * dt, 460f * dt); rest = Mathf.Clamp(Mathf.DeltaAngle(rootYaw + c, d), -55f, 55f);
            }
            else
            {
                rootYaw += spin * rate * dt; bool step = !feet[0].Locked || !feet[1].Locked; rootYaw += Mathf.DeltaAngle(rootYaw, want) * Near(step ? 0.16f : 0.8f, dt); float r = Mathf.DeltaAngle(yaw, rootYaw); if (r < low - 4f || r > high + 4f) rootYaw = yaw + Mathf.Clamp(r, low - 4f, high + 4f);
            }
            warp = Mathf.Lerp(warp, rest, Near(0.05f, dt));
        }

        void Fly(Vector3 v, bool grounded, float speed, float dt)
        {
            if (grounded) { if (flying && landing <= 0f) { landing = 0.26f; dipSpeed -= Mathf.Clamp(fallSpeed - 3f, 0f, 9f) * 0.28f; } air = 0f; } else { air += dt; fallSpeed = Mathf.Max(0f, -v.y); landing = 0f; }
            Spring(ref dip, ref dipSpeed, dt); if (!grounded && !flying && (v.y > 2f || air > 0.12f)) { flying = true; Switch(TakeOff(speed), 0.07f); }
            if (!flying) return; ref var c = ref lib.Clips[now.Clip];
            if (!grounded) { float u = Mathf.Clamp((5.7f - v.y) / 11.4f, 0f, 0.93f); now.Frame = Mathf.Max(now.Frame, Mathf.Lerp(c.MarkA, c.MarkB, u) * MotionLibrary.Hz); }
            else { landing -= dt; if (landing <= 0f) { flying = false; landing = 0f; sinceSearch = 9f; } }
        }
        static void Spring(ref float x, ref float v, float dt) { v += (-150f * x - 19f * v) * dt; x += v * dt; }

        /// <summary>A slide on the ground: one leg stretched out in front, the other one folded underneath.</summary>
        void Glide(bool grounded)
        {
            bool on = Fighter != null && Fighter.State.SlideTime > 0f && grounded && !flying; ref var c = ref lib.Clips[slideClip]; if (on && !sliding) { Switch(new MotionMoment { Clip = slideClip, Frame = c.MarkA * MotionLibrary.Hz }, 0.06f); slidFor = 0f; } else if (sliding && !on) sinceSearch = 9f; sliding = on; if (!on) return;
            slidFor += lastDt; now.Frame = Mathf.Lerp(c.MarkA, c.MarkB, 1f - Mathf.Exp(-9f * slidFor)) * MotionLibrary.Hz;
        }
        bool sliding; float slidFor; int slideClip;

        /// <summary>Picks the recorded jump whose legs are nearest to what the legs do now.</summary>
        MotionMoment TakeOff(float speed)
        {
            var here = lib.Describe(now); MotionMoment best = default; float least = float.MaxValue;
            for (int i = 0; i < lib.Clips.Length; i++)
            {
                ref var c = ref lib.Clips[i]; if (c.Kind != MotionKind.Air) continue; bool still = c.Name == "16_01"; if (still != speed < 1.2f) continue;
                for (int f = 0; f < 2; f++) { var m = new MotionMoment { Clip = i, Frame = c.MarkA * MotionLibrary.Hz, Flip = f == 1 }; var d = lib.Describe(m); float cost = math.distancesq(d.BallL, here.BallL) + math.distancesq(d.BallR, here.BallR) + 0.02f * (math.distancesq(d.SpeedL, here.SpeedL) + math.distancesq(d.SpeedR, here.SpeedR)); if (cost < least) { least = cost; best = m; } }
            }
            return best;
        }

        // ---------------------------------------------------------------- fitting the body to the player

        /// <summary>How far loading has got, and which moment of the recorded reload that is.</summary>
        void Load(float dt)
        {
            var s = Fighter != null ? Fighter.Shooter : null; loading = s != null && s.State.Phase == WeaponPhase.Reloading; reload = Mathf.MoveTowards(reload, loading ? 1f : 0f, dt * 5f); workWas = work; if (!loading) { work = 0f; return; }
            shells = s.Weapon.ShellByShell; dry = s.State.Ammo == 0; work = Mathf.Clamp01(1f - s.State.PhaseTime / (shells ? s.Weapon.ShellTime : dry ? s.Weapon.ReloadEmpty : s.Weapon.ReloadPartial)); HandWork.When(work, shells, dry, out recA, out recB, out recK);
        }
        ReloadMotion rec; bool loading, shells, dry; float work, workWas, recA, recB, recK; int reloadClip; Quaternion loadTurn; readonly Quaternion[] loadPose = new Quaternion[N];

        /// <summary>The recorded trunk, turned at the waist so that the chest goes with the gun.</summary>
        void Torso(float yaw, float pitch, float side, float speed, MotionKind kind, float dt)
        {
            var hips = Quaternion.Euler(0f, rootYaw, 0f); for (int i = 0; i <= Head; i++) q[i] = hips * shown[i]; float run = Mathf.InverseLerp(2.2f, 4.4f, speed), up = 1f - prone;
            aim = Fighter != null ? Fighter.Shooter.Aim01 : Aiming; bool busy = aim > 0.05f || sinceShot < 2.2f, fast = Fighter != null ? Fighter.Input.Has(Buttons.Sprint) && speed > 4.9f : speed > 5.3f; low = Mathf.MoveTowards(low, !busy && speed > 2.9f && kind == MotionKind.Stand ? 1f : 0f, dt * (busy ? 6.5f : 2.8f)); carry = Mathf.MoveTowards(carry, fast && !busy ? 1f : 0f, dt * (busy ? 6.5f : 3.5f));
            float chest = Mathf.DeltaAngle(rootYaw, YawOf(q[Spine3])); chestMean += Mathf.DeltaAngle(chestMean, chest) * Near(0.22f, dt); float sway = Mathf.DeltaAngle(chestMean, chest), keep = Mathf.Lerp(Mathf.Lerp(0.75f, 0.5f, run), 0.85f, carry), blade = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(42f, 26f, run), 34f, kneel), 12f, carry);
            float extra = Mathf.Clamp(Mathf.DeltaAngle(rootYaw + chestMean, yaw + blade), -70f, 70f) - sway * (1f - keep); var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right; var ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; float stoop = Mathf.Lerp(0f, 5f, run) + 13f * Mathf.InverseLerp(0.1f, 0.35f, -lift) * (1f - kneel) * up;
            for (int i = Spine1; i <= Spine3; i++)
            {
                float k = i == Spine1 ? 0.3f : i == Spine3 ? 1f : 0.65f; q[i] = Quaternion.AngleAxis(extra * k * up, q[i] * Vector3.up) * q[i];
                q[i] = Quaternion.AngleAxis((pitch * 0.42f * up + flinch.x * 0.35f) * k, right) * Quaternion.AngleAxis(stoop * k, hips * Vector3.right) * Quaternion.AngleAxis((-side * 17f * up + flinch.z * 0.3f) * k, ahead) * Quaternion.AngleAxis(flinch.y * 0.3f * k, Vector3.up) * q[i];
                // Lying down, the chest is held up on the elbows.
                if (prone > 0f) q[i] = Quaternion.Slerp(q[i], Quaternion.Euler(Mathf.Lerp(88f, 56f, k) + pitch * 0.2f, yaw, 0f), prone * Mathf.Lerp(0.2f, 0.85f, k));
            }
            // Kneeling, the trunk is held up straight. The recorded person leans on the knee.
            if (kneel > 0f) for (int i = Spine1; i <= Spine3; i++) { var u = q[i] * Vector3.up; q[i] = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(u, Vector3.Slerp(Vector3.up, ahead, 0.10f + 0.03f * i)), kneel * (0.35f + 0.17f * i)) * q[i]; }
            // A throw is recorded from the hips up. The legs go on with whatever they do.
            float t = Fighter != null ? Fighter.Shooter.ThrowTime : -1f; swing = t < 0f ? 0f : Mathf.SmoothStep(0f, 1f, t / 0.15f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.60f) / 0.33f));
            if (swing > 0f)
            {
                var m = new MotionMoment { Clip = throwClip, Flip = true, Frame = (lib.Clips[throwClip].MarkA + (t - Shooter.ThrowRelease) * (t < Shooter.ThrowRelease ? 1.25f : 1f)) * MotionLibrary.Hz }; lib.Sample(m, thrown, out _); throwTurn = Quaternion.AngleAxis(pitch * 0.45f, right) * Quaternion.Euler(0f, yaw + lib.Face(m), 0f);
                for (int i = Spine1; i <= Spine3; i++) q[i] = Quaternion.Slerp(q[i], throwTurn * thrown[i], swing * up * 0.9f);
            }
            // So is loading. For single shells the gun stays up while the hand goes back and forth.
            float load = Mathf.SmoothStep(0f, 1f, reload) * up;
            if (load > 0f)
            {
                var m = new MotionMoment { Clip = reloadClip, Frame = (shells ? HandWork.Fetch : recA) * MotionLibrary.Hz }; lib.Sample(m, loadPose, out _); loadTurn = Quaternion.AngleAxis(pitch * 0.35f, right) * Quaternion.Euler(0f, yaw + rec.Face + lib.Face(m), 0f);
                if (recK > 0f && !shells) { m.Frame = recB * MotionLibrary.Hz; lib.Sample(m, other, out _); for (int i = 0; i <= HandR; i++) loadPose[i] = Quaternion.Slerp(loadPose[i], other[i], recK); }
                for (int i = Spine1; i <= Spine3; i++) q[i] = Quaternion.Slerp(q[i], loadTurn * loadPose[i], load * Mathf.Lerp(0.92f, 0.7f, run));
            }
            Sway(ref struck, ref struckSpeed, dt); Sway(ref struckHead, ref struckHeadSpeed, dt); if (struck.sqrMagnitude > 1e-7f) for (int i = Pelvis; i <= Spine3; i++) q[i] = Rot(struck * (i == Pelvis ? 0.12f : i == Spine1 ? 0.3f : i == Spine3 ? 1f : 0.65f)) * q[i];
            // The head looks where the player looks, cheek towards the stock.
            var gaze = Quaternion.Euler(pitch, yaw, 0f); q[Neck] = Quaternion.Slerp(q[Spine3], gaze, Mathf.Lerp(0.5f, 0.62f, prone)); q[Head] = gaze * Quaternion.Euler(flinch.x * 0.4f + 3f + 4f * aim, 0f, -side * 6f - Mathf.Lerp(2f, 9f, aim)); if (load > 0f) { q[Neck] = Quaternion.Slerp(q[Neck], loadTurn * loadPose[Neck], load * 0.9f); q[Head] = Quaternion.Slerp(q[Head], loadTurn * loadPose[Head], load * 0.9f); } q[Head] = Rot(struckHead - struck * 0.3f) * q[Head];
        }

        /// <summary>Brings the head to the height and the place of the player's eye. The hips give way, and the knees bend.</summary>
        void Heights(Vector3 at, float yaw, float height, float side, MotionKind kind, bool grounded, float dt)
        {
            p[Pelvis] = default; for (int i = Spine1; i <= UpperR; i++) { if (i is LowerL or HandL) continue; int a = MotionLibrary.Parent[i]; if (i is ClavL or ClavR) q[i] = q[Spine3]; p[i] = p[a] + q[a] * (body[i].At - body[a].At); }
            float want = height - 0.245f - (hip.y + p[Head].y), top = Mathf.Lerp(0.025f, 0.55f, Mathf.InverseLerp(0.86f, 0.62f, hip.y)), bottom = kind == MotionKind.Stand ? -0.10f : kind == MotionKind.Crouch ? Mathf.Lerp(-0.46f, -0.05f, kneel * Mathf.InverseLerp(0.6f, 0.45f, hip.y)) : -0.9f; if (GoingToKneel) bottom = Mathf.Max(bottom, -0.11f); bool sky = flying && !grounded; if (sky) { top = 0.4f; bottom = -1.6f; }
            // Nothing may sink into the floor while lying.
            if (prone > 0f) { float need = 0.13f - Mathf.Min(hip.y, hip.y + p[Spine3].y - 0.02f); want = Mathf.Max(want * (1f - prone), need); top = Mathf.Max(top, need); }
            if (kind != MotionKind.Prone) bottom = Mathf.Max(bottom, (sliding ? 0.25f : kind == MotionKind.Crouch ? 0.37f : 0.5f) - hip.y); want = Mathf.Clamp(want, Mathf.Min(bottom, top), top); float e = lift - want; Fade(ref e, ref liftSpeed, sky ? 0.05f : kind != kindSeen || Mathf.Abs(e) > 0.12f ? 0.09f : 0.34f, dt); lift = want + e; kindSeen = kind;
            // The head belongs above the simulated position, not beside it: that is where bullets are checked.
            var head = Quaternion.Euler(0f, rootYaw, 0f) * new Vector3(hip.x, 0f, hip.z) + Flat(p[Head]); var place = Quaternion.Euler(0f, yaw, 0f) * new Vector3(side * 0.30f, 0f, 0.03f) - head; place = Vector3.ClampMagnitude(Flat(place), Mathf.Lerp(0.17f, 0.85f, prone)); shift = Vector3.Lerp(shift, place, Near(Mathf.Lerp(0.22f, 0.12f, prone), dt));
        }
        MotionKind kindSeen; int throwClip; float swing; Quaternion throwTurn; readonly Quaternion[] thrown = new Quaternion[N];
        /// <summary>Supplies the grenade that is seen in the hand before it is thrown.</summary>
        public System.Func<Throwable, Transform> Grenades; Transform grenade; Throwable grenadeKind;

        void Legs(Vector3 at, float speed, float dt)
        {
            var hips = Quaternion.Euler(0f, rootYaw, 0f); var ground = root + shift; bool sky = flying && landing <= 0f, idle = speed < 0.3f && clipSpeed.magnitude < 0.4f && !sky; var way = clipSpeed.sqrMagnitude > 0.05f ? clipSpeed.normalized : Vector2.up; q[Pelvis] = Quaternion.AngleAxis(warp * 0.35f, Vector3.up) * q[Pelvis];
            // On the knees the recorded feet hardly move. A foot that is held somewhere else would lift the knee off the ground.
            bool low = hip.y < 0.62f;
            for (int i = 0; i < 2; i++)
            {
                var f = feet[i]; int T = f.Thigh; Quaternion th = shown[T], ca = shown[T + 1], fo = shown[T + 2]; var ball = hip + shown[Pelvis] * (body[T].At - body[Pelvis].At) + th * (body[T + 1].At - body[T].At) + ca * (body[T + 2].At - body[T + 1].At) + fo * (body[T + 3].At - body[T + 2].At);
                // Steps get longer or shorter along the way of walking, and turn with it.
                var s = new Vector2(ball.x, ball.z); s += way * (Vector2.Dot(s, way) * (stride - 1f)); var to = ground + hips * (Quaternion.AngleAxis(warp, Vector3.up) * new Vector3(s.x, 0f, s.y)); float level = Ground(to, at.y, out var normal); f.Level = Mathf.Lerp(f.Level, level, Near(0.045f, dt)); to.y = sky ? Mathf.Max(level + body[T + 3].At.y, root.y + ball.y + lift) : f.Level + Mathf.Max(ball.y, body[T + 3].At.y);
                var turn = Quaternion.AngleAxis(warp * 0.6f, Vector3.up) * hips * fo; float yaw = YawOf(turn); bool down = !sky && !sliding && prone < 0.5f && !low && lib.Down(now, i == 0), stands = feet[1 - i].Locked;
                if (f.Hop < 1f) { f.Hop = Mathf.Min(1f, f.Hop + dt / 0.30f); float k = 1f - Mathf.SmoothStep(0f, 1f, f.Hop); f.Gap = f.HopGap * k + Vector3.up * (Mathf.Sin(f.Hop * Mathf.PI) * 0.05f); f.YawGap = f.HopYaw * k; if (!idle) f.Hop = 1f; }
                else if (f.Locked)
                {
                    var miss = Flat(f.Lock - to); float far = miss.magnitude, twist = Mathf.DeltaAngle(yaw, f.LockYaw); bool off = far > (idle ? 0.12f : 0.32f) || Mathf.Abs(twist) > (idle ? 26f : 45f) || Mathf.Abs(f.Lock.y - level) > 0.30f || !idle && Flat(f.Lock - ground - hips * new Vector3(hip.x, 0f, hip.z)).magnitude > Mathf.Lerp(0.70f, 0.50f, Mathf.InverseLerp(0.7f, 0.95f, hip.y + lift));
                    if (!down || off && (stands || !idle) || far > 0.6f) { f.Locked = false; f.Gap = f.Lock - to; f.YawGap = twist; if (down && idle && stands) { f.Hop = 0f; f.HopGap = Flat(f.Gap); f.HopYaw = twist; } }
                }
                else { float k = 1f - Near(0.055f, dt); f.Gap *= k; f.YawGap *= k; if (down) { f.Locked = true; f.Lock = first ? to : f.At; f.Lock.y = Ground(f.Lock, at.y, out f.Normal) + body[T + 3].At.y; f.LockYaw = first ? yaw : f.Yaw; f.Level = f.Lock.y - body[T + 3].At.y; } }
                f.At = f.Locked ? f.Lock : to + f.Gap; f.Yaw = f.Locked ? f.LockYaw : yaw + f.YawGap; turn = Quaternion.AngleAxis(Mathf.DeltaAngle(yaw, f.Yaw), Vector3.up) * turn; if (!f.Locked) f.Normal = Vector3.Slerp(f.Normal, Vector3.up, Near(0.05f, dt)); f.Turn = Quaternion.FromToRotation(Vector3.up, f.Normal) * turn;
            }
            first = false;
            // The hips sink as far as the legs need to reach both planted feet.
            var centre = ground + hips * new Vector3(hip.x, 0f, hip.z) + Vector3.up * (hip.y + lift + dip); float sink = 0f;
            foreach (var f in feet)
            {
                if (sky || prone > 0.5f) break; int T = f.Thigh; float reach = (Vector3.Distance(body[T].At, body[T + 1].At) + Vector3.Distance(body[T + 1].At, body[T + 2].At)) * (f.Locked ? 0.988f : 1.04f); var ankle = f.At - f.Turn * (body[T + 3].At - body[T + 2].At); var joint = centre + q[Pelvis] * (body[T].At - body[Pelvis].At); float flat = Mathf.Min(Flat(ankle - joint).magnitude, reach * 0.55f); sink = Mathf.Max(sink, joint.y - (ankle.y + Mathf.Sqrt(reach * reach - flat * flat)));
            }
            drop = sink > drop ? Mathf.Lerp(drop, sink, Near(0.035f, dt)) : Mathf.Lerp(drop, sink, Near(0.10f, dt)); centre.y -= drop; p[Pelvis] = centre; for (int i = Spine1; i <= UpperR; i++) if (i is not (LowerL or HandL)) p[i] += centre;
            foreach (var f in feet)
            {
                int T = f.Thigh; p[T] = centre + q[Pelvis] * (body[T].At - body[Pelvis].At); var sole = body[T + 3].At - body[T + 2].At; var ankle = f.At - f.Turn * sole; float full = (Vector3.Distance(body[T].At, body[T + 1].At) + Vector3.Distance(body[T + 1].At, body[T + 2].At)) * 0.998f; var d = ankle - p[T];
                // A leg that is too short lifts its heel and keeps the ball of the foot where it is.
                if (d.sqrMagnitude > full * full) { f.Turn = Quaternion.FromToRotation(f.Turn * sole, f.At - (p[T] + d.normalized * full)) * f.Turn; ankle = f.At - f.Turn * sole; }
                var knee = Quaternion.AngleAxis(warp * 0.6f, Vector3.up) * hips * shown[T] * Vector3.forward; Limb(T, T + 1, T + 2, ankle, knee, Vector3.forward, f.Level + 0.065f, hips * (T == ThighL ? Vector3.left : Vector3.right)); q[T + 2] = f.Turn; q[T + 3] = Quaternion.AngleAxis(Mathf.DeltaAngle(YawOf(hips * shown[T + 2]), YawOf(f.Turn)), Vector3.up) * hips * shown[T + 3];
            }
        }
        bool first = true;

        static float Ground(Vector3 at, float level, out Vector3 normal)
        {
            if (Physics.Raycast(new Vector3(at.x, level + 0.55f, at.z), Vector3.down, out var h, 1.2f, 1, QueryTriggerInteraction.Ignore)) { normal = h.normal.y > 0.7f ? h.normal : Vector3.up; return h.point.y; }
            normal = Vector3.up; return level;
        }

        /// <summary>Two-bone reach. The middle joint bends towards the pole.</summary>
        void Limb(int a, int b, int c, Vector3 goal, Vector3 pole, Vector3 restPole, float least = -1e9f, Vector3 away = default)
        {
            Vector3 A = body[a].At, B = body[b].At, C = body[c].At; float l1 = Vector3.Distance(A, B), l2 = Vector3.Distance(B, C); var start = p[a]; var to = goal - start; float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.999f); var dir = to.normalized;
            float cos = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f), sin = Mathf.Sqrt(1f - cos * cos); var side = Vector3.ProjectOnPlane(pole, dir).normalized; var mid = start + dir * (cos * l1) + side * (sin * l1); var end = start + dir * d;
            if (mid.y < least)
            {   // A knee or an elbow swings around the line between its ends until it is above the floor.
                var up = Vector3.ProjectOnPlane(Vector3.up, dir); float rise = up.magnitude, r = sin * l1 * rise; if (r > 1e-3f) { up /= rise; float k = Mathf.Clamp((least - start.y - dir.y * cos * l1) / r, -1f, 1f); var across = Vector3.Cross(dir, up); side = up * k + across * (Mathf.Sqrt(1f - k * k) * (Vector3.Dot(side + away * 0.7f, across) < 0f ? -1f : 1f)); mid = start + dir * (cos * l1) + side * (sin * l1); }
            }
            q[a] = Between(B - A, restPole, mid - start, side); q[b] = Between(C - B, restPole, end - mid, side); p[b] = mid; p[c] = end;
        }
        static Quaternion Between(Vector3 fromDir, Vector3 fromPole, Vector3 toDir, Vector3 toPole) => Quaternion.LookRotation(toDir, toPole) * Quaternion.Inverse(Quaternion.LookRotation(fromDir, fromPole));

        void Arms(float yaw, float pitch, float speed, MotionKind kind, float dt)
        {
            var shooter = Fighter != null ? Fighter.Shooter : null; if (next != null && (shooter == null || shooter.Swap01 < 0.62f)) Take(next, nextHold);
            var chest = q[Spine3]; var gaze = Quaternion.Euler(pitch, yaw, 0f); var shoulder = p[Spine3] + chest * (body[UpperR].At - body[Spine3].At); float l = Mathf.SmoothStep(0f, 1f, low), c = Mathf.SmoothStep(0f, 1f, carry), kick = Mathf.Exp(-sinceShot * 16f) * Mathf.Clamp01(sinceShot * 60f), facing = YawOf(chest);
            float r = Mathf.SmoothStep(0f, 1f, reload), flat = prone * r; if (loading && shells && workWas < 0.86f && work >= 0.86f) { joltSpeed += new Vector3(-35f, 0f, 15f); pushSpeed += new Vector3(0f, 0.25f, 0.2f); }
            // Loading is recorded: the gun, both arms and the fingers. The left hand is moved a little so that it really touches this gun.
            ReloadMotion.Moment m = default; Vector3 hipAt = default; HandWork.Touch touch = default; var level = Quaternion.Euler(0f, yaw, 0f);
            if (r > 0f)
            {
                touch = new HandWork.Touch { Hold = Hold.Left, Magazine = shells ? new Vector3(-0.004f, -0.030f, 0.055f) : parts != null ? parts.MagazineEnd : new Vector3(0f, -0.10f, 0f), Bolt = parts?.Rig != null ? parts.Rig.Charge : new Vector3(-0.03f, 0.03f, -0.02f), Palm = new Vector3(0f, 0.032f, 0.085f), Tips = new Vector3(0f, 0.03f, 0.10f), Shells = shells };
                m = HandWork.At(rec, recA, touch); if (recK > 0f && !shells) m = ReloadMotion.Moment.Lerp(m, HandWork.At(rec, recB, touch), recK); if (shells) { var up = rec.At(HandWork.Fetch); m.Gun = up.Gun; m.At = up.At; m.Elbow = up.Elbow; }
                hipAt = p[Head] + level * Quaternion.Euler(pitch * 0.3f, 0f, 0f) * (m.At + m.Gun * (ReloadMotion.Grip - Hold.Right));
            }
            Spring(ref jolt, ref joltSpeed, dt); Spring(ref push, ref pushSpeed, dt); float gone = shooter == null ? 0f : next != null ? Mathf.SmoothStep(0f, 1f, (1f - shooter.Swap01) / 0.38f) : Mathf.SmoothStep(0f, 1f, shooter.Swap01 / 0.62f);
            // At the ready the stock sits in the shoulder and points where the player aims. On the run it is lowered, in a sprint it is held across the chest.
            var turn = gaze * Quaternion.Euler(-kick * 4f, 0f, 0f); turn = Quaternion.Slerp(turn, Quaternion.Euler(36f, facing - Mathf.Lerp(26f, 12f, c) - 20f, 8f), l); turn = Quaternion.Slerp(turn, Quaternion.Euler(0f, facing, 0f) * Quaternion.Euler(20f, -62f, 14f), c); if (r > 0f) turn = Quaternion.Slerp(turn, Quaternion.Slerp(Quaternion.Euler(pitch * 0.4f, yaw, 0f) * m.Gun, Quaternion.Euler(pitch * 0.4f - 17f, yaw - 13f, -30f), prone * 0.8f), r); turn = Quaternion.Slerp(turn, Quaternion.Euler(64f, facing - 30f, 6f), gone); turn = Quaternion.Slerp(turn, Quaternion.Euler(40f, yaw - 28f, 14f), swing) * Quaternion.Euler(jolt);
            var cheek = p[Head] + gaze * new Vector3(0.072f, -0.088f, 0.055f); var pocket = shoulder + chest * new Vector3(-0.055f, -0.035f, 0.10f); var butt = Vector3.Lerp(pocket, cheek, Mathf.Lerp(0.45f, 0.8f, aim)); butt = Vector3.Lerp(butt, shoulder + chest * new Vector3(-0.05f, -0.10f, 0.11f), l); butt = Vector3.Lerp(butt, shoulder + chest * new Vector3(-0.05f, -0.21f, 0.15f), c); butt = Vector3.Lerp(butt, shoulder + chest * new Vector3(-0.03f, -0.13f, 0.09f), flat); butt = Vector3.Lerp(butt, shoulder + chest * new Vector3(0.02f, -0.30f, 0.08f), gone); butt = Vector3.Lerp(butt, shoulder + chest * new Vector3(-0.02f, -0.20f, 0.10f), swing) - turn * Vector3.forward * (kick * 0.03f) + turn * push;
            var origin = butt - turn * Hold.Butt; if (r > 0f) origin = Vector3.Lerp(origin, hipAt + turn * push, r * (1f - prone)); q[ClavR] = Quaternion.Slerp(chest * Quaternion.Euler(0f, -9f, 5f), r > 0f ? loadTurn * loadPose[ClavR] : chest, r * (1f - prone)); q[ClavL] = Quaternion.Slerp(chest * Quaternion.Euler(0f, 15f, -4f), throwTurn * thrown[ClavL], swing); if (r > 0f) q[ClavL] = Quaternion.Slerp(q[ClavL], loadTurn * loadPose[ClavL], r * (1f - prone)); p[UpperR] = p[ClavR] + q[ClavR] * (body[UpperR].At - body[ClavR].At); p[UpperL] = p[ClavL] + q[ClavL] * (body[UpperL].At - body[ClavL].At);
            // The gun comes closer until the hands can hold it.
            for (int i = 0; i < 2; i++) { origin += Short(UpperR, LowerR, HandR, origin + turn * Hold.Right); if (r < 0.5f && swing < 0.3f) origin += Short(UpperL, LowerL, HandL, origin + turn * Hold.Left); }
            if (Gun != null) Gun.SetPositionAndRotation(origin, turn);

            // The way of the left hand is smoothed in the space of the gun, so it never lags behind the gun itself.
            Vector3 at = Hold.Left; var aimed = Quaternion.LookRotation(Hold.LeftFingers, palmHold);
            if (r > 0f) { float held = shells ? 1f - r : loading ? recK > 0f ? recK * Held(recB) : Held(recA) : 1f - r; at = shells || !loading ? Vector3.Lerp(at, m.Wrist, r) : m.Wrist; aimed = Quaternion.Slerp(m.Hand, aimed, held); }
            float near = handKnown ? Near(loading ? 0.007f : 0.018f, dt) : 1f; handKnown = true; midAt = Vector3.Lerp(midAt, at, near); midTurn = Quaternion.Slerp(midTurn, aimed, near); handAt = Vector3.Lerp(handAt, midAt, near); handTurn = Quaternion.Slerp(handTurn, midTurn, near);
            float pump = 0f, reach = 0f, back = 0f; var right = Hold.Right; var rig = parts?.Rig;
            if (rig != null)
            {
                if (rig.Action == GunAction.Pump) { float t = (sinceShot - 0.16f) / 0.42f; pump = t is > 0f and < 1f ? Mathf.Sin(Mathf.SmoothStep(0f, 1f, t) * Mathf.PI) * rig.Travel * (1f - r) : 0f; back = pump * 0.8f; }
                else if (rig.Action == GunAction.Bolt) { float t = (sinceShot - 0.28f) / 0.95f; if (t is > 0f and < 1f) { reach = Mathf.SmoothStep(0f, 1f, t / 0.18f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.82f) / 0.18f)); back = Mathf.SmoothStep(0f, 1f, (t - 0.18f) / 0.28f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.52f) / 0.30f)) * rig.Travel; } right = Vector3.Lerp(right, parts.Knob + new Vector3(0.045f, 0.015f, -0.085f), reach) + Vector3.back * back; }
                else { back = Mathf.Clamp01(1f - Mathf.Abs(sinceShot - 0.022f) / 0.026f) * rig.Travel; if (rig.Action == GunAction.Slide && shooter != null && shooter.State.Ammo == 0 && work < HandWork.RackEnd) back = rig.Travel; }
                float rack = loading && dry && !shells ? recA < HandWork.Racked ? HandWork.Pulled(recA) : 1f - Mathf.Clamp01((recA - HandWork.Racked) * 25f) : 0f;
                if (Gun != null)
                {
                    parts.Move(parts.Pump, Vector3.back * pump); parts.Move(parts.Charging, Vector3.back * (0.05f * rack)); parts.Move(parts.Bolt, Vector3.back * Mathf.Max(back, rig.Action == GunAction.Slide ? 0f : rack * 0.05f), Quaternion.AngleAxis(48f * reach, Vector3.forward), new Vector3(0f, rig.Muzzle.y, 0f));
                    // A magazine that has left the gun is in the hand.
                    float held = loading && !shells ? Mathf.InverseLerp(HandWork.Pull, HandWork.Pull + 0.05f, recA) * (1f - Mathf.InverseLerp(HandWork.Seat - 0.03f, HandWork.Seat + 0.01f, recA)) : 0f;
                    // At the hip the empty one is put away and a full one is taken, which then sits in the hand the way it will go in.
                    if (held > 0f) { var home = HandWork.At(rec, recA < HandWork.Fetch ? HandWork.Pull : HandWork.Seat, touch); parts.Move(parts.Magazine, (handAt - home.Wrist) * held, Quaternion.Slerp(Quaternion.identity, handTurn * Quaternion.Inverse(home.Hand), held), home.Wrist); } else parts.Move(parts.Magazine, Vector3.zero);
                }
            }
            var pole = gaze * new Vector3(0.8f, -1f, -0.4f); if (r > 0f) pole = Vector3.Slerp(pole.normalized, (level * m.Elbow).normalized, r * (1f - prone));
            Hand(UpperR, LowerR, HandR, origin + turn * right, turn * Quaternion.LookRotation(new Vector3(-0.10f, -0.42f, 0.90f), new Vector3(-0.96f, 0f, -0.1f)), pole, false);
            var wrist = origin + turn * (handAt + Vector3.back * pump); var bend = gaze * new Vector3(-0.4f, -1f, -0.1f); var hold = turn * handTurn; float close = 1f; if (r > 0f) { wrist.y = Mathf.Max(wrist.y, root.y + 0.06f); bend = Vector3.Slerp(bend.normalized, (wrist + turn * m.Fore * Vector3.Distance(body[LowerL].At, body[HandL].At) - 0.5f * (p[UpperL] + wrist)).normalized, r); }
            if (swing > 0f)
            {
                Vector3 elbow = p[UpperL] + throwTurn * thrown[UpperL] * (body[LowerL].At - body[UpperL].At), end = elbow + throwTurn * thrown[LowerL] * (body[HandL].At - body[LowerL].At); wrist = Vector3.Lerp(wrist, end, swing); bend = Vector3.Slerp(bend.normalized, Vector3.ProjectOnPlane(elbow - p[UpperL], end - p[UpperL]).normalized, swing); hold = Quaternion.Slerp(hold, throwTurn * thrown[HandL] * Quaternion.LookRotation(bones["middle_01_l"].At - body[HandL].At, PalmOf(true)), swing); float t = shooter.ThrowTime; close = t < Shooter.ThrowRelease - 0.03f ? 1.05f : Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(0.6f, 0.9f, t));
            }
            Hand(UpperL, LowerL, HandL, wrist, hold, bend, true);
            if (r > 0f) for (int i = 0; i < flex.Length; i++) { float d = rec.Bend(recA, i); if (recK > 0f && !shells) d = Mathf.Lerp(d, rec.Bend(recB, i), recK); flex[i] = (d - rec.Bend(HandWork.Begin, i)) * r; } else if (flexed) System.Array.Clear(flex, 0, flex.Length); Fingers(Mathf.Lerp(closed, close, Near(0.025f, dt)), 1f, r > 0f || flexed); flexed = r > 0f;
            bool holds = swing > 0.3f && shooter.ThrowTime < Shooter.ThrowRelease; if (holds && Grenades != null && (grenade == null || grenadeKind != shooter.ThrowKind)) { if (grenade != null) grenade.gameObject.SetActive(false); grenadeKind = shooter.ThrowKind; grenade = Grenades(grenadeKind); }
            if (grenade != null) { if (grenade.gameObject.activeSelf != holds) grenade.gameObject.SetActive(holds); if (holds) { var look = Quaternion.LookRotation(q[HandL] * (bones["middle_01_l"].At - body[HandL].At), q[HandL] * PalmOf(true)); grenade.SetPositionAndRotation(p[HandL] + look * new Vector3(0f, 0.042f, 0.085f), look * Quaternion.Euler(0f, 0f, 90f)); } }
        }
        static readonly Vector3 palmHold = new(0.35f, 0.9f, -0.35f); bool flexed; Vector3 jolt, joltSpeed, push, pushSpeed, midAt, handAt; Quaternion midTurn, handTurn; bool handKnown; GunParts parts; readonly Dictionary<Transform, GunParts> known = new(); Transform next; Grip nextHold;
        /// <summary>A body that was hit takes about a third of a second to catch itself.</summary>
        static void Sway(ref Vector3 x, ref Vector3 v, float dt) { v += (-90f * x - 12f * v) * dt; x += v * dt; }
        static void Spring(ref Vector3 x, ref Vector3 v, float dt) { v += (-210f * x - 21f * v) * dt; x += v * dt; }

        /// <summary>How much the hand holds the gun the way it is held for shooting, at the start and at the end of loading.</summary>
        static float Held(float t) => t < 1f ? 1f - Mathf.SmoothStep(0f, 1f, (t - HandWork.Begin) / 0.30f) : Mathf.SmoothStep(0f, 1f, (t - HandWork.End + 0.35f) / 0.35f);

        Vector3 Short(int a, int b, int c, Vector3 goal) { float full = (Vector3.Distance(body[a].At, body[b].At) + Vector3.Distance(body[b].At, body[c].At)) * 0.985f; var d = goal - p[a]; float m = d.magnitude; return m > full ? d * (full / m - 1f) : default; }

        /// <summary>Puts a wrist somewhere. The turn looks along the fingers, with the palm upwards.</summary>
        void Hand(int upper, int lower, int hand, Vector3 wrist, Quaternion look, Vector3 pole, bool left)
        {
            // Elbows bend outwards and down from the rest pose, whose forearms bend forwards.
            Limb(upper, lower, hand, wrist, pole, Vector3.back, root.y + 0.045f, q[Spine3] * (left ? Vector3.left : Vector3.right)); string s = left ? "_l" : "_r"; var along = bones["middle_01" + s].At - body[hand].At; q[hand] = look * Quaternion.Inverse(Quaternion.LookRotation(along, PalmOf(left)));
        }

        // ---------------------------------------------------------------- being hit

        Vector3 struck, struckSpeed, struckHead, struckHeadSpeed;
        /// <summary>A bullet pushes the part it meets. The body gives way around the hips, the head around the neck, and a hit leg buckles.</summary>
        void Struck(in HitInfo hit, float damage)
        {
            float power = Mathf.Clamp(damage, 10f, 70f) / 30f; var way = hit.Direction.normalized; var lever = hit.Point - p[Pelvis]; if (lever.sqrMagnitude > 1.4f) lever = Vector3.up * 0.45f; struckSpeed += Vector3.ClampMagnitude(Vector3.Cross(lever, way), 0.6f) * (power * (hit.Zone == HitZone.Head ? 12f : 25f));
            var gun = Gun != null ? Quaternion.Inverse(Gun.rotation) * way : default; pushSpeed += gun * (0.35f * power);
            if (hit.Zone == HitZone.Head) struckHeadSpeed += Vector3.ClampMagnitude(Vector3.Cross(hit.Point - p[Neck], way), 0.2f) * (power * 60f);
            else if (hit.Zone == HitZone.Leg) dipSpeed -= 1.7f * power;
            else if (hit.Zone == HitZone.Arm) { pushSpeed += gun * (0.8f * power); joltSpeed += new Vector3(-35f, Random.Range(-50f, 50f), Random.Range(-45f, 45f)) * power; }
        }

        // ---------------------------------------------------------------- dying

        public const int RagdollLayer = Ragdoll.Layer;
        enum Going { Loose, Back, Knees, Dying }
        /// <summary>The loose body, for tests and tools.</summary>
        public Ragdoll Doll => doll; Ragdoll doll; Going going; float fallFor, fallTurn, tone, toneFor; float haste = 1f, raise; static readonly (int bone, float radius)[] thick = { (Pelvis, 0.12f), (Spine3, 0.13f), (LowerL, 0.05f), (LowerR, 0.05f), (HandL, 0.035f), (HandR, 0.035f), (ThighL + 1, 0.075f), (ThighR + 1, 0.075f), (ThighL + 2, 0.055f), (ThighR + 2, 0.055f), (Head, 0.10f) }; Vector3 drift, fallWay, gunWas; Quaternion gunTurnWas, gunInHand; Vector3 gunAtHand; Transform dropped; readonly Quaternion[] held = new Quaternion[N], posture = new Quaternion[N]; readonly Vector3[] home = new Vector3[N]; bool blown, inHead; int backClip, kneesClip, dyingClip; float kneesFrom;

        /// <summary>One frame of somebody who has died.</summary>
        public void Dead(float dt)
        {
            Init(); if (dt <= 0f) return; if (!limp) Die(); fallFor += dt; Fingers(Mathf.MoveTowards(closed, 0.35f, dt * 2.5f), Mathf.MoveTowards(closedRight, 0.4f, dt * 2.5f)); if (!doll.Loose) Sink(dt); if (!doll.Loose) return; Slacken(dt); doll.Follow(posture, toneFor, tone, dt);
        }

        /// <summary>Decides how this body goes down: thrown on its back, down on its knees, or like a cut string.</summary>
        void Die()
        {
            limp = true; fallFor = raise = 0f; System.Array.Clear(flex, 0, flex.Length); reload = 0f; var hit = Fighter.LastHit; var s = Fighter.State; fallWay = Flat(hit.Direction); fallWay = fallWay.sqrMagnitude > 1e-4f ? fallWay.normalized : -(Quaternion.Euler(0f, s.Yaw, 0f) * Vector3.forward); blown = hit.Weapon != null && hit.Weapon.Id == "frag"; inHead = hit.Zone == HitZone.Head && !blown; float speed = Flat(s.Velocity).magnitude, front = Vector3.Dot(fallWay, Quaternion.Euler(0f, s.Yaw, 0f) * Vector3.forward);
            if (grenade != null) grenade.gameObject.SetActive(false); if (next != null) Take(next, nextHold); if (parts != null && Gun != null) parts.Move(parts.Magazine, Vector3.zero); swing = 0f; bool tall = s.Stance == Stance.Stand && s.Grounded && !flying && !sliding && prone < 0.05f && hip.y + lift > 0.72f && speed < 2.6f;
            float dice = Random.value; var ahead = Quaternion.Euler(0f, rootYaw, 0f) * Vector3.forward;
            going = blown || !tall ? Going.Loose : front < -0.35f && dice < 0.28f && !Blocked(fallWay) ? Going.Back : (!inHead || dice < 0.6f) && Free(ahead) ? Going.Dying : Random.value < (inHead ? 0.3f : 0.5f) ? Going.Knees : Going.Loose; haste = Random.Range(1.02f, 1.25f);
            tone = going is Going.Back or Going.Dying ? 0.6f : going == Going.Knees ? 0.8f : 1f; toneFor = blown ? 0.22f : inHead ? 0.22f : s.Stance == Stance.Prone ? 0.3f : going == Going.Back ? 0.5f : 0.6f; if (Gun != null) { gunInHand = Quaternion.Inverse(q[HandR]) * Gun.rotation; gunAtHand = Quaternion.Inverse(q[HandR]) * (Gun.position - body[HandR].T.position); Gun.GetPositionAndRotation(out gunWas, out gunTurnWas); }
            for (int i = 0; i < N; i++) { held[i] = Quaternion.Inverse(q[Spine3]) * q[i]; posture[i] = q[i]; } if (going == Going.Loose) { Loosen(); return; }

            // The recorded fall takes over from the pose the body is in.
            now = going == Going.Back ? new MotionMoment { Clip = backClip, Frame = (lib.Clips[backClip].MarkA + 0.06f) * MotionLibrary.Hz, Flip = Random.value < 0.5f } : going == Going.Dying ? new MotionMoment { Clip = dyingClip, Frame = lib.Clips[dyingClip].MarkA * MotionLibrary.Hz, Flip = Random.value < 0.5f } : new MotionMoment { Clip = kneesClip, Frame = kneesFrom, Flip = lib.Clips[kneesClip].OnlyFlip }; lib.Sample(now, sample, out hip); var back = Quaternion.Inverse(Quaternion.Euler(0f, rootYaw, 0f));
            for (int i = 0; i < N; i++) { off[i] = Vec(back * q[i] * Quaternion.Inverse(sample[i])); offSpeed[i] = default; } hipOff = back * (p[Pelvis] - root) - hip; hipOffSpeed = default; drift = rootSpeed; fallTurn = going == Going.Back ? Mathf.Clamp(Mathf.DeltaAngle(rootYaw, YawOf(-fallWay)), -65f, 65f) : 0f;
        }
        /// <summary>Is there level ground and no wall where a body would fall forward?</summary>
        bool Free(Vector3 way)
        {
            foreach (float h in new[] { 0.35f, 0.95f }) if (Physics.SphereCast(root + Vector3.up * h, 0.2f, way, out _, 1.9f, 1, QueryTriggerInteraction.Ignore)) return false;
            for (int i = 1; i <= 3; i++) if (!Physics.Raycast(root + way * (0.65f * i) + Vector3.up * 0.5f, Vector3.down, out var hit, 0.7f, 1, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.point.y - root.y) > 0.12f) return false; return true;
        }
        bool Blocked(Vector3 way) => Physics.SphereCast(root + Vector3.up * 1.15f, 0.18f, way, out _, 1.05f, 1, QueryTriggerInteraction.Ignore) || Physics.SphereCast(root + Vector3.up * 0.45f, 0.16f, way, out _, 0.8f, 1, QueryTriggerInteraction.Ignore);

        /// <summary>Plays the recorded beginning of a fall. Physics takes over as soon as the body meets something.</summary>
        void Sink(float dt)
        {
            doll.Remember(dt); if (Gun != null && dropped == null) Gun.GetPositionAndRotation(out gunWas, out gunTurnWas); ref var c = ref lib.Clips[now.Clip]; bool dying = going == Going.Dying; float pace = going == Going.Knees ? 1.7f : dying ? haste : 1f; now.Frame = Mathf.Min(now.Frame + dt * pace * MotionLibrary.Hz, c.Count - 1); lib.Sample(now, sample, out hip); Fade(ref hipOff, ref hipOffSpeed, 0.10f, dt); hip += hipOff;
            var v = lib.Speed(now, out float spin); float turn = fallTurn * Near(0.11f, dt); fallTurn -= turn; rootYaw += spin * pace * dt + turn; var hips = Quaternion.Euler(0f, rootYaw, 0f); drift *= Mathf.Exp(-3f * dt); root += (hips * new Vector3(v.x, 0f, v.y) * pace + drift) * dt; root.y = Mathf.Lerp(root.y, Ground(root, Fighter.State.Position.y, out _), Near(0.05f, dt)); Sway(ref struck, ref struckSpeed, dt); Sway(ref struckHead, ref struckHeadSpeed, dt);
            float free = going == Going.Back ? Mathf.SmoothStep(0f, 1f, (fallFor - 0.04f) / 0.32f) : dying ? Mathf.SmoothStep(0f, 1f, (fallFor - 0.02f) / 0.25f) : 0f, sag = going == Going.Knees ? Mathf.SmoothStep(0f, 1f, fallFor / 0.35f) : 0f;
            for (int i = 0; i < N; i++) { Fade(ref off[i], ref offSpeed[i], i >= ThighL ? 0.06f : 0.10f, dt); shown[i] = Rot(off[i]) * sample[i]; }
            for (int i = ClavL; i <= HandR; i++) shown[i] = Quaternion.Slerp(shown[Spine3] * held[i], shown[i], free); for (int i = 0; i < N; i++) q[i] = hips * shown[i];
            for (int i = Spine1; i <= HandR; i++) { float k = i == Spine1 ? 0.3f : i == Spine1 + 1 ? 0.65f : 1f; q[i] = Rot(struck * k) * Quaternion.AngleAxis(sag * 16f * k + (i == Head ? sag * 24f : 0f), hips * Vector3.right) * q[i]; } q[Head] = Rot(struckHead) * q[Head];
            p[Pelvis] = root + hips * (hip + Vector3.up * raise); Show();
            // Our soldier wears more than the recorded person. Nothing may sink into the ground.
            if (dying) { float need = 0f; foreach (var (i, r) in thick) need = Mathf.Max(need, root.y + r - body[i].T.position.y); need = Mathf.Max(0f, need + raise); body[Pelvis].T.position += hips * Vector3.up * (need - raise); raise = need; }
            if (Gun != null && dropped == null) Gun.SetPositionAndRotation(body[HandR].T.position + q[HandR] * gunAtHand, q[HandR] * gunInHand); if (going != Going.Knees && fallFor > 0.20f) Drop();
            var chest = body[Spine3].T.position; var head = body[Head].T.position; bool wall = chest.y > root.y + 0.4f && Physics.CheckSphere(chest, 0.17f, 1, QueryTriggerInteraction.Ignore) || head.y > root.y + 0.4f && Physics.CheckSphere(head, 0.12f, 1, QueryTriggerInteraction.Ignore); if (wall || (dying ? now.Frame >= c.MarkB * MotionLibrary.Hz : hip.y < (going == Going.Back ? 0.30f : 0.54f) || fallFor > 0.85f)) Loosen();
        }
        void Show() { body[Pelvis].T.SetPositionAndRotation(p[Pelvis], q[Pelvis] * body[Pelvis].Rest); for (int i = 1; i < N; i++) body[i].T.rotation = q[i] * body[i].Rest; }

        /// <summary>Hands the body over to physics, with the speed it has.</summary>
        void Loosen()
        {
            // Joints measure their angles from the rest pose, so they are made in it.
            transform.GetPositionAndRotation(out var at, out var turn); body[Pelvis].T.position = at + turn * body[Pelvis].At; for (int i = 0; i < N; i++) body[i].T.rotation = turn * body[i].Rest; doll.Build(); Show(); doll.Release(); var hit = Fighter.LastHit; Drop(); if (dropped != null && dropped.TryGetComponent(out Collider c)) doll.Ignore(c); float hurt = Mathf.Clamp(Damage(hit), 20f, 110f);
            if (blown) { doll.Push(fallWay * 2.4f + Vector3.up * 1.7f, 1.15f); doll.Spin(Vector3.Cross(Vector3.up, fallWay) * -3.2f + Random.insideUnitSphere * 1.4f); } else if (going == Going.Knees) doll.Push(fallWay * (Vector3.Dot(fallWay, Quaternion.Euler(0f, rootYaw, 0f) * Vector3.forward) > 0.3f ? 1.9f : 1.0f) + Vector3.Cross(Vector3.up, fallWay) * (Random.value < 0.5f ? -0.8f : 0.8f), 0f); else if (going == Going.Loose) { doll.Push(fallWay * 0.45f, 0f); doll.Hit(hit.Point, hit.Direction.normalized * (hurt * 0.24f)); }
        }
        static float Damage(in HitInfo hit) => hit.Weapon != null ? hit.Weapon.Damage * Mathf.Max(1, hit.Weapon.Pellets) : 40f;

        /// <summary>What the muscles still try to do: finish the recorded movement, or fold up.</summary>
        void Slacken(float dt)
        {
            if (going != Going.Loose) { now.Frame = Mathf.Min(now.Frame + dt * MotionLibrary.Hz, lib.Clips[now.Clip].Count - 1); lib.Sample(now, sample, out _); for (int i = 0; i < N; i++) posture[i] = sample[i]; if (going == Going.Knees) for (int i = ClavL; i <= HandR; i++) posture[i] = sample[Spine3] * held[i]; return; }
            float fold = Mathf.SmoothStep(0f, 1f, fallFor / 0.3f); var right = Quaternion.Euler(0f, rootYaw, 0f) * Vector3.right;
            for (int i = 0; i < N; i++) { float a = i is ThighL or ThighR ? -34f : i > ThighL && i != ThighR ? 40f : i is > Spine1 and < Neck ? 15f : i == Head ? 38f : 0f; posture[i] = Quaternion.AngleAxis(a * fold, right) * (i is >= ClavL and <= HandR ? posture[Spine3] * held[i] : q[i]); }
        }

        /// <summary>The gun falls out of the hands and becomes a thing of its own.</summary>
        void Drop()
        {
            if (Gun == null || dropped != null) return; dropped = Gun; var g = Gun.gameObject; g.layer = Ragdoll.Layer; Bounds box = default; bool any = false; var toGun = Gun.worldToLocalMatrix;
            foreach (var f in Gun.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null && f.name.Contains("LOD1")) { var m = toGun * f.transform.localToWorldMatrix; var b = f.sharedMesh.bounds; for (int i = 0; i < 8; i++) { var corner = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (any) box.Encapsulate(corner); else { box = new Bounds(corner, Vector3.zero); any = true; } } }
            var c = g.AddComponent<BoxCollider>(); c.center = any ? box.center : new Vector3(0f, 0f, 0.1f); c.size = any ? Vector3.Max(Vector3.Scale(box.size, new Vector3(0.9f, 0.62f, 0.97f)), Vector3.one * 0.03f) : new Vector3(0.05f, 0.12f, 0.85f); var r = g.AddComponent<Rigidbody>(); r.mass = Mathf.Lerp(0.9f, 4f, c.size.z); r.angularDamping = 0.4f; r.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; r.interpolation = Application.isPlaying ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            r.linearVelocity = Vector3.ClampMagnitude((Gun.position - gunWas) / lastDt, 5f) + (blown ? Vector3.up * 2f + fallWay * 2f : default); r.angularVelocity = Vector3.ClampMagnitude(Vec(Gun.rotation * Quaternion.Inverse(gunTurnWas)) / lastDt, 6f) + Random.insideUnitSphere * 0.8f;
        }

        void StandUp()
        {
            limp = false; doll.Clear(); for (int i = 1; i < N; i++) body[i].T.localPosition = home[i]; closed = closedRight = 1f; Curl(); struck = struckSpeed = struckHead = struckHeadSpeed = default;
            if (dropped != null) { if (dropped.TryGetComponent(out Rigidbody r)) DestroyImmediate(r); if (dropped.TryGetComponent(out BoxCollider c)) DestroyImmediate(c); dropped = null; }
        }
    }
}
