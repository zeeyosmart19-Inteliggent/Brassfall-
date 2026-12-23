using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Brassfall.Editor
{
    /// <summary>Hands the soldiers' skeleton to ArtSource/Motion, where recorded human motion is fitted to it.</summary>
    public static class MotionImport
    {
        /// <summary>Writes where every bone sits in the rest pose. Metres, feet on the ground, looking along +Z.</summary>
        public static void DumpRest()
        {
            var o = new StringBuilder("{"); string N(float v) => v.ToString("F5", CultureInfo.InvariantCulture); bool first = true;
            foreach (var team in SoldierImport.Teams)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SoldierImport.Dir + team + ".prefab")); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); if (!first) o.Append(','); first = false; o.Append($"\n\"{team}\":{{");
                o.Append(string.Join(",", g.transform.Find("Model").GetComponentsInChildren<Transform>().Where(t => t.GetComponent<Renderer>() == null).Select(t => $"\n \"{t.name}\":[{N(t.position.x)},{N(t.position.y)},{N(t.position.z)}]"))); o.Append('}'); UnityEngine.Object.DestroyImmediate(g);
            }
            string path = Path.GetFullPath("../ArtSource/Motion/soldier_rest.json"); File.WriteAllText(path, o.Append("\n}\n").ToString()); Debug.Log("REST_OK " + path); Batch.Exit(0);
        }
    }
}
