using Brassfall.Characters;
using Brassfall.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Brassfall.UI
{
    /// <summary>Temporary range HUD: crosshair, ammo and frame rate. Replaced by the real interface in Phase 13.</summary>
    public sealed class RangeHud : MonoBehaviour
    {
        public Shooter Shooter;
        GUIStyle big, small; float smooth = 0.016f;
        void Start() { if (!Application.isBatchMode) Cursor.lockState = CursorLockMode.Locked; }
        void Update()
        {
            smooth = Mathf.Lerp(smooth, Time.unscaledDeltaTime, 0.05f);
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
        }
        void OnGUI()
        {
            float k = Screen.height / 1080f;
            big ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold }; small ??= new GUIStyle(GUI.skin.label);
            big.fontSize = (int)(46 * k); small.fontSize = (int)(18 * k);
            var s = Shooter.State;
            GUI.Label(new Rect(Screen.width - 420 * k, Screen.height - 110 * k, 380 * k, 80 * k), $"{s.Ammo} / {s.Reserve}", big);
            GUI.Label(new Rect(20 * k, 14 * k, 1100 * k, 30 * k), $"{1f / smooth:0} fps    WASD move  Shift sprint  Ctrl crouch/slide  Q/E lean  Mouse shoot and aim  R reload  Esc cursor", small);
            float gap = Mathf.Lerp(26f, 0f, Shooter.Aim01) * k, len = 9f * k, w = 2f * k, cx = Screen.width / 2f, cy = Screen.height / 2f;
            if (Shooter.Aim01 > 0.9f) return;
            foreach (var r in new[] { new Rect(cx - gap - len, cy - w / 2, len, w), new Rect(cx + gap, cy - w / 2, len, w), new Rect(cx - w / 2, cy - gap - len, w, len), new Rect(cx - w / 2, cy + gap, w, len) }) GUI.DrawTexture(r, Texture2D.whiteTexture);
        }
    }
}
