using UnityEngine;

namespace Brassfall.Core
{
    /// <summary>Player choices kept between sessions.</summary>
    public static class GameOptions
    {
        static bool Get(string k, bool d) => PlayerPrefs.GetInt("bf." + k, d ? 1 : 0) == 1;
        static void Set(string k, bool v) => PlayerPrefs.SetInt("bf." + k, v ? 1 : 0);
        /// <summary>Dollars saved across matches.</summary>
        public static int Bank { get => PlayerPrefs.GetInt("bf.bank", 0); set => PlayerPrefs.SetInt("bf.bank", value); }
        public static string PlayerName { get => PlayerPrefs.GetString("bf.name", "Player"); set => PlayerPrefs.SetString("bf.name", string.IsNullOrWhiteSpace(value) ? "Player" : value); }
        public static bool Blood { get => Get("blood", true); set => Set("blood", value); }
        /// <summary>For players sensitive to flashing light: dim, slower muzzle flashes and no strobing lights.</summary>
        /// <summary>Gentle light, on unless switched off: dim short shot flashes, no explosion light, a dark screen for flash grenades, steady fires.</summary>
        public static bool ReducedFlash { get => Get("reducedFlash", true); set => Set("reducedFlash", value); }
        /// <summary>The picture may lose a little sharpness for a moment so that the game stays at 60 frames a second.</summary>
        public static bool SteadyFrames { get => Get("steadyFrames", true); set => Set("steadyFrames", value); }
        public static bool ReducedShake { get => Get("reducedShake", false); set => Set("reducedShake", value); }
        public static bool InvertY { get => Get("invertY", false); set => Set("invertY", value); }
        public static bool Subtitles { get => Get("subtitles", true); set => Set("subtitles", value); }
        public static bool ToggleAim { get => Get("toggleAim", false); set => Set("toggleAim", value); }
        public static float Music { get => PlayerPrefs.GetFloat("bf.music", 0.5f); set => PlayerPrefs.SetFloat("bf.music", Mathf.Clamp01(value)); }
        public static float TextScale { get => PlayerPrefs.GetFloat("bf.textScale", 1f); set => PlayerPrefs.SetFloat("bf.textScale", Mathf.Clamp(value, 0.8f, 1.4f)); }
        /// <summary>0 normal, 1 red-green safe, 2 blue-yellow safe team colours.</summary>
        public static int Colors { get => PlayerPrefs.GetInt("bf.colors", 0); set => PlayerPrefs.SetInt("bf.colors", ((value % 3) + 3) % 3); }
        public static string Language { get => PlayerPrefs.GetString("bf.language", "en"); set => PlayerPrefs.SetString("bf.language", value); }
        public static float Volume { get => PlayerPrefs.GetFloat("bf.volume", 0.8f); set => PlayerPrefs.SetFloat("bf.volume", Mathf.Clamp01(value)); }
        public static float Sensitivity { get => PlayerPrefs.GetFloat("bf.sensitivity", 1f); set => PlayerPrefs.SetFloat("bf.sensitivity", Mathf.Clamp(value, 0.05f, 10f)); }
        public static float FieldOfView { get => PlayerPrefs.GetFloat("bf.fov", 58f); set => PlayerPrefs.SetFloat("bf.fov", Mathf.Clamp(value, 45f, 75f)); }
    }
}
