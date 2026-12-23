using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Brassfall.Editor
{
    /// <summary>Runs several editor methods in one Unity launch. Batch: -executeMethod Brassfall.Editor.Batch.Run -bfSteps "WeaponImport.HeroScene,Capture.Run"</summary>
    public static class Batch
    {
        static readonly Queue<string> steps = new(); static bool many; static int worst; static string current; static double started;
        /// <summary>A step that needs several editor frames sets this. It returns true once the work is finished.</summary>
        public static Func<bool> Waiting;

        public static void Exit(int code) { worst = Mathf.Max(worst, code); if (!many && Application.isBatchMode) EditorApplication.Exit(code); }

        public static void Run()
        {
            many = true;
            foreach (var s in Capture.Arg("-bfSteps", "").Split(',', StringSplitOptions.RemoveEmptyEntries)) steps.Enqueue(s);
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            try { if (Waiting != null) { if (!Waiting()) return; Waiting = null; } } catch (Exception e) { Debug.LogException(e); worst = 3; Waiting = null; }
            if (current != null) Debug.Log($"BATCH_OK {current} code={worst} {EditorApplication.timeSinceStartup - started:F0}s");
            current = null;
            if (worst != 0 || steps.Count == 0) { EditorApplication.update -= Tick; many = false; EditorApplication.Exit(worst); return; }
            current = steps.Dequeue(); started = EditorApplication.timeSinceStartup; int dot = current.LastIndexOf('.');
            var method = Type.GetType("Brassfall.Editor." + current[..dot])?.GetMethod(current[(dot + 1)..], Type.EmptyTypes);
            if (method == null) { Debug.LogError("BATCH_MISSING " + current); worst = 5; return; }
            try { method.Invoke(null, null); } catch (Exception e) { Debug.LogException(e.InnerException ?? e); worst = 3; }
        }
    }
}
