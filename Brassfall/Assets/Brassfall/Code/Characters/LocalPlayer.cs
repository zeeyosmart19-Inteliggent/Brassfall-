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
        PlayerState previous;
        ICollisionWorld world;
        float yaw, pitch, accumulator;
        uint tick;
        public event System.Action<PlayerInput, float> Ticked;
        /// <summary>Scripted input for automatic test runs. Replaces mouse and keyboard while set.</summary>
        public System.Func<PlayerInput> Script;

        void Awake()
        {
            world = new PhysicsCollisionWorld(World);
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
                State = PlayerSim.Step(State, input, GameInfo.TickDelta, Config, world);
                Ticked?.Invoke(input, GameInfo.TickDelta);
            }
            float a = accumulator / GameInfo.TickDelta;
            transform.position = Vector3.Lerp(previous.Position, State.Position, a);
            if (View != null) View.SetPositionAndRotation(Vector3.Lerp(previous.Eye, State.Eye, a), Quaternion.Euler(pitch, yaw, -8f * Mathf.Lerp(previous.Lean, State.Lean, a)));
        }

        public void AddRecoil(Vector2 degrees) { yaw += degrees.x; pitch = Mathf.Clamp(pitch - degrees.y, -89f, 89f); }

        PlayerInput Read(float dt)
        {
            var i = new PlayerInput();
            if (Script != null) { i = Script(); yaw = i.Yaw; pitch = i.Pitch; return i; }
            var k = Keyboard.current; var m = Mouse.current; var g = Gamepad.current;
            Vector2 look = Vector2.zero;
            void Set(bool on, Buttons b) { if (on) i.Buttons |= b; }
            if (k != null)
            {
                i.Move = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
                Set(k.spaceKey.isPressed, Buttons.Jump); Set(k.leftCtrlKey.isPressed, Buttons.Crouch); Set(k.zKey.isPressed, Buttons.Prone); Set(k.leftShiftKey.isPressed, Buttons.Sprint);
                Set(k.leftAltKey.isPressed, Buttons.Walk); Set(k.qKey.isPressed, Buttons.LeanLeft); Set(k.eKey.isPressed, Buttons.LeanRight); Set(k.rKey.isPressed, Buttons.Reload); Set(k.fKey.isPressed, Buttons.Use);
            }
            if (m != null) { look += m.delta.ReadValue() * Look.MouseDegreesPerCount; Set(m.leftButton.isPressed, Buttons.Fire); Set(m.rightButton.isPressed, Buttons.Aim); }
            if (g != null)
            {
                var stick = g.rightStick.ReadValue();
                look += stick * (stick.magnitude * Look.PadDegreesPerSecond * dt);
                if (g.leftStick.ReadValue().sqrMagnitude > 0.02f) i.Move = g.leftStick.ReadValue();
                Set(g.buttonSouth.isPressed, Buttons.Jump); Set(g.buttonEast.isPressed, Buttons.Crouch); Set(g.leftStickButton.isPressed, Buttons.Sprint); Set(g.buttonWest.isPressed, Buttons.Reload);
                Set(g.rightTrigger.ReadValue() > 0.4f, Buttons.Fire); Set(g.leftTrigger.ReadValue() > 0.4f, Buttons.Aim);
            }
            if (i.Has(Buttons.Aim)) look *= Look.AimScale;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y * (Look.InvertY ? -1f : 1f), -89f, 89f);
            i.Yaw = yaw; i.Pitch = pitch;
            return i;
        }
    }
}
