using System.Collections.Generic;
using UnityEngine;

namespace Brassfall.Sim
{
    public enum WeaponClass : byte { Pistol, Smg, Shotgun, Rifle, Sniper, MachineGun, Melee, Launcher }

    /// <summary>One gun as the shop, the bots and the shooting code see it.</summary>
    public sealed class WeaponInfo
    {
        public string Name; public WeaponClass Class; public int Price, Reserve; public WeaponStats Stats;
        /// <summary>Distance in metres where bots like to fight, and how fast you run while holding it.</summary>
        public float IdealRange = 18f, MoveScale = 1f, SwapTime = 0.6f, AimTime = 0.22f, Zoom = 1.25f;
        /// <summary>A silencer: enemies hear it from much less far away.</summary>
        public bool Quiet;
        /// <summary>A telescope: you look through it instead of over the gun.</summary>
        public bool Scope => Zoom >= 3f || Id == "ostrand_meridian";
        public string Id => Stats.Id;
        public bool Sidearm => Class is WeaponClass.Pistol or WeaponClass.Melee;
        /// <summary>Which of the five places it is carried in, one for each of the keys 1 to 5: pistol or blade, SMG or shotgun, rifle, sniper rifle, machine gun or launcher.</summary>
        public int Place => Sidearm ? 0 : Class is WeaponClass.Smg or WeaponClass.Shotgun ? 1 : Class == WeaponClass.Rifle ? 2 : Class == WeaponClass.Sniper ? 3 : 4;
        public const int Places = 5;
        /// <summary>Blades and claws. They need no ammunition and cannot be bought. Reach in metres, Strike = seconds from the key to the hit, Wide = half width of the stroke in degrees.</summary>
        public bool Melee => Class == WeaponClass.Melee; public float Reach, Strike = 0.2f, Wide = 32f;
        /// <summary>Money for a kill. Riskier short-range guns pay more.</summary>
        public int Reward => Class switch { WeaponClass.Shotgun => 550, WeaponClass.Smg => 450, WeaponClass.Sniper => 150, WeaponClass.MachineGun => 250, WeaponClass.Launcher => 200, _ => 300 };
    }

