using System;
using System.Diagnostics;
using System.Threading;
using UnityEngine.LowLevel;

namespace Brassfall.UI
{
    /// <summary>Starts a frame every 1/60 second. The engine's own timer (Application.targetFrameRate) keeps to a fixed beat: a frame that needs 17 ms waits for the next beat and is shown after 33 (measured).
    /// This one starts a late frame at once and catches up in the next, so a small delay stays small.</summary>
    public sealed class FramePace
    {
        /// <summary>One frame, and how much of a delay is caught up at most. The rest is forgotten, so that no burst of frames follows a long stop.</summary>
        public const double Beat = 1.0 / 60.0, Debt = 0.008;
        public static bool On; static readonly FramePace clock = new(); static bool there; double due;

        /// <summary>When the next frame may start if it is "now" and the frame before was due at the time noted. All in seconds.</summary>
        public double Next(double now)
        {
            double at = due + Beat; if (at < now - Debt) at = now - Debt; if (at > now + Beat) at = now + Beat; due = at; return Math.Max(at, now);
        }

        /// <summary>Puts the wait at the very start of the frame, before the engine reads its clock and the keys, so that the keys are as fresh as they can be.</summary>
        public static void Install()
        {
            if (there) return; there = true; var loop = PlayerLoop.GetCurrentPlayerLoop(); var parts = new PlayerLoopSystem[loop.subSystemList.Length + 1]; parts[0] = new PlayerLoopSystem { type = typeof(FramePace), updateDelegate = Wait }; loop.subSystemList.CopyTo(parts, 1); loop.subSystemList = parts; PlayerLoop.SetPlayerLoop(loop);
        }
        static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        static void Wait()
        {
            if (!On) return; double until = clock.Next(Now);
            while (true) { double left = until - Now; if (left <= 0) return; if (left > 0.0025) Thread.Sleep(1); else Thread.SpinWait(60); }
        }
    }
}
