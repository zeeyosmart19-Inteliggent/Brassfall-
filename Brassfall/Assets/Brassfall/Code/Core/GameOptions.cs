using UnityEngine;

namespace Brassfall.Core
{
    /// <summary>Player choices kept between sessions.</summary>
    public static class GameOptions
    {
        static bool Get(string k, bool d) => PlayerPrefs.GetInt("bf." + k, d ? 1 : 0) == 1;
        static void Set(string k, bool v) => PlayerPrefs.SetInt("bf." + k, v ? 1 : 0);
        public static bool Blood { get => Get("blood", true); set => Set("blood", value); }
        /// <summary>For players sensitive to flashing light: dim, slower muzzle flashes and no strobing lights.</summary>
        public static bool ReducedFlash { get => Get("reducedFlash", false); set => Set("reducedFlash", value); }
        public static float Volume { get => PlayerPrefs.GetFloat("bf.volume", 0.8f); set => PlayerPrefs.SetFloat("bf.volume", Mathf.Clamp01(value)); }
        public static float Sensitivity { get => PlayerPrefs.GetFloat("bf.sensitivity", 1f); set => PlayerPrefs.SetFloat("bf.sensitivity", Mathf.Clamp(value, 0.05f, 10f)); }
        public static float FieldOfView { get => PlayerPrefs.GetFloat("bf.fov", 58f); set => PlayerPrefs.SetFloat("bf.fov", Mathf.Clamp(value, 45f, 75f)); }
    }
}
