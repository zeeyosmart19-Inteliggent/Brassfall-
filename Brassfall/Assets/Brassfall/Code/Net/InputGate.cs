using System.Collections.Generic;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Net
{
    /// <summary>Holds a guest's inputs and hands out at most as many ticks as real time has passed, so sending faster never makes anyone faster.</summary>
    public sealed class InputGate
    {
        const float Most = 8f; const int Room = 64; const uint Ahead = 600;
        readonly SortedDictionary<uint, PlayerInput> queue = new(); float credit = 2f; double silent;
        /// <summary>The newest tick that was used.</summary>
        public uint Last { get; private set; }
        public int Waiting => queue.Count;

        public void Add(uint tick, PlayerInput input)
        {
            if (tick <= Last || tick > Last + Ahead && Last != 0 || queue.Count > Room) return; input.Tick = tick; queue[tick] = input;
        }

        /// <summary>Called once per tick of the host. Fills in what to play now and returns how many ticks that is.</summary>
        public int Take(PlayerInput[] into, float yaw, float pitch, float dt)
        {
            credit = Mathf.Min(Most, credit + 1f); int n = 0;
            if (queue.Count == 0)
            {
                // Someone whose connection is gone stands still, but still falls and can be shot.
                silent += dt; if (silent > 0.5 && credit >= 1f) { credit -= 1f; into[n++] = new PlayerInput { Yaw = yaw, Pitch = pitch }; } return n;
            }
            silent = 0; int most = queue.Count > 3 ? 2 : 1;
            while (n < most && credit >= 1f && queue.Count > 0)
            {
                uint tick; PlayerInput input; using (var e = queue.GetEnumerator()) { e.MoveNext(); tick = e.Current.Key; input = e.Current.Value; }
                queue.Remove(tick); Last = tick; credit -= 1f; into[n++] = input;
            }
            return n;
        }
    }
}
