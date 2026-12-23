using System;
using UnityEngine;

namespace Brassfall.Core
{
    /// <summary>Starts every build on the player's saved preset, or on High the first time. "-bfPreset 0..3" overrides it for tests.</summary>
    public static class QualityBoot
    {
        public const string Key = "bf.preset";
        public const int Default = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            if (Application.isEditor) return;
            QualitySettings.activeQualityLevelChanged += (_, _) => Fit();
            QualitySettings.SetQualityLevel(Pick(Environment.GetCommandLineArgs(), PlayerPrefs.GetInt(Key, Default), QualitySettings.names.Length), true);
            Fit();
        }

        static void Fit() { var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-bfTextures"); QualitySettings.streamingMipmapsMemoryBudget = i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], out float asked) ? asked : TextureRoom(SystemInfo.systemMemorySize); }
        /// <summary>Megabytes that surfaces may fill. On a Mac the graphics share the memory with everything else that is open.</summary>
        public static float TextureRoom(int systemMegabytes) => Mathf.Clamp(systemMegabytes * 0.15f, 1536f, 6144f);

        public static int Pick(string[] args, int saved, int count)
        {
            int i = Array.IndexOf(args, "-bfPreset");
            int level = i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int asked) ? asked : saved;
            return level >= 0 && level < count ? level : Default;
        }
    }
}
