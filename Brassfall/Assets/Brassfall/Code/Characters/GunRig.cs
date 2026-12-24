using System.Collections.Generic;
using UnityEngine;

namespace Brassfall.Characters
{
    public enum GunAction : byte { Pump, Slide, Auto, Bolt }

    /// <summary>Where things sit on one gun model: sights, muzzle, port, hands. Weapon space, metres, barrel along +Z.</summary>
    public sealed class GunRig
    {
        public string Id, Model; public GunAction Action; public Vector3 Hip, Aim, Muzzle, Port; public float Travel, Kick, Rise; public SoldierRig.Grip Hold;
        /// <summary>Spent cases: 0 = shotgun shell, otherwise the length of the brass in metres.</summary>
        public float Brass; public Vector3 Charge;
        /// <summary>Half width and half height of a reflex sight's glass. Zero for iron and telescopic sights.</summary>
        public Vector2 Glass;

        /// <summary>How a blade is turned while it is held at the ready, in degrees.</summary>
        public Vector3 Turn;
        /// <summary>Claws and fists: no model of their own, only hands.</summary>
        public bool Bare;
        static GunRig Fist(string id, string model, bool hands) => new() { Id = id, Model = model, Action = GunAction.Auto, Hip = V(0.16f, -0.13f, 0.36f), Aim = V(0.16f, -0.13f, 0.36f), Turn = hands ? default : V(38f, -16f, -12f), Muzzle = V(0f, 0.1f, 0.05f), Port = default, Travel = 0f, Kick = 0f, Rise = 0f, Hold = Hands(0.05f, -0.3f, V(0f, 0.1f, 0.05f)), Bare = hands };
        static SoldierRig.Grip Hands(float left, float butt, Vector3 muzzle, float drop = -0.03f) => new() { Right = new Vector3(0.016f, -0.062f, -0.128f), Left = new Vector3(-0.045f, -0.060f, left - 0.075f), Butt = new Vector3(0f, drop, butt), Muzzle = muzzle, LeftFingers = new Vector3(0.62f, 0.25f, 0.74f) };
        static GunRig Make(string id, string model, GunAction action, float sight, float eye, Vector3 hip, Vector3 muzzle, Vector3 port, float travel, float kick, float rise, float brass, float left, float butt, bool glass = false) =>
            new() { Id = id, Model = model, Action = action, Hip = hip, Aim = new Vector3(0f, -sight, eye), Muzzle = muzzle, Port = port, Travel = travel, Kick = kick, Rise = rise, Brass = brass, Charge = new Vector3(-0.03f, port.y, -0.02f), Hold = Hands(left, butt, muzzle), Glass = glass ? new Vector2(0.0125f, 0.0115f) : default };
        static Vector3 V(float x, float y, float z) => new(x, y, z);

        public static readonly GunRig[] All =
        {
            new() { Id = "varrow_p12", Model = "VarrowP12", Action = GunAction.Pump, Hip = V(0.12f, -0.15f, 0.30f), Aim = V(0f, -0.0835f, 0.42f), Muzzle = V(0f, 0.034f, 0.62f), Port = V(0.022f, 0.036f, -0.02f), Travel = 0.085f, Kick = 2.6f, Rise = 260f, Hold = SoldierRig.DefaultGrip },
            Make("tallis_t4", "TallisT4", GunAction.Slide, 0.0418f, 0.51f, V(0.09f, -0.125f, 0.44f), V(0f, 0.016f, 0.115f), V(0.014f, 0.030f, 0.024f), 0.042f, 1.5f, 170f, 0.019f, 0.02f, -0.50f),
            Make("tallis_hornet", "TallisHornet", GunAction.Auto, 0.0700f, 0.33f, V(0.11f, -0.150f, 0.30f), V(0f, 0.018f, 0.31f), V(0.020f, 0.022f, 0.035f), 0.050f, 0.55f, 38f, 0.019f, 0.185f, -0.317f, true),
            Make("corvane_ar1", "CorvaneAR1", GunAction.Auto, 0.0770f, 0.34f, V(0.11f, -0.155f, 0.30f), V(0f, 0.016f, 0.535f), V(0.018f, 0.026f, 0.038f), 0.055f, 0.85f, 52f, 0.044f, 0.27f, -0.338f, true),
            Make("ostrand_horizon", "OstrandHorizon", GunAction.Bolt, 0.0860f, 0.34f, V(0.12f, -0.175f, 0.32f), V(0f, 0.026f, 0.712f), V(0.018f, 0.036f, 0.045f), 0.075f, 3.0f, 300f, 0.058f, 0.235f, -0.381f),
            Make("varrow_anvil", "VarrowAnvil", GunAction.Auto, 0.0865f, 0.34f, V(0.13f, -0.180f, 0.32f), V(0f, 0.028f, 0.615f), V(0.024f, 0.016f, 0.057f), 0.060f, 0.95f, 46f, 0.050f, 0.245f, -0.364f),
            Fist("ostrand_fang", "OstrandFang", false), Fist("crust_claws", "CrustHands", true), Fist("crust_fists", "CrustHands", true), Fist("crust_spit", "CrustHands", true), Fist("crust_burst", "CrustHands", true), Fist("crust_howl", "CrustHands", true),
        };
        static readonly Dictionary<string, GunRig> byId = Index();
        static Dictionary<string, GunRig> Index() { var d = new Dictionary<string, GunRig>(); foreach (var g in All) d[g.Id] = g; return d; }
        public static GunRig Of(string id) => id != null && byId.TryGetValue(id, out var g) ? g : null;
    }
}