    public static class WeaponCatalog
    {
        public const string DefaultSidearm = "tallis_t4", Knife = "ostrand_fang";
        /// <summary>The six hand weapons. Light ones are quick and short, heavy ones slow, long and hard.</summary>
        public static readonly string[] Blades = { Knife, "tallis_talon", "merrow_stiletto", "corvane_hatchet", "varrow_spade", "varrow_pry" };
        static WeaponInfo Blade(string id, string name, float damage, float perMinute, float reach, float strike, float move, float wide = 32f, float pierce = 0.75f) => new() { Name = name, Class = WeaponClass.Melee, Reserve = 0, IdealRange = reach * 0.75f, MoveScale = move, SwapTime = 0.35f, Reach = reach, Strike = strike, Wide = wide, Zoom = 1f, Stats = new WeaponStats { Id = id, Mode = FireMode.Auto, Damage = damage, HeadMultiplier = 1.5f, LimbMultiplier = 0.8f, RoundsPerMinute = perMinute, Magazine = 1000, MuzzleVelocity = 100f, Drag = 0f, ArmorPierce = pierce, RecoilPattern = new[] { V(0f, 0f) } } };
        static Vector2 V(float x, float y) => new(x, y);
        static T[] Join<T>(params T[][] parts) { var all = new List<T>(); foreach (var p in parts) all.AddRange(p); return all.ToArray(); }
        /// <summary>Everything that shoots, then blades and what the Crusted attack with. The place in this list is what travels over the network.</summary>
        public static readonly WeaponInfo[] All = Join(new WeaponInfo[]
        {
            new() { Name = "Tallis T4", Class = WeaponClass.Pistol, Price = 0, Reserve = 48, IdealRange = 12, SwapTime = 0.4f, AimTime = 0.15f, Stats = new WeaponStats { Id = "tallis_t4", Mode = FireMode.Semi, Damage = 29, HeadMultiplier = 3.1f, RoundsPerMinute = 420, Magazine = 16, MuzzleVelocity = 370, Drag = 0.0022f, Penetration = 7, ArmorPierce = 0.5f, SpreadHip = 1.3f, SpreadAim = 0.35f, SpreadPerShot = 0.55f, SpreadMax = 2.6f, ReloadPartial = 1.6f, ReloadEmpty = 2.0f, RecoilPattern = new[] { V(0.1f, 1.0f), V(-0.15f, 1.1f), V(0.2f, 1.1f) } } },
            new() { Name = "Tallis Hornet", Class = WeaponClass.Smg, Price = 1450, Reserve = 120, IdealRange = 10, MoveScale = 0.98f, AimTime = 0.18f, Stats = new WeaponStats { Id = "tallis_hornet", Mode = FireMode.Auto, Damage = 23, HeadMultiplier = 2.6f, RoundsPerMinute = 880, Magazine = 30, MuzzleVelocity = 400, Drag = 0.0021f, Penetration = 7, ArmorPierce = 0.52f, SpreadHip = 1.9f, SpreadAim = 0.55f, SpreadPerShot = 0.14f, SpreadMax = 2.2f, ReloadPartial = 1.9f, ReloadEmpty = 2.4f, RecoilPattern = new[] { V(0, 0.5f), V(0.05f, 0.55f), V(0.1f, 0.6f), V(0.2f, 0.55f), V(0.25f, 0.45f), V(-0.1f, 0.4f), V(-0.35f, 0.35f), V(-0.4f, 0.3f), V(-0.1f, 0.3f), V(0.35f, 0.3f), V(0.4f, 0.28f) } } },
            new() { Name = "Varrow P12", Class = WeaponClass.Shotgun, Price = 1300, Reserve = 28, IdealRange = 6, MoveScale = 0.96f, Zoom = 1.1f, Stats = new WeaponStats { Id = "varrow_p12", Mode = FireMode.Pump, Damage = 12f, Pellets = 9, RoundsPerMinute = 70f, Magazine = 7, ShellByShell = true, ShellTime = 0.55f, MuzzleVelocity = 400f, Drag = 0.004f, Penetration = 5f, ArmorPierce = 0.35f, SpreadHip = 2.4f, SpreadAim = 1.7f, SpreadPerShot = 0f, HeadMultiplier = 1.5f, RecoilPattern = new[] { V(0.4f, 3.2f), V(-0.5f, 3.4f) } } },
            new() { Name = "Corvane AR1", Class = WeaponClass.Rifle, Price = 2900, Reserve = 90, IdealRange = 22, MoveScale = 0.94f, Zoom = 1.35f, Stats = new WeaponStats { Id = "corvane_ar1", Mode = FireMode.Auto, Damage = 33, HeadMultiplier = 3.2f, RoundsPerMinute = 690, Magazine = 30, MuzzleVelocity = 860, Drag = 0.0008f, Penetration = 20, ArmorPierce = 0.72f, SpreadHip = 2.3f, SpreadAim = 0.09f, SpreadPerShot = 0.18f, SpreadMax = 2.6f, ReloadPartial = 2.1f, ReloadEmpty = 2.7f, RecoilPattern = new[] { V(0, 0.75f), V(0.03f, 0.85f), V(-0.05f, 0.95f), V(-0.12f, 0.95f), V(-0.2f, 0.8f), V(-0.1f, 0.6f), V(0.2f, 0.5f), V(0.4f, 0.4f), V(0.45f, 0.35f), V(0.3f, 0.3f), V(-0.1f, 0.3f), V(-0.45f, 0.28f), V(-0.5f, 0.25f) } } },
            new() { Name = "Ostrand Horizon", Class = WeaponClass.Sniper, Price = 4600, Reserve = 25, IdealRange = 38, MoveScale = 0.86f, SwapTime = 0.9f, AimTime = 0.45f, Zoom = 4f, Stats = new WeaponStats { Id = "ostrand_horizon", Mode = FireMode.Bolt, Damage = 112, HeadMultiplier = 2.5f, LimbMultiplier = 0.75f, RoundsPerMinute = 42, Magazine = 5, MuzzleVelocity = 920, Drag = 0.0005f, Penetration = 34, ArmorPierce = 0.95f, SpreadHip = 5.5f, SpreadAim = 0.02f, SpreadPerShot = 0.4f, ReloadPartial = 3.0f, ReloadEmpty = 3.6f, RecoilPattern = new[] { V(0.3f, 3.6f) } } },
            new() { Name = "Varrow Anvil", Class = WeaponClass.MachineGun, Price = 4900, Reserve = 200, IdealRange = 20, MoveScale = 0.82f, SwapTime = 1.1f, AimTime = 0.38f, Zoom = 1.3f, Stats = new WeaponStats { Id = "varrow_anvil", Mode = FireMode.Auto, Damage = 31, HeadMultiplier = 2.6f, RoundsPerMinute = 720, Magazine = 100, MuzzleVelocity = 830, Drag = 0.0008f, Penetration = 22, ArmorPierce = 0.74f, SpreadHip = 3.2f, SpreadAim = 0.3f, SpreadPerShot = 0.12f, SpreadMax = 2.6f, ReloadPartial = 5.2f, ReloadEmpty = 6.0f, RecoilPattern = new[] { V(0, 0.9f), V(0.1f, 0.8f), V(0.2f, 0.7f), V(-0.2f, 0.6f), V(-0.35f, 0.5f), V(0.1f, 0.45f), V(0.35f, 0.4f) } } },
        }, Arsenal.Guns(), new[]
        {
            // One round at a time. What it does is decided where the round lands, see Match.OnBurst.
            new WeaponInfo { Name = "Varrow Thumper", Class = WeaponClass.Launcher, Price = 3600, Reserve = 5, IdealRange = 24f, MoveScale = 0.9f, SwapTime = 0.8f, AimTime = 0.32f, Zoom = 1.2f, Stats = new WeaponStats { Id = "varrow_thumper", Mode = FireMode.Semi, Damage = 118f, HeadMultiplier = 1f, RoundsPerMinute = 30f, Magazine = 1, MuzzleVelocity = 44f, SpreadHip = 1.6f, SpreadAim = 0.4f, SpreadMax = 2f, ShellByShell = true, ShellTime = 2.1f, RecoilPattern = new[] { new Vector2(0.5f, 4.2f), new Vector2(-0.5f, 4.2f) } } }
        }, new[]
        {
            // From here on nothing can be bought.
            Blade(Knife, "Ostrand Fang", 55f, 85f, 2.0f, 0.24f, 1.04f), Blade("tallis_talon", "Tallis Talon", 46f, 102f, 1.85f, 0.20f, 1.07f), Blade("merrow_stiletto", "Merrow Stiletto", 58f, 82f, 2.0f, 0.24f, 1.05f, 26f, 0.9f), Blade("corvane_hatchet", "Corvane Hatchet", 74f, 66f, 2.15f, 0.30f, 1.0f, 36f, 0.7f), Blade("varrow_spade", "Varrow Spade", 68f, 68f, 2.35f, 0.31f, 0.99f, 42f, 0.6f), Blade("varrow_pry", "Varrow Pry Bar", 66f, 72f, 2.3f, 0.29f, 1.0f, 36f, 0.65f), Blade("crust_claws", "Shard claws", 34f, 95f, 1.9f, 0.22f, 1.12f), Blade("crust_fists", "Crushing fists", 80f, 42f, 2.4f, 0.46f, 0.80f, 45f, 0.95f),
            Blade("crust_spit", "Brine", 26f, 40f, 24f, 0.40f, 0.94f, 4f), Blade("crust_burst", "Burst", 95f, 30f, 3.8f, 0.70f, 1.06f, 180f, 0.9f), Blade("crust_howl", "Howl", 14f, 20f, 9f, 0.55f, 0.98f, 70f, 1f),
        });
        static readonly Dictionary<string, WeaponInfo> byId = Index();
        static Dictionary<string, WeaponInfo> Index() { var d = new Dictionary<string, WeaponInfo>(); foreach (var w in All) d[w.Id] = w; return d; }
        public static WeaponInfo Get(string id) => id != null && byId.TryGetValue(id, out var w) ? w : null;
    }
}
