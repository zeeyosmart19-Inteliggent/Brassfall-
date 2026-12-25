using System;
using UnityEngine;

namespace Brassfall.Core
{
    /// <summary>Every kind of sound that can be switched off by itself.</summary>
    public enum SoundGroup { Music, Gunfire, Explosions, Footsteps, Handling, Hits, Surroundings, Signals, Menu, Voices }

    /// <summary>Which sounds the player wants to hear. Volumes are kept while something is off, so switching it back on sounds as before.</summary>
    public static class SoundGroups
    {
        public static readonly int Count = Enum.GetValues(typeof(SoundGroup)).Length;
        const string All = "bf.sound", Off = "bf.soundOff"; static int off = -1, all = -1;

        /// <summary>Any button or setting was pressed. The menu calls it, the sound code plays the click.</summary>
        public static event Action Clicked; public static void Click() => Clicked?.Invoke();

        /// <summary>Asks for a sound at a place, for code that does not know the sound code: name, place, volume.</summary>
        public static event Action<string, Vector3, float> Asked; public static void Ask(string name, Vector3 at, float volume) => Asked?.Invoke(name, at, volume);

        /// <summary>Plays sounds and checks every switch, see GameAudio. For the "-bfKeys" test run.</summary>
        public static Func<Action<bool, string>, System.Collections.IEnumerator> Test;

        /// <summary>The switch above all others.</summary>
        public static bool Sound { get { if (all < 0) all = PlayerPrefs.GetInt(All, 1); return all == 1; } set { all = value ? 1 : 0; PlayerPrefs.SetInt(All, all); } }
        static int Silent { get { if (off < 0) off = PlayerPrefs.GetInt(Off, 0) & (1 << Count) - 1; return off; } }
        public static bool On(SoundGroup g) => (Silent & 1 << (int)g) == 0;
        public static void Set(SoundGroup g, bool on) { off = on ? Silent & ~(1 << (int)g) : Silent | 1 << (int)g; PlayerPrefs.SetInt(Off, off); }

        /// <summary>The group a sound belongs to, by the name of its clip, or null if nobody has sorted it in.</summary>
        public static SoundGroup? Of(string clip)
        {
            bool Is(params string[] names) { foreach (var n in names) if (clip == n || n[^1] == '_' && clip.StartsWith(n, StringComparison.Ordinal)) return true; return false; }
            if (Is("music_", "sting_")) return SoundGroup.Music; if (Is("shot_", "own_", "far_", "whizz")) return SoundGroup.Gunfire; if (Is("explosion", "explosion_far", "flash_pop", "smoke_hiss", "tinnitus", "burst", "fire_start", "fire_burn", "stun_pop")) return SoundGroup.Explosions;
            if (Is("step_", "land")) return SoundGroup.Footsteps; if (Is("swap", "swap_", "pump", "pump_", "bolt", "bolt_", "mag_", "rack", "rack_", "shell_in", "shell_in_", "dry", "dry_", "throw", "bounce", "brass", "swing", "fire_click")) return SoundGroup.Handling; if (Is("impact_", "hit", "kill", "body_fall", "stab", "clang")) return SoundGroup.Hits;
            if (Is("ambience")) return SoundGroup.Surroundings; if (Is("beep", "planted", "defused", "radio", "sensor_ping")) return SoundGroup.Signals; if (Is("crust", "growl", "howl", "spit")) return SoundGroup.Voices; if (Is("click")) return SoundGroup.Menu; return null;
        }
    }
}
