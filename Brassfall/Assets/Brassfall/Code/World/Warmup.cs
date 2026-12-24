using System;
using System.Reflection;
using UnityEngine;

namespace Brassfall.World
{
    /// <summary>Translates the game's code to machine code while the first map loads. Otherwise that happens at the first shot or the first death, and the picture stops for a moment.</summary>
    public static class Warmup
    {
        static readonly string[] libraries = { "Brassfall.", "Unity.TextMeshPro", "UnityEngine.UI" };

        public static void Run()
        {
            float began = Time.realtimeSinceStartup; int done = 0, left = 0; const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (var library in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!Array.Exists(libraries, l => library.GetName().Name.StartsWith(l, StringComparison.Ordinal))) continue;
                Type[] types; try { types = library.GetTypes(); } catch (ReflectionTypeLoadException e) { types = Array.FindAll(e.Types, t => t != null); }
                foreach (var type in types)
                {
                    if (type.ContainsGenericParameters || type.IsInterface) continue;
                    foreach (var m in type.GetMethods(all)) Ready(m, ref done, ref left); foreach (var m in type.GetConstructors(all)) if (!m.IsStatic) Ready(m, ref done, ref left);
                }
            }
            Debug.Log($"WARMUP {done} methods, {left} skipped, {(Time.realtimeSinceStartup - began) * 1000f:F0} ms");
        }

        static void Ready(MethodBase m, ref int done, ref int left)
        {
            if (m.IsAbstract || m.ContainsGenericParameters || (m.GetMethodImplementationFlags() & (MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime)) != 0 || (m.Attributes & MethodAttributes.PinvokeImpl) != 0) { left++; return; }
            try { m.MethodHandle.GetFunctionPointer(); done++; } catch (Exception) { left++; }
        }
    }
}
