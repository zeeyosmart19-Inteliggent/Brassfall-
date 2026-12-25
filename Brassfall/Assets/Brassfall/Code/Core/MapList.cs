using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Brassfall.Core
{
    /// <summary>Every map that can be picked. The place in this list is what travels over the network, so only add at the end.</summary>
    public static class MapList
    {
        public readonly struct Entry { public readonly string Scene, Name; public readonly float Hold; public Entry(string scene, string name, float hold) { Scene = scene; Name = name; Hold = hold; } }
        // Hold: where bots wait when they defend a site in Breach Charge, metres from it towards their own end. Below zero they meet the attack in front of it. Set by trials so that both sides win about half.
        public static readonly Entry[] All = { new("DrydockNine", "Drydock Nine", -8f), new("KilnStreet", "Kiln Street", -10f), new("Line6Terminus", "Line 6 Terminus", -9f), new("ColdLedger", "Cold Ledger", -5f), new("TurbineHall", "Turbine Hall", -3f), new("RedQuarry", "Red Quarry", -5f), new("MonsoonMarket", "Monsoon Market", 2f), new("Sanatorium", "Sanatorium", -8f), new("FernwoodVale", "Fernwood Vale", -6f), new("FrostpinePass", "Frostpine Pass", -6f) };
        const string Key = "bf.map";
        /// <summary>The map that is open.</summary>
        public static int Now { get { int i = Find(SceneManager.GetActiveScene().name); return i >= 0 ? i : now; } set => now = value; }
        static int now;
        /// <summary>The map picked in the menu.</summary>
        public static int Chosen { get => Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, All.Length - 1); set => PlayerPrefs.SetInt(Key, (value % All.Length + All.Length) % All.Length); }
        public static int Find(string scene) => Array.FindIndex(All, e => e.Scene == scene);
        public static bool Open(int map) => map == Now;
        public static void Load(int map) { Time.timeScale = 1f; AudioListener.pause = false; SceneManager.LoadScene(All[Mathf.Clamp(map, 0, All.Length - 1)].Scene); }
    }
}
