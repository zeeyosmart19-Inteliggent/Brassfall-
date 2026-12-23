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
            QualitySettings.SetQualityLevel(Pick(Environment.GetCommandLineArgs(), PlayerPrefs.GetInt(Key, Default), QualitySettings.names.Length), true);
        }

        public static int Pick(string[] args, int saved, int count)
        {
            int i = Array.IndexOf(args, "-bfPreset");
            int level = i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int asked) ? asked : saved;
            return level >= 0 && level < count ? level : Default;
        }
    }
}
