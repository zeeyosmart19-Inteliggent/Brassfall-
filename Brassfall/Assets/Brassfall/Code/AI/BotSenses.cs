using Brassfall.Characters;
using UnityEngine;

namespace Brassfall.AI
{
    /// <summary>Sight, hearing and memory. A bot can only ever act on what is written here.</summary>
    public sealed class BotSenses
    {
        public struct Memory
        {
            public bool Known, Visible, HeadOnly; public Vector3 Position, Velocity; public float SeenAt, NotedAt, Exposure, NoticedAt;
        }
        public readonly Memory[] Of; public float LastNoiseAt = -99f; public Vector3 LastNoise; public int Seen { get; private set; } public int Heard { get; private set; }
        /// <summary>Standing still and watching one way in. Whatever shows up right there is noticed sooner.</summary>
        public bool Holding;
        /// <summary>How much faster somebody who waits and watches a doorway notices who walks in.</summary>
        public static float HoldEdge = 1.6f;
        readonly Fighter me; readonly IBotWorld world; readonly BotSkill skill; readonly System.Random rng;
        public BotSenses(Fighter me, IBotWorld world, BotSkill skill, System.Random rng) { this.me = me; this.world = world; this.skill = skill; this.rng = rng; Of = new Memory[32]; }
        public void Forget() { System.Array.Clear(Of, 0, Of.Length); LastNoiseAt = -99f; }

        /// <summary>Ten times a second: which enemies are inside the view cone with a clear line to the head or chest?</summary>
        public void Look(float dt)
        {
            bool blind = world.Now < me.BlindUntil; var forward = me.Aim * Vector3.forward; var eye = me.Eye;
            foreach (var f in world.Fighters)
            {
                if (f.Team == me.Team) continue;
                ref var m = ref Of[f.Id];
                if (!f.Alive) { m = default; continue; }
                bool sees = false, headOnly = false; var to = f.Chest - eye; float d = to.magnitude;
                if (!blind && d < 90f && (Vector3.Angle(forward, to) < skill.ViewAngle * 0.5f || d < 1.4f))
                {
                    if (world.Clear(eye, f.Chest)) sees = true; else if (world.Clear(eye, f.Eye)) sees = headOnly = true;
                }
                if (!sees) { m.Visible = false; m.Exposure = Mathf.Max(0f, m.Exposure - dt * 0.7f); continue; }
                // Far, still and off-centre enemies take longer to notice.
                float angle = Vector3.Angle(forward, to), ease = Mathf.Lerp(1.25f, 0.55f, Mathf.InverseLerp(8f, 60f, d)) * Mathf.Lerp(1.15f, 0.6f, angle / (skill.ViewAngle * 0.5f)) * (f.State.Velocity.sqrMagnitude > 1f ? 1.15f : 0.85f) * (headOnly ? 0.7f : 1f) * (Holding && angle < 20f ? HoldEdge : 1f);
                m.Exposure += dt * ease;
                if (m.Exposure < skill.Reaction && !(m.Known && world.Now - m.SeenAt < 1.5f)) continue;
                if (!m.Visible) { m.NoticedAt = world.Now; Seen++; }
                m.Visible = true; m.Known = true; m.HeadOnly = headOnly; m.Position = f.State.Position; m.Velocity = f.State.Velocity; m.SeenAt = m.NotedAt = world.Now; m.Exposure = Mathf.Min(m.Exposure, skill.Reaction + 0.6f);
            }
        }

        /// <summary>A sound reaches the bot. The remembered place is a guess that gets worse with distance.</summary>
        public void Hear(Vector3 at, float radius, int source)
        {
            float d = Vector3.Distance(at, me.Eye), reach = radius * skill.Hearing; if (d > reach || !me.Alive) return;
            float miss = Mathf.Lerp(0.4f, 6f, d / Mathf.Max(reach, 1f)); var guess = at + new Vector3(((float)rng.NextDouble() - 0.5f) * miss, 0f, ((float)rng.NextDouble() - 0.5f) * miss);
            LastNoise = guess; LastNoiseAt = world.Now; Heard++;
            ref var m = ref Of[source]; if (m.Visible || (m.Known && world.Now - m.SeenAt < 0.8f)) return;
            m.Known = true; m.Position = guess; m.Velocity = Vector3.zero; m.NotedAt = world.Now;
        }

        /// <summary>A teammate called out an enemy.</summary>
        public void Told(int enemy, Vector3 at) { ref var m = ref Of[enemy]; if (m.Visible || world.Now - m.NotedAt < 1f) return; m.Known = true; m.Position = at; m.Velocity = Vector3.zero; m.NotedAt = world.Now; }

        public int Best(Vector3 from, bool visible, float maxAge)
        {
            int best = -1; float score = float.MaxValue;
            for (int i = 0; i < Of.Length; i++)
            {
                ref var m = ref Of[i]; if (!m.Known || m.Visible != visible || world.Now - m.NotedAt > maxAge) continue;
                float s = Vector3.Distance(from, m.Position) + (world.Now - m.NotedAt) * 3f; if (s < score) { score = s; best = i; }
            }
            return best;
        }
    }
}
