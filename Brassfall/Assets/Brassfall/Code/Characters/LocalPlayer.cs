using Brassfall.Core;
using Brassfall.Sim;
using Brassfall.World;
using UnityEngine;
using UnityEngine.InputSystem;
using PlayerInput = Brassfall.Sim.PlayerInput;

namespace Brassfall.Characters
{
    [System.Serializable]
    public sealed class LookSettings { public float MouseDegreesPerCount = 0.06f, PadDegreesPerSecond = 220f, AimScale = 0.7f; public bool InvertY; }

    /// <summary>Reads devices, advances the simulation at a fixed tick and smooths the camera between ticks.</summary>
    public sealed class LocalPlayer : MonoBehaviour
    {
        public MoveConfig Config = new();
        public LookSettings Look = new();
        public Transform View;
        public LayerMask World = 1;
        [System.NonSerialized] public PlayerState State;
        /// <summary>Holds the player in place while buying or in a menu. Looking around still works.</summary>
        [System.NonSerialized] public bool Locked, Menu;
        Shooter guns;
        PlayerState previous;
        ICollisionWorld world;
        float yaw, pitch, accumulator; bool aimOn;
        uint tick;
        public event System.Action<PlayerInput, float> Ticked;
        /// <summary>Scripted input for automatic test runs. Replaces mouse and keyboard while set.</summary>
        public System.Func<PlayerInput> Script;
        /// <summary>Rounds input to what fits in a packet, so host and player calculate with the same numbers.</summary>
        public System.Func<PlayerInput, PlayerInput> Filter;
        Vector3 slip;

        void Awake()
        {
            world = new PhysicsCollisionWorld(World); guns = GetComponent<Shooter>();
            yaw = transform.eulerAngles.y;
            State = new PlayerState { Position = transform.position, Height = Config.StandHeight, Yaw = yaw };
            previous = State;
        }

        void Update()
        {
            var input = Read(Time.unscaledDeltaTime);
            accumulator = Mathf.Min(accumulator + Time.deltaTime, 0.25f);
            while (accumulator >= GameInfo.TickDelta)
            {
                accumulator -= GameInfo.TickDelta;
                previous = State;
                input.Tick = ++tick;
                input.Slow = (guns != null ? guns.Info.MoveScale : 1f) * Load;
                if (Locked) { input.Move = Vector2.zero; input.Buttons = 0; }
                if (Filter != null) input = Filter(input);
                State = PlayerSim.Step(State, input, GameInfo.TickDelta, Config, world);
                Ticked?.Invoke(input, GameInfo.TickDelta);
            }
            float a = accumulator / GameInfo.TickDelta;
            slip *= Mathf.Exp(-14f * Time.deltaTime); transform.position = Vector3.Lerp(previous.Position, State.Position, a) + slip;
            if (View != null) View.SetPositionAndRotation(Vector3.Lerp(previous.Eye, State.Eye, a) + slip, Quaternion.Euler(pitch, yaw, -8f * Mathf.Lerp(previous.Lean, State.Lean, a)));
        }

        public void Place(Vector3 at, float turn)
        {
            yaw = turn; pitch = 0f; accumulator = 0f; State = new PlayerState { Position = at, Height = Config.StandHeight, Yaw = turn, Grounded = true }; previous = State; transform.position = at;
        }

        /// <summary>The host put me somewhere slightly different. Small steps are blended so the view never jerks.</summary>
        /// <summary>1, or less while carrying something heavy.</summary>
        [System.NonSerialized] public float Load = 1f, Drowsy;
        public void Correct(PlayerState s) { var d = State.Position - s.Position; State = s; previous.Position -= d; if (d.sqrMagnitude < 2f) slip += d; else { slip = Vector3.zero; previous = s; } }

        public void AddRecoil(Vector2 degrees) { yaw += degrees.x; pitch = Mathf.Clamp(pitch - degrees.y, -89f, 89f); }

        PlayerInput Read(float dt)
        {
            var i = new PlayerInput();
            if (Script != null) { i = Script(); yaw = i.Yaw; pitch = i.Pitch; return i; }
            var m = Mouse.current; var g = Gamepad.current;
            Vector2 look = Vector2.zero; if (Menu) { i.Yaw = yaw; i.Pitch = pitch; return i; }
            void Set(bool on, Buttons b) { if (on) i.Buttons |= b; }
            int On(Act a) => Bindings.Held(a) ? 1 : 0; void Map(Act a, Buttons b) => Set(Bindings.Held(a), b);
            i.Move = new Vector2(On(Act.Right) - On(Act.Left), On(Act.Forward) - On(Act.Backward));
            Map(Act.Jump, Buttons.Jump); Map(Act.Crouch, Buttons.Crouch); Map(Act.Prone, Buttons.Prone); Map(Act.Sprint, Buttons.Sprint); Map(Act.Walk, Buttons.Walk); Map(Act.LeanLeft, Buttons.LeanLeft); Map(Act.LeanRight, Buttons.LeanRight); Map(Act.Reload, Buttons.Reload); Map(Act.Use, Buttons.Use); Map(Act.Frag, Buttons.Frag); Map(Act.Flash, Buttons.Flash); Map(Act.Smoke, Buttons.Smoke); Map(Act.Fire, Buttons.Fire);
            Map(Act.Swap, Buttons.Swap); Map(Act.First, Buttons.Place1); Map(Act.Second, Buttons.Place2); Map(Act.Third, Buttons.Place3); Map(Act.Fourth, Buttons.Place4); Map(Act.Fifth, Buttons.Place5);
            if (GameOptions.ToggleAim) { if (Bindings.Pressed(Act.Aim)) aimOn = !aimOn; Set(aimOn, Buttons.Aim); } else Map(Act.Aim, Buttons.Aim);
            if (m != null) look += m.delta.ReadValue() * (Look.MouseDegreesPerCount * GameOptions.Sensitivity);
            if (g != null)
            {
                var stick = g.rightStick.ReadValue();
                look += stick * (stick.magnitude * Look.PadDegreesPerSecond * dt);
                if (g.leftStick.ReadValue().sqrMagnitude > 0.02f) i.Move = g.leftStick.ReadValue();
                Set(g.buttonSouth.isPressed, Buttons.Jump); Set(g.buttonEast.isPressed, Buttons.Crouch); Set(g.leftStickButton.isPressed, Buttons.Sprint); Set(g.buttonWest.isPressed, Buttons.Reload); Set(g.buttonNorth.isPressed, Buttons.Swap); Set(g.rightShoulder.isPressed, Buttons.Frag); Set(g.dpad.left.isPressed, Buttons.Flash); Set(g.dpad.right.isPressed, Buttons.Smoke); Set(g.dpad.down.isPressed, Buttons.Use); Set(g.leftShoulder.isPressed, Buttons.LeanLeft);
                Set(g.rightTrigger.ReadValue() > 0.4f, Buttons.Fire); Set(g.leftTrigger.ReadValue() > 0.4f, Buttons.Aim);
            }
            if (Drowsy > 0f) look *= 1f - 0.6f * Drowsy;
            if (i.Has(Buttons.Aim)) look *= guns != null ? Look.AimScale / Mathf.Max(1f, guns.Info.Zoom * 0.8f) : Look.AimScale;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y * (Look.InvertY || GameOptions.InvertY ? -1f : 1f), -89f, 89f);
            i.Yaw = yaw; i.Pitch = pitch;
            return i;
        }
    }
}
