using System;
using UnityEngine;

namespace Brassfall.Sim
{
    public enum FireMode : byte { Semi, Auto, Burst, Pump, Bolt }
    public enum WeaponPhase : byte { Ready, Reloading }

    [Serializable]
    public sealed class WeaponStats
    {
        public string Id = "weapon";
        public FireMode Mode = FireMode.Auto;
        public float Damage = 30f, HeadMultiplier = 2f, LimbMultiplier = 0.8f, ArmorPierce = 0.6f;
        public float RoundsPerMinute = 700f, MuzzleVelocity = 800f, Drag = 0.0007f, Penetration = 20f;
        public int Magazine = 30, Pellets = 1, BurstCount = 3;
        public float ReloadPartial = 2.1f, ReloadEmpty = 2.7f, ShellTime = 0.55f;
        /// <summary>Pause after a burst, so that hammering the trigger does not turn it into full automatic fire.</summary>
        public float BurstRest;
        public bool ShellByShell;
        public float SpreadHip = 2.2f, SpreadAim = 0.08f, SpreadPerShot = 0.25f, SpreadRecovery = 6f, SpreadMax = 3f;
        public Vector2[] RecoilPattern = { new(0f, 0.7f) };
        public float Interval => 60f / RoundsPerMinute;
    }

    public struct WeaponState
    {
        public int Ammo, Reserve, ShotIndex, BurstLeft;
        public float Cooldown, PhaseTime, Heat, SinceShot;
        public WeaponPhase Phase;
        public bool TriggerHeld;
        public uint Shots;
    }

    public static class WeaponSim
    {
        /// <summary>Advances one weapon by one tick and returns how many shots left the barrel.</summary>
        public static int Step(ref WeaponState s, WeaponStats w, bool trigger, bool reload, float dt)
        {
            bool pressed = trigger && !s.TriggerHeld;
            s.TriggerHeld = trigger;
            s.SinceShot += dt;
            s.Heat = Mathf.Max(0f, s.Heat - w.SpreadRecovery * dt);
            if (s.SinceShot > 0.35f) s.ShotIndex = 0;
            s.Cooldown -= dt;

            if (s.Phase == WeaponPhase.Reloading)
            {
                // Shell-by-shell reloads can be interrupted by firing.
                if (w.ShellByShell && pressed && s.Ammo > 0) { s.Phase = WeaponPhase.Ready; s.Cooldown = Mathf.Max(s.Cooldown, 0f); }
                else { TickReload(ref s, w, dt); s.Cooldown = Mathf.Max(s.Cooldown, 0f); return 0; }
            }
            if ((reload || (pressed && s.Ammo == 0)) && s.Ammo < w.Magazine && s.Reserve > 0)
            {
                s.Phase = WeaponPhase.Reloading;
                s.BurstLeft = 0;
                s.PhaseTime = w.ShellByShell ? w.ShellTime : s.Ammo > 0 ? w.ReloadPartial : w.ReloadEmpty;
                return 0;
            }

            if (w.Mode == FireMode.Burst && pressed && s.BurstLeft == 0) s.BurstLeft = w.BurstCount;
            int fired = 0;
            bool firstPull = pressed;
            // Left-over time carries into the next tick, so the fire rate is exact at any tick length.
            while (s.Cooldown <= 1e-6f && s.Ammo > 0 && Wants(s, w, trigger, firstPull))
            {
                fired++; s.Ammo--; s.Shots++; s.ShotIndex++; s.SinceShot = 0f;
                s.Heat = Mathf.Min(w.SpreadMax, s.Heat + w.SpreadPerShot);
                s.Cooldown += w.Interval;
                if (s.BurstLeft > 0 && --s.BurstLeft == 0) s.Cooldown += w.BurstRest;
                firstPull = false;
            }
            if (fired == 0) s.Cooldown = Mathf.Max(s.Cooldown, 0f);
            if (s.Ammo == 0) s.BurstLeft = 0;
            return fired;
        }

        static bool Wants(in WeaponState s, WeaponStats w, bool trigger, bool pressed) => w.Mode switch
        {
            FireMode.Auto => trigger,
            FireMode.Burst => s.BurstLeft > 0,
            _ => pressed
        };

        static void TickReload(ref WeaponState s, WeaponStats w, float dt)
        {
            s.PhaseTime -= dt;
            if (s.PhaseTime > 0f) return;
            int take = Mathf.Min(w.ShellByShell ? 1 : w.Magazine - s.Ammo, s.Reserve);
            s.Ammo += take; s.Reserve -= take;
            if (w.ShellByShell && s.Ammo < w.Magazine && s.Reserve > 0) s.PhaseTime += w.ShellTime;
            else s.Phase = WeaponPhase.Ready;
        }

        public static Vector2 Recoil(WeaponStats w, int shotIndex) =>
            w.RecoilPattern == null || w.RecoilPattern.Length == 0 ? Vector2.zero : w.RecoilPattern[Mathf.Clamp(shotIndex - 1, 0, w.RecoilPattern.Length - 1)];

        public static float Spread(in WeaponState s, WeaponStats w, float aim01) => Mathf.Lerp(w.SpreadHip, w.SpreadAim, aim01) + s.Heat * Mathf.Lerp(1f, 0.35f, aim01);

        /// <summary>Same seed, shot and pellet always give the same direction, so client and server agree.</summary>
        public static Vector3 PelletDirection(Quaternion aim, float spreadDegrees, uint seed, uint shot, int pellet)
        {
            uint h = Hash(seed ^ (shot * 73856093u) ^ ((uint)pellet * 19349663u));
            float angle = (h & 0xFFFF) / 65536f * Mathf.PI * 2f, radius = Mathf.Sqrt((h >> 16) / 65536f) * Mathf.Tan(spreadDegrees * Mathf.Deg2Rad);
            return aim * new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 1f).normalized;
        }

        static uint Hash(uint x) { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; return x ^ (x >> 16); }
    }
}
