using System;
using Brassfall.Core;
using Brassfall.Sim;
using Brassfall.Weapons;
using Brassfall.World;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>The guns one fighter carries: trigger pulls, reloads, switching, spread and recoil. Used by players and bots alike.</summary>
    public sealed class Shooter : MonoBehaviour
    {
        public string StartWeapon = "varrow_p12";
        [NonSerialized] public WeaponState State;
        public LayerMask HitMask = ~0;
        public int OwnerId = 1;
        public float Aim01 { get; private set; }
        /// <summary>1 while a gun is put away and the next comes up, falling to 0.</summary>
        public float Swap01 { get; private set; }
        public WeaponInfo Info { get; private set; } = WeaponCatalog.Get("varrow_p12");
        public WeaponStats Weapon => Info.Stats;
        public event Action Fired; public event Action<Vector2> Kicked; public event Action Changed;
        public event Action<Impact> Impacted;
        /// <summary>The launcher fired: from where, and which way.</summary>
        public Action<Vector3, Vector3> Launched;
        public BulletSystem Bullets { get; set; }
        /// <summary>True when a match advances the bullets for everybody.</summary>
        [NonSerialized] public bool Shared;
        public CombatEffects Effects;
        readonly WeaponInfo[] slots = new WeaponInfo[WeaponInfo.Places]; readonly WeaponState[] states = new WeaponState[WeaponInfo.Places]; int slot, before; bool swapHeld; Buttons picked; readonly System.Collections.Generic.Dictionary<string, WeaponState> kept = new();
        public WeaponInfo Slot(int i) => slots[i];
        public int Active => slot;
        LocalPlayer player;

        /// <summary>Seconds from the start of a throw until the grenade leaves the hand, and until the gun is up again.</summary>
        public const float ThrowRelease = 0.42f, ThrowLength = 0.95f;
        /// <summary>Seconds since the arm went back for a throw, or below zero.</summary>
        public float ThrowTime { get; private set; } = -1f;
        public Throwable ThrowKind { get; private set; }
        /// <summary>True during the one tick in which the grenade leaves the hand.</summary>
        public bool ThrowDue { get; private set; }
        /// <summary>Starts a throw with the left hand. A reload is broken off.</summary>
        public bool BeginThrow(Throwable kind) { if (ThrowTime >= 0f) return false; ThrowTime = 0f; ThrowKind = kind; State.Phase = WeaponPhase.Ready; State.BurstLeft = 0; return true; }
        void Swing(float dt) { ThrowDue = false; if (ThrowTime < 0f) return; float was = ThrowTime; ThrowTime += dt; ThrowDue = was < ThrowRelease && ThrowTime >= ThrowRelease; if (ThrowTime > ThrowLength) ThrowTime = -1f; }

        /// <summary>Seconds since a stroke with a blade, a claw or a fist began, or below zero. StrikeDue is true in the one tick in which it lands.</summary>
        public float StrikeTime { get; private set; } = -1f; public bool StrikeDue { get; private set; } public event Action Swung;
        /// <summary>Which of the recorded strokes is played. Everybody sees the same one.</summary>
        public int StrikeKind => (int)(State.Shots % 3);
        void BeginStrike() { StrikeTime = 0f; Swung?.Invoke(); }
        void Stroke(float dt) { StrikeDue = false; if (StrikeTime < 0f) return; float was = StrikeTime; StrikeTime += dt; StrikeDue = was < Info.Strike && StrikeTime >= Info.Strike; if (StrikeTime > Mathf.Min(Info.Strike + 0.75f, Info.Stats.Interval + 0.1f)) StrikeTime = -1f; }

        void Awake()
        {
            player = GetComponent<LocalPlayer>();
            if (System.Array.TrueForAll(slots, s => s == null)) Equip(StartWeapon, null);
            Bullets ??= new BulletSystem(256, HitMask) { SurfaceOf = Surface.Of, OnImpact = Hit, Ignore = (owner, c) => c.TryGetComponent(out Hitbox h) && h.OwnerId == owner };
            if (player != null) { player.Ticked += (input, dt) => Tick(input, player.State.Eye, dt); Kicked += player.AddRecoil; }
        }

        static string[] Places(string primary, string sidearm)
        {
            var g = new string[WeaponInfo.Places]; foreach (var id in new[] { sidearm, primary }) if (WeaponCatalog.Get(id) is { } w) g[w.Place] = id; return g;
        }
        /// <summary>Hands over a fresh set of guns with full magazines. The first of the two is drawn.</summary>
        public void Equip(string primary, string sidearm) => Equip(Places(primary, sidearm), primary);
        public void Equip(string[] guns, string drawn)
        {
            kept.Clear(); for (int i = 0; i < slots.Length; i++) { slots[i] = WeaponCatalog.Get(guns[i]); if (slots[i] != null) states[i] = new WeaponState { Ammo = slots[i].Stats.Magazine, Reserve = slots[i].Reserve }; }
            ThrowTime = -1f; ThrowDue = false; before = 0; Select(WeaponCatalog.Get(drawn) is { } d && slots[d.Place] == d ? d.Place : System.Array.FindIndex(slots, w => w != null), true);
        }

        /// <summary>Changes only the guns that are different. The others keep what is left in them, so buying is never a free reload.</summary>
        public void Hand(string primary, string sidearm) => Hand(Places(primary, sidearm));
        public void Hand(string[] guns)
        {
            states[slot] = State; int taken = -1;
            for (int i = 0; i < slots.Length; i++) { var want = WeaponCatalog.Get(guns[i]); if (slots[i] != want) { if (slots[i] != null) kept[slots[i].Id] = states[i]; slots[i] = want; if (want != null) { states[i] = kept.TryGetValue(want.Id, out var had) ? had : new WeaponState { Ammo = want.Stats.Magazine, Reserve = want.Reserve }; taken = i; } } }
            if (taken < 0) { if (slots[slot] != null) return; taken = System.Array.FindIndex(slots, w => w != null); } ThrowTime = -1f; ThrowDue = false; Select(taken, true);
        }

        public void Select(int i, bool now = false)
        {
            if (i < 0 || slots[i] == null || (i == slot && !now)) return;
            if (!now) { State.Phase = WeaponPhase.Ready; State.BurstLeft = 0; states[slot] = State; before = slot; }
            slot = i; State = states[i]; Info = slots[i]; Swap01 = 1f; Aim01 = 0f; StrikeTime = -1f; StrikeDue = false; Changed?.Invoke();
        }

        public void Tick(in PlayerInput input, Vector3 eye, float dt)
        {
            bool swap = input.Has(Buttons.Swap); if (swap && !swapHeld && ThrowTime < 0f) Select(Other); swapHeld = swap;
            var pick = input.Buttons & Buttons.Places; if (pick != picked && ThrowTime < 0f) for (int i = 0; i < slots.Length; i++) if ((pick & (Buttons)((int)Buttons.Place1 << i)) != 0) { Select(i); break; } picked = pick;
            Swap01 = Mathf.MoveTowards(Swap01, 0f, dt / Info.SwapTime);
            Swing(dt); Stroke(dt); bool ready = Swap01 <= 0.15f && ThrowTime < 0f;
            Aim01 = Mathf.MoveTowards(Aim01, ready && !Info.Melee && input.Has(Buttons.Aim) && State.Phase == WeaponPhase.Ready ? 1f : 0f, dt / Info.AimTime);
            int shots = WeaponSim.Step(ref State, Weapon, ready && input.Has(Buttons.Fire), ready && input.Has(Buttons.Reload), dt);
            if (Info.Melee) { State.Ammo = Weapon.Magazine; State.Heat = 0f; if (shots > 0) BeginStrike(); if (!Shared) Bullets.Step(dt); return; }
            var aim = Quaternion.Euler(input.Pitch, input.Yaw, 0f);
            for (int s = 0; s < shots; s++)
            {
                float spread = WeaponSim.Spread(State, Weapon, Aim01) + (input.Move.sqrMagnitude > 0.05f ? Mathf.Lerp(1.2f, 0.5f, Aim01) * (input.Has(Buttons.Sprint) ? 2f : 1f) * (Info.Class == WeaponClass.Shotgun ? 0.2f : 1f) : 0f);
                if (Info.Class == WeaponClass.Launcher) Launched?.Invoke(eye, WeaponSim.PelletDirection(aim, spread, (uint)OwnerId, State.Shots, 0)); else for (int p = 0; p < Weapon.Pellets; p++) Bullets.Fire(OwnerId, Weapon, eye, WeaponSim.PelletDirection(aim, spread, (uint)OwnerId, State.Shots, p));
                Kicked?.Invoke(WeaponSim.Recoil(Weapon, State.ShotIndex)); Fired?.Invoke();
            }
            if (!Shared) Bullets.Step(dt);
        }

        /// <summary>Where the switch key leads: from the pistol to the long gun held before, and from a long gun to the pistol.</summary>
        int Other => slot != 0 && slots[0] != null ? 0 : before != slot && slots[before] != null ? before : System.Array.FindLastIndex(slots, w => w != null);
        /// <summary>State of a gun, also of one that is put away.</summary>
        public WeaponState Stored(int i) => i == slot ? State : states[i];
        public void Stow(int i, int ammo, int reserve) { if (i == slot) return; states[i].Ammo = ammo; states[i].Reserve = reserve; }

        /// <summary>Another player's gun as the host describes it.</summary>
        public void Show(WeaponInfo gun, bool reloading, bool aiming, float dt)
        {
            Swing(dt); Stroke(dt); if (gun != null && gun != Info) { Info = gun; State = new WeaponState { Ammo = gun.Stats.Magazine, Reserve = gun.Reserve }; Swap01 = 1f; Changed?.Invoke(); }
            Swap01 = Mathf.MoveTowards(Swap01, 0f, dt / Info.SwapTime); Aim01 = Mathf.MoveTowards(Aim01, aiming ? 1f : 0f, dt / Info.AimTime);
            if (!reloading) State.Phase = WeaponPhase.Ready; else if (State.Phase != WeaponPhase.Reloading) { State.Phase = WeaponPhase.Reloading; State.PhaseTime = Weapon.ShellByShell ? Weapon.ShellTime : Weapon.ReloadPartial; } else { State.PhaseTime -= dt; if (State.PhaseTime <= 0f) State.PhaseTime = Weapon.ShellByShell ? Weapon.ShellTime : 0.01f; }
        }
        /// <summary>Shows a shot another player fired. The bullet makes marks and noise but hurts nobody.</summary>
        public void ShowShot(Vector3 eye, in PlayerInput input)
        {
            State.Shots++; if (Info.Melee) { BeginStrike(); return; } var aim = Quaternion.Euler(input.Pitch, input.Yaw, 0f); float spread = WeaponSim.Spread(State, Weapon, Aim01); if (Info.Class != WeaponClass.Launcher) for (int p = 0; p < Weapon.Pellets; p++) Bullets.Fire(OwnerId, Weapon, eye, WeaponSim.PelletDirection(aim, spread, (uint)OwnerId, State.Shots, p)); Fired?.Invoke();
        }

        void Hit(int owner, WeaponStats w, Impact i)
        {
            if (!i.Exit && i.Collider.TryGetComponent(out Hitbox box)) box.Owner?.TakeHit(new HitInfo { Weapon = w, Zone = box.Zone, Point = i.Point, Direction = i.Direction, Speed = i.Speed, Attacker = owner });
            if (Effects != null) Effects.Impact(i, i.Collider.TryGetComponent(out Hitbox _) ? SurfaceKind.Flesh : Surface.Of(i.Collider), w.Pellets > 1 ? 0.35f : 1f);
            Impacted?.Invoke(i);
        }
    }
}
