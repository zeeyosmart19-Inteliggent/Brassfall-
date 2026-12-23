using System.Collections.Generic;
using UnityEngine;

namespace Brassfall.Core
{
    /// <summary>Translations. The English text is the key, so a missing line still reads correctly.</summary>
    public static class L
    {
        static Dictionary<string, string[]> rows; static string[] codes = { "en" }, labels = { "English" }; static int column; static string loaded;
        public static IReadOnlyList<string> Codes { get { Load(); return codes; } }
        public static IReadOnlyList<string> Labels { get { Load(); return labels; } }
        public static IEnumerable<string> Keys { get { Load(); return rows.Keys; } }

        static void Load()
        {
            if (rows == null)
            {
                rows = new Dictionary<string, string[]>(); var file = Resources.Load<TextAsset>("Strings"); if (file == null) return; int n = 0;
                foreach (var line in file.text.Split('\n')) { if (line.Trim().Length == 0) continue; var c = line.TrimEnd('\r').Split('|'); if (n == 0) codes = c; else if (n == 1) labels = c; else rows[c[0]] = c; n++; }
            }
            if (loaded == GameOptions.Language) return; loaded = GameOptions.Language; column = Mathf.Max(0, System.Array.IndexOf(codes, loaded));
        }
        public static string T(string key) { Load(); return rows.TryGetValue(key, out var r) && column < r.Length && r[column].Length > 0 ? r[column] : key; }
        public static string In(string key, int language) { Load(); return rows.TryGetValue(key, out var r) && language < r.Length ? r[language] : null; }
    }
}
