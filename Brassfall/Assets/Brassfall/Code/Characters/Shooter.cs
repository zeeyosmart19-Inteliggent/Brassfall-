using System;
using Brassfall.Core;
using Brassfall.Sim;
using Brassfall.Weapons;
using Brassfall.World;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>Connects trigger pulls to bullets, damage and recoil for the local player.</summary>
    public sealed class Shooter : MonoBehaviour
    {
        public WeaponStats Weapon = VarrowP12();
        [NonSerialized] public WeaponState State;
        public LayerMask HitMask = ~0;
        public int OwnerId = 1;
        public float Aim01 { get; private set; }
        public event Action Fired;
        public event Action<Impact> Impacted;
        public BulletSystem Bullets { get; private set; }
        public CombatEffects Effects;
        LocalPlayer player;

        public static WeaponStats VarrowP12() => new()
        {
            Id = "varrow_p12", Mode = FireMode.Pump, Damage = 12f, Pellets = 9, RoundsPerMinute = 70f, Magazine = 7, ShellByShell = true, ShellTime = 0.55f,
            MuzzleVelocity = 400f, Drag = 0.004f, Penetration = 5f, ArmorPierce = 0.35f, SpreadHip = 2.4f, SpreadAim = 1.7f, SpreadPerShot = 0f, HeadMultiplier = 1.5f,
            RecoilPattern = new[] { new Vector2(0.4f, 3.2f), new Vector2(-0.5f, 3.4f) }
        };

        void Awake()
        {
            player = GetComponent<LocalPlayer>();
            State = new WeaponState { Ammo = Weapon.Magazine, Reserve = 28 };
            Bullets = new BulletSystem(256, HitMask) { SurfaceOf = Surface.Of, OnImpact = Hit, Ignore = (owner, c) => c.TryGetComponent(out Hitbox h) && h.OwnerId == owner };
            if (player != null) player.Ticked += (input, dt) => Tick(input, player.State.Eye, dt);
        }

        public void Tick(in PlayerInput input, Vector3 eye, float dt)
        {
            Aim01 = Mathf.MoveTowards(Aim01, input.Has(Buttons.Aim) && State.Phase == WeaponPhase.Ready ? 1f : 0f, dt / 0.22f);
            int shots = WeaponSim.Step(ref State, Weapon, input.Has(Buttons.Fire), input.Has(Buttons.Reload), dt);
            var aim = Quaternion.Euler(input.Pitch, input.Yaw, 0f);
            for (int s = 0; s < shots; s++)
            {
                float spread = WeaponSim.Spread(State, Weapon, Aim01);
                for (int p = 0; p < Weapon.Pellets; p++) Bullets.Fire(OwnerId, Weapon, eye, WeaponSim.PelletDirection(aim, spread, (uint)OwnerId, State.Shots, p));
                if (player != null) player.AddRecoil(WeaponSim.Recoil(Weapon, State.ShotIndex));
                Fired?.Invoke();
            }
            Bullets.Step(dt);
        }

        void Hit(int owner, WeaponStats w, Impact i)
        {
            if (!i.Exit && i.Collider.TryGetComponent(out Hitbox box)) box.Owner?.TakeHit(new HitInfo { Weapon = w, Zone = box.Zone, Point = i.Point, Direction = i.Direction, Speed = i.Speed, Attacker = owner });
            if (Effects != null) Effects.Impact(i, i.Collider.TryGetComponent(out Hitbox _) ? SurfaceKind.Flesh : Surface.Of(i.Collider), w.Pellets > 1 ? 0.35f : 1f);
            Impacted?.Invoke(i);
        }
    }
}
