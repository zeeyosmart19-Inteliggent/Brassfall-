using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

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

        /// <summary>The first time a surface is drawn, the graphics chip needs its own program for it, which can stop the picture for half a second. "-bfTrace file" writes down every program a session needs; Pictures() prepares the list that ships with the game while the map loads.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Trace()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-bfTrace"); if (i < 0 || i + 1 >= a.Length || Application.isBatchMode) return; string file = a[i + 1];
            var list = new GraphicsStateCollection(); if (File.Exists(file)) list.LoadFromFile(file); int before = list.totalGraphicsStateCount; list.BeginTrace(); Application.quitting += () => { list.EndTrace(); bool saved = list.SaveToFile(file); Debug.Log($"TRACE saved={saved} {list.variantCount} shaders, {list.totalGraphicsStateCount} states, {list.totalGraphicsStateCount - before} new"); };
        }

        static GraphicsStateCollection[] lists;
        public static void Pictures()
        {
            if (Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), "-bfNoWarmup") >= 0) return;
            lists = Array.FindAll(Resources.LoadAll<GraphicsStateCollection>("Pipelines"), l => l.graphicsDeviceType == SystemInfo.graphicsDeviceType); foreach (var l in lists) { l.WarmUp(); Debug.Log($"WARMUP pictures: {l.totalGraphicsStateCount} states of {l.variantCount} shaders"); }
        }
        /// <summary>How many of the prepared programs are ready, for the log.</summary>
        public static string State { get { int done = 0, all = 0; if (lists != null) foreach (var l in lists) { done += l.completedWarmupCount; all += l.totalGraphicsStateCount; } return $"{done}/{all}"; } }

        static void Ready(MethodBase m, ref int done, ref int left)
        {
            if (m.IsAbstract || m.ContainsGenericParameters || (m.GetMethodImplementationFlags() & (MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime)) != 0 || (m.Attributes & MethodAttributes.PinvokeImpl) != 0) { left++; return; }
            try { m.MethodHandle.GetFunctionPointer(); done++; } catch (Exception) { left++; }
        }
    }
}
