using System.Collections.Generic;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>Moves the gloved hands with the weapon. The imported pose is a perfect grip, so everything here is an offset from it.</summary>
    public sealed class WeaponArms : MonoBehaviour
    {
        sealed class Joint { public Transform Bone; public Quaternion Rest; public Vector3 Hinge; public int Index; public bool Thumb; }

        public Transform Left, Right, Shell;
        /// <summary>Weapon-space centre of the left wrist, the point the hand turns around.</summary>
        public Vector3 LeftWrist = new(-0.055f, -0.032f, 0.21f);
        /// <summary>Weapon-space rest position of a shell held in the left hand.</summary>
        public Vector3 ShellInHand = new(0.004f, -0.006f, 0.285f);
        readonly List<Joint> joints = new();
        Vector3 leftPos, rightPos; Quaternion leftRot; bool ready;

        public void Init()
        {
            if (ready || Left == null) return;
            ready = true;
            leftPos = Left.localPosition; leftRot = Left.localRotation; rightPos = Right.localPosition;
            var all = Left.GetComponentsInChildren<Transform>();
            foreach (var finger in new[] { "thumb", "index", "middle", "ring", "little" })
            {
                var b = new Transform[3];
                for (int i = 0; i < 3; i++) b[i] = System.Array.Find(all, t => t.name == finger + "_" + (i + 1));
                if (b[2] == null) { Debug.LogError("Hand bone missing: " + finger); continue; }
                var hinge = Vector3.Cross(b[1].position - b[0].position, b[2].position - b[1].position).normalized;
                for (int i = 0; i < 3; i++) joints.Add(new Joint { Bone = b[i], Rest = b[i].localRotation, Hinge = b[i].parent.InverseTransformDirection(hinge), Index = i, Thumb = finger == "thumb" });
            }
            if (Shell != null) Shell.gameObject.SetActive(false);
        }

        /// <param name="pump">How far the pump has travelled back, in metres.</param>
        /// <param name="load">0 = hand on the pump, 1 = hand working at the loading port.</param>
        /// <param name="shell">Progress of the current shell, 0 to 1.</param>
        public void Pose(float pump, float load, float shell)
        {
            Init();
            if (!ready) return;
            load = Mathf.SmoothStep(0f, 1f, load);
            // One shell: reach down to the belt, bring it up under the port, push it forward into the tube.
            Vector3 belt = new(-0.10f, -0.30f, -0.33f), port = new(-0.002f, -0.062f, -0.285f), pushed = new(-0.002f, -0.030f, -0.225f);
            Vector3 offset; float turn;
            if (shell < 0.32f) { float k = Ease(shell / 0.32f); offset = Vector3.Lerp(pushed + Vector3.down * 0.02f, belt, k); turn = k; }
            else if (shell < 0.68f) { float k = Ease((shell - 0.32f) / 0.36f); offset = Vector3.Lerp(belt, port, k); turn = 1f - k; }
            else { float k = Ease(Mathf.Min(1f, (shell - 0.68f) / 0.22f)); offset = Vector3.Lerp(port, pushed, k); turn = 0f; }
            offset = Vector3.Lerp(Vector3.back * pump, offset, load);
            var rot = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(18f, 20f, 26f), turn * load) * Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(-6f, 8f, -10f), load);

            Left.localRotation = rot * leftRot;
            Left.localPosition = LeftWrist + offset + rot * (leftPos - LeftWrist);
            bool held = load > 0.5f && shell > 0.30f && shell < 0.90f;
            if (Shell != null)
            {
                if (Shell.gameObject.activeSelf != held) Shell.gameObject.SetActive(held);
                Shell.localPosition = LeftWrist + offset + rot * (ShellInHand - LeftWrist); Shell.localRotation = rot;
            }
            float open = load * (held ? 0f : 26f * (1f - turn * 0.5f)), close = load * (held ? 14f : 0f);
            foreach (var j in joints)
            {
                float degrees = j.Thumb ? close * 0.5f - open * 0.35f : (close - open) * (j.Index == 0 ? 0.8f : 1f);
                j.Bone.localRotation = Quaternion.AngleAxis(degrees, j.Hinge) * j.Rest;
            }
        }

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
