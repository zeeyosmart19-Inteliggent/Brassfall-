using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>Where things sit on the guns of the wider arsenal. Written by docs/arsenal.py from the models in ArtSource/Weapons.</summary>
    public sealed partial class GunRig
    {
        static GunRig[] Armory() => new[]
        {
            Make("tallis_wren", "TallisWren", GunAction.Slide, 0.0398f, 0.51f, V(0.09f, -0.125f, 0.44f), V(0f, 0.016f, 0.0865f), V(0.0122f, 0.03f, 0.024f), 0.042f, 1.2786f, 144.9129f, 0.019f, 0.02f, -0.5f, false, "TallisT4"),
            Make("varrow_v9", "VarrowV9", GunAction.Slide, 0.0423f, 0.51f, V(0.09f, -0.125f, 0.44f), V(0f, 0.016f, 0.1225f), V(0.0133f, 0.03f, 0.024f), 0.042f, 1.4403f, 163.237f, 0.019f, 0.02f, -0.5f, false, "TallisT4"),
            Make("varrow_mule", "VarrowMule", GunAction.Slide, 0.0458f, 0.51f, V(0.09f, -0.125f, 0.44f), V(0f, 0.016f, 0.1525f), V(0.0148f, 0.03f, 0.024f), 0.042f, 1.7245f, 195.4425f, 0.019f, 0.02f, -0.5f, false, "TallisT4"),
            Make("ostrand_lark", "OstrandLark", GunAction.Slide, 0.0373f, 0.51f, V(0.09f, -0.125f, 0.44f), V(0f, 0.016f, 0.209f), V(0.0118f, 0.03f, 0.024f), 0.042f, 1.0601f, 120.146f, 0.019f, 0.02f, -0.5f, false, "TallisT4"),
            Make("ostrand_45", "Ostrand45", GunAction.Slide, 0.0418f, 0.51f, V(0.09f, -0.125f, 0.44f), V(0f, 0.016f, 0.1275f), V(0.0125f, 0.03f, 0.024f), 0.042f, 1.8735f, 212.3331f, 0.019f, 0.02f, -0.5f, false, "TallisT4"),
            Make("corvane_c2", "CorvaneC2", GunAction.Slide, 0.0575f, 0.51f, V(0.09f, -0.125f, 0.44f), V(0f, 0.016f, 0.1355f), V(0.0136f, 0.03f, 0.024f), 0.042f, 1.4831f, 168.0863f, 0.019f, 0.02f, -0.5f, true, "TallisT4"),
            Make("corvane_burst", "CorvaneBurst", GunAction.Slide, 0.0433f, 0.51f, V(0.09f, -0.125f, 0.44f), V(0f, 0.016f, 0.1585f), V(0.0142f, 0.03f, 0.024f), 0.042f, 1.2598f, 142.7817f, 0.019f, 0.02f, -0.5f, false, "TallisT4"),
            Make("merrow_six", "MerrowSix", GunAction.Slide, 0.0513f, 0.51f, V(0.09f, -0.125f, 0.44f), V(0f, 0.03f, 0.188f), V(0.02f, 0.0157f, 0f), 0f, 2.7283f, 309.2128f, -1f, 0.02f, -0.5f, false, "TallisT4"),
            Make("merrow_bulldog", "MerrowBulldog", GunAction.Slide, 0.0513f, 0.51f, V(0.09f, -0.125f, 0.44f), V(0f, 0.03f, 0.099f), V(0.02f, 0.0152f, 0f), 0f, 2.3741f, 269.0639f, -1f, 0.02f, -0.5f, false, "TallisT4"),
            Make("tallis_needle", "TallisNeedle", GunAction.Auto, 0.073f, 0.34f, V(0.11f, -0.15f, 0.3f), V(0f, 0.018f, 0.287f), V(0.018f, 0.026f, 0.031f), 0.045f, 0.4845f, 33.4751f, 0.019f, 0.185f, -0.306f, true, "CorvaneAR1"),
            Make("corvane_shrike", "CorvaneShrike", GunAction.Auto, 0.077f, 0.34f, V(0.11f, -0.15f, 0.3f), V(0f, 0.016f, 0.334f), V(0.018f, 0.026f, 0.038f), 0.045f, 0.5341f, 36.9037f, 0.019f, 0.195f, -0.32f, true, "CorvaneAR1"),
            Make("corvane_c7", "CorvaneC7", GunAction.Auto, 0.071f, 0.34f, V(0.11f, -0.15f, 0.3f), V(0f, 0.018f, 0.424f), V(0.018f, 0.026f, 0.038f), 0.045f, 0.4672f, 32.2793f, 0.019f, 0.17f, -0.312f, true, "CorvaneAR1"),
            Make("varrow_rattle", "VarrowRattle", GunAction.Auto, 0.062f, 0.36f, V(0.11f, -0.15f, 0.3f), V(0f, 0.02f, 0.353f), V(0.018f, 0.026f, 0.038f), 0.05f, 0.6107f, 42.1906f, 0.019f, 0.178f, -0.35f, false, "CorvaneAR1"),
            Make("varrow_docker", "VarrowDocker", GunAction.Auto, 0.059f, 0.36f, V(0.11f, -0.15f, 0.3f), V(0f, 0.018f, 0.287f), V(0.02f, 0.024f, 0.08f), 0.045f, 0.5809f, 40.1318f, 0.019f, 0.205f, -0.318f, false, "CorvaneAR1"),
            Make("ostrand_swift", "OstrandSwift", GunAction.Auto, 0.088f, 0.34f, V(0.11f, -0.15f, 0.3f), V(0f, 0.01f, 0.307f), V(0.019f, 0.014f, 0.033f), 0.04f, 0.5014f, 34.643f, 0.019f, 0.2f, -0.31f, true, "CorvaneAR1"),
            Make("merrow_typist", "MerrowTypist", GunAction.Auto, 0.066f, 0.36f, V(0.11f, -0.15f, 0.3f), V(0f, 0.022f, 0.362f), V(0.018f, 0.03f, 0.033f), 0.05f, 0.5959f, 41.1698f, 0.019f, 0.2f, -0.355f, false, "CorvaneAR1"),
            Make("varrow_twin", "VarrowTwin", GunAction.Pump, 0.082f, 0.42f, V(0.12f, -0.145f, 0.32f), V(0f, 0.036f, 0.484f), V(0.022f, 0.036f, 0.02f), 0.085f, 2.8741f, 287.4112f, 0f, 0.262f, -0.46f, false, "VarrowP12"),
            Make("corvane_gate", "CorvaneGate", GunAction.Auto, 0.0785f, 0.42f, V(0.12f, -0.145f, 0.32f), V(0f, 0.034f, 0.595f), V(0.02f, 0.036f, 0.025f), 0.06f, 2.201f, 220.1045f, 0f, 0.262f, -0.46f, true, "VarrowP12"),
            Make("corvane_drum", "CorvaneDrum", GunAction.Auto, 0.0792f, 0.34f, V(0.12f, -0.15f, 0.3f), V(0f, 0.018f, 0.453f), V(0.021f, 0.028f, 0.035f), 0.06f, 1.9824f, 198.2424f, 0f, 0.262f, -0.342f, true, "CorvaneAR1"),
            Make("merrow_lever", "MerrowLever", GunAction.Pump, 0.066f, 0.42f, V(0.12f, -0.145f, 0.32f), V(0f, 0.034f, 0.525f), V(0.02f, 0.036f, 0.026f), 0.07f, 2.7393f, 273.9343f, 0f, 0.262f, -0.46f, false, "VarrowP12"),
            Make("tallis_stub", "TallisStub", GunAction.Pump, 0.0805f, 0.42f, V(0.12f, -0.145f, 0.32f), V(0f, 0.034f, 0.371f), V(0.02f, 0.036f, 0.02f), 0.07f, 2.8297f, 282.9666f, 0f, 0.247f, -0.46f, true, "VarrowP12"),
            Make("corvane_ar3", "CorvaneAR3", GunAction.Auto, 0.077f, 0.34f, V(0.11f, -0.155f, 0.3f), V(0f, 0.016f, 0.489f), V(0.018f, 0.026f, 0.038f), 0.055f, 1.0482f, 64.1272f, 0.051f, 0.235f, -0.35f, true, "CorvaneAR1"),
            Make("corvane_compact", "CorvaneCompact", GunAction.Auto, 0.077f, 0.34f, V(0.11f, -0.155f, 0.3f), V(0f, 0.016f, 0.355f), V(0.018f, 0.026f, 0.038f), 0.055f, 0.8219f, 50.2791f, 0.044f, 0.205f, -0.306f, true, "CorvaneAR1"),
            Make("varrow_r7", "VarrowR7", GunAction.Auto, 0.07f, 0.36f, V(0.11f, -0.155f, 0.3f), V(0f, 0.018f, 0.493f), V(0.02f, 0.024f, 0.04f), 0.055f, 0.9991f, 61.1203f, 0.044f, 0.245f, -0.355f, false, "CorvaneAR1"),
            Make("varrow_bastion", "VarrowBastion", GunAction.Auto, 0.088f, 0.34f, V(0.11f, -0.155f, 0.3f), V(0f, 0.018f, 0.355f), V(0.0185f, 0.024f, -0.116f), 0.05f, 0.8028f, 49.1098f, 0.044f, 0.18f, -0.34f, false, "CorvaneAR1"),
            Make("varrow_hauler", "VarrowHauler", GunAction.Auto, 0.072f, 0.36f, V(0.11f, -0.155f, 0.3f), V(0f, 0.018f, 0.563f), V(0.021f, 0.024f, 0.043f), 0.055f, 1.1799f, 72.1805f, 0.051f, 0.27f, -0.372f, false, "CorvaneAR1"),
            Make("ostrand_meridian", "OstrandMeridian", GunAction.Auto, 0.08f, 0.34f, V(0.11f, -0.155f, 0.3f), V(0f, 0.016f, 0.549f), V(0.018f, 0.026f, 0.038f), 0.055f, 0.8219f, 50.2791f, 0.044f, 0.275f, -0.345f, false, "CorvaneAR1"),
            Make("ostrand_bull", "OstrandBull", GunAction.Auto, 0.075f, 0.34f, V(0.11f, -0.155f, 0.3f), V(0f, 0.018f, 0.408f), V(0.0185f, 0.024f, -0.128f), 0.05f, 0.8956f, 54.7869f, 0.044f, 0.21f, -0.344f, true, "CorvaneAR1"),
            Make("ostrand_quarter", "OstrandQuarter", GunAction.Auto, 0.0752f, 0.34f, V(0.11f, -0.155f, 0.3f), V(0f, 0.016f, 0.295f), V(0.018f, 0.026f, 0.038f), 0.055f, 0.8028f, 49.1098f, 0.044f, 0.19f, -0.32f, true, "CorvaneAR1"),
            Make("tallis_scout", "TallisScout", GunAction.Auto, 0.08f, 0.34f, V(0.11f, -0.155f, 0.3f), V(0f, 0.016f, 0.485f), V(0.018f, 0.026f, 0.038f), 0.055f, 0.9133f, 55.8754f, 0.044f, 0.25f, -0.343f, false, "CorvaneAR1"),
            Make("tallis_fold", "TallisFold", GunAction.Auto, 0.077f, 0.34f, V(0.11f, -0.155f, 0.3f), V(0f, 0.016f, 0.427f), V(0.018f, 0.026f, 0.038f), 0.055f, 0.8028f, 49.1098f, 0.044f, 0.24f, -0.312f, true, "CorvaneAR1"),
            Make("merrow_field", "MerrowField", GunAction.Auto, 0.07f, 0.4f, V(0.11f, -0.15f, 0.32f), V(0f, 0.03f, 0.543f), V(0.018f, 0.04f, 0.033f), 0.055f, 1.0643f, 65.1088f, 0.051f, 0.262f, -0.45f, false, "VarrowP12"),
            Make("merrow_longarm", "MerrowLongarm", GunAction.Auto, 0.066f, 0.42f, V(0.11f, -0.15f, 0.32f), V(0f, 0.03f, 0.613f), V(0.018f, 0.038f, 0.031f), 0.055f, 1.2167f, 74.4365f, 0.051f, 0.262f, -0.45f, false, "VarrowP12"),
            Make("ostrand_cold_bore", "OstrandColdBore", GunAction.Bolt, 0.093f, 0.34f, V(0.12f, -0.17f, 0.31f), V(0f, 0.028f, 0.85f), V(0.018f, 0.036f, 0.045f), 0.075f, 3.4753f, 347.5317f, 0.099f, 0.235f, -0.4f, false, "OstrandHorizon"),
            Make("varrow_pike", "VarrowPike", GunAction.Auto, 0.085f, 0.34f, V(0.12f, -0.17f, 0.31f), V(0f, 0.018f, 0.707f), V(0.02f, 0.024f, 0.04f), 0.055f, 2.1711f, 217.1058f, 0.054f, 0.262f, -0.372f, false, "CorvaneAR1"),
            Make("corvane_dm4", "CorvaneDM4", GunAction.Auto, 0.088f, 0.34f, V(0.12f, -0.17f, 0.31f), V(0f, 0.016f, 0.693f), V(0.018f, 0.026f, 0.038f), 0.055f, 1.8442f, 184.4216f, 0.051f, 0.275f, -0.372f, false, "CorvaneAR1"),
            Make("merrow_bolt", "MerrowBolt", GunAction.Bolt, 0.082f, 0.34f, V(0.12f, -0.17f, 0.31f), V(0f, 0.03f, 0.695f), V(0.018f, 0.036f, 0.045f), 0.075f, 2.8989f, 289.8859f, 0.058f, 0.262f, -0.45f, false, "VarrowP12"),
            Make("tallis_reach", "TallisReach", GunAction.Bolt, 0.08f, 0.34f, V(0.12f, -0.17f, 0.31f), V(0f, 0.024f, 0.739f), V(0.018f, 0.036f, 0.045f), 0.075f, 2.5244f, 252.4399f, 0.058f, 0.235f, -0.36f, false, "OstrandHorizon"),
            Make("merrow_belt", "MerrowBelt", GunAction.Auto, 0.085f, 0.36f, V(0.13f, -0.18f, 0.32f), V(0f, 0.028f, 0.592f), V(0.0215f, 0.016f, 0.057f), 0.06f, 1.0564f, 51.1519f, 0.05f, 0.245f, -0.356f, false, "VarrowAnvil"),
            Make("corvane_surge", "CorvaneSurge", GunAction.Auto, 0.0885f, 0.34f, V(0.13f, -0.18f, 0.32f), V(0f, 0.024f, 0.539f), V(0.021f, 0.016f, 0.057f), 0.06f, 0.8744f, 42.3408f, 0.05f, 0.245f, -0.342f, true, "VarrowAnvil"),
            Make("ostrand_weight", "OstrandWeight", GunAction.Auto, 0.0965f, 0.34f, V(0.13f, -0.18f, 0.32f), V(0f, 0.03f, 0.654f), V(0.0245f, 0.016f, 0.057f), 0.06f, 0.95f, 46f, 0.05f, 0.245f, -0.378f, true, "VarrowAnvil"),
            Make("tallis_perch", "TallisPerch", GunAction.Auto, 0.077f, 0.34f, V(0.13f, -0.18f, 0.32f), V(0f, 0.016f, 0.609f), V(0.018f, 0.026f, 0.038f), 0.055f, 0.8937f, 43.2749f, 0.044f, 0.255f, -0.362f, true, "CorvaneAR1"),
        };
    }
}
