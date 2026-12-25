using System;
using UnityEngine;

namespace Brassfall.Sim
{
    [Flags]
    public enum Buttons : uint { None = 0, Jump = 1, Crouch = 2, Prone = 4, Sprint = 8, Walk = 16, LeanLeft = 32, LeanRight = 64, Fire = 128, Aim = 256, Reload = 512, Use = 1024, Swap = 2048, Frag = 4096, Flash = 8192, Smoke = 16384, Place1 = 32768, Place2 = 65536, Place3 = 131072, Place4 = 262144, Place5 = 524288, Places = Place1 | Place2 | Place3 | Place4 | Place5 }

    public enum Stance : byte { Stand, Crouch, Prone }

    /// <summary>One tick of player intent. This is the only thing a client sends to the server.</summary>
    public struct PlayerInput
    {
        public uint Tick;
        public Vector2 Move;
        public float Yaw, Pitch;
        public Buttons Buttons;
        /// <summary>Speed factor of the held weapon. Filled in by the simulation, never trusted from a client. 0 means none.</summary>
        public float Slow;
        public readonly bool Has(Buttons b) => (Buttons & b) != 0;
    }

    /// <summary>Everything movement needs to continue from a tick. Copyable, so it can be predicted and rewound.</summary>
    public struct PlayerState
    {
        public Vector3 Position, Velocity;
        public float Yaw, Pitch, Height, Lean, SlideTime, AirTime;
        public Stance Stance;
        public bool Grounded, JumpHeld, CrouchHeld;
        public readonly Vector3 Eye => Position + Vector3.up * (Height - 0.12f) + Quaternion.Euler(0, Yaw, 0) * Vector3.right * (Lean * 0.35f);
    }

    [Serializable]
    public sealed class MoveConfig
    {
        public float Walk = 1.9f, Run = 4.4f, Sprint = 6.2f, Crouch = 1.6f, Prone = 0.8f;
        /// <summary>Nobody is as fast sideways or backwards as forwards.</summary>
        public float Sideways = 0.85f, Backwards = 0.72f;
        public float GroundAccel = 30f, SprintAccel = 7f, Friction = 7f, AirAccel = 12f, AirSpeed = 4.4f;
        public float Gravity = 18f, JumpHeight = 0.9f, StepHeight = 0.35f, MaxSlope = 48f;
        public float Radius = 0.3f, StandHeight = 1.8f, CrouchHeight = 1.25f, ProneHeight = 0.65f, HeightSpeed = 2.8f, ProneSpeed = 1.8f, RiseSpeed = 1f;
        public float SlideSpeed = 7.2f, SlideDuration = 0.75f, LeanSpeed = 6f;
        public float JumpVelocity => Mathf.Sqrt(2f * Gravity * JumpHeight);
        public float HeightOf(Stance s) => s == Stance.Stand ? StandHeight : s == Stance.Crouch ? CrouchHeight : ProneHeight;
    }

    public struct SweepHit { public float Distance; public Vector3 Normal; }

    /// <summary>The only view of the level that movement has. Tests use a fake, the game uses physics.</summary>
    public interface ICollisionWorld
    {
        /// <summary>Sweeps a standing capsule whose feet are at <paramref name="feet"/>.</summary>
        bool Sweep(Vector3 feet, float radius, float height, Vector3 direction, float distance, out SweepHit hit);
        bool Overlaps(Vector3 feet, float radius, float height);
    }
}
