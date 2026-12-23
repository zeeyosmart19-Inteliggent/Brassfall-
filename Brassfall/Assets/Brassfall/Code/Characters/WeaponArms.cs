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
        Vector3 leftPos, rightPos, palm, fingertip; Quaternion leftRot, rightRot; bool ready;

        public void Init()
        {
            if (ready || Left == null) return;
            ready = true;
            leftPos = Left.localPosition; leftRot = Left.localRotation; rightPos = Right.localPosition; rightRot = Right.localRotation;
            var all = Left.GetComponentsInChildren<Transform>();
            foreach (var finger in new[] { "thumb", "index", "middle", "ring", "little" })
            {
                var b = new Transform[3];
                for (int i = 0; i < 3; i++) b[i] = System.Array.Find(all, t => t.name == finger + "_" + (i + 1));
                if (b[2] == null) { Debug.LogError("Hand bone missing: " + finger); continue; }
                var hinge = Vector3.Cross(b[1].position - b[0].position, b[2].position - b[1].position).normalized;
                for (int i = 0; i < 3; i++) joints.Add(new Joint { Bone = b[i], Rest = b[i].localRotation, Hinge = b[i].parent.InverseTransformDirection(hinge), Index = i, Thumb = finger == "thumb" });
            }
            var middle = System.Array.Find(all, x => x.name == "middle_1"); if (middle != null) palm = transform.InverseTransformPoint(middle.position); var right = System.Array.Find(Right.GetComponentsInChildren<Transform>(), x => x.name == "index_2"); if (right != null) fingertip = transform.InverseTransformPoint(right.position);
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

        /// <summary>Swaps a box magazine: take hold, pull it out, fetch a fresh one from the belt, push it in, and work the action if the gun was empty.</summary>
        public void PoseMagazine(float t, bool empty, Vector3 magazineBase, Vector3 charge, out Vector3 magazine, out float action)
        {
            Init(); magazine = default; action = 0f; if (!ready) return;
            Vector3 grab = magazineBase - palm + new Vector3(-0.004f, -0.016f, 0f), belt = grab + new Vector3(-0.10f, -0.36f, -0.20f), below = grab + new Vector3(0f, -0.11f, -0.015f), rack = charge - palm + new Vector3(-0.03f, 0.01f, 0f), offset; float turn = 0f;
            if (t <= 0f) offset = default;
            else if (t < 0.15f) offset = Vector3.Lerp(default, grab, Ease(t / 0.15f));
            else if (t < 0.21f) offset = grab;
            else if (t < 0.29f) offset = Vector3.Lerp(grab, below, Ease((t - 0.21f) / 0.08f));
            else if (t < 0.40f) { float k = Ease((t - 0.29f) / 0.11f); offset = Vector3.Lerp(below, belt, k); turn = k; }
            else if (t < 0.47f) { offset = belt; turn = 1f; }
            else if (t < 0.62f) { float k = Ease((t - 0.47f) / 0.15f); offset = Vector3.Lerp(belt, below, k); turn = 1f - k; }
            else if (t < 0.69f) offset = Vector3.Lerp(below, grab, Ease((t - 0.62f) / 0.07f));
            else if (t < 0.74f) offset = grab;
            else if (!empty) offset = Vector3.Lerp(grab, default, Ease((t - 0.74f) / 0.22f));
            else if (t < 0.83f) offset = Vector3.Lerp(grab, rack, Ease((t - 0.74f) / 0.09f));
            else if (t < 0.88f) { action = Ease((t - 0.83f) / 0.05f); offset = rack + Vector3.back * (0.05f * action); }
            else { action = 1f - Mathf.Clamp01((t - 0.88f) * 40f); offset = Vector3.Lerp(rack + Vector3.back * 0.05f, default, Ease((t - 0.88f) / 0.12f)); }
            if (t is > 0.21f and < 0.69f) magazine = offset - grab;
            var rot = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(14f, 12f, 18f), turn); Left.localRotation = rot * leftRot; Left.localPosition = LeftWrist + offset + rot * (leftPos - LeftWrist);
            float open = t is > 0f and < 1f ? 16f * Mathf.Clamp01(Mathf.Min(t, 1f - t) * 9f) : 0f; foreach (var j in joints) j.Bone.localRotation = Quaternion.AngleAxis(-open * (j.Thumb ? 0.4f : 1f), j.Hinge) * j.Rest;
        }

        /// <summary>Takes the right hand off the grip to lift and pull a bolt handle.</summary>
        public void ReachRight(Vector3 knob, float reach, float back)
        {
            Init(); if (!ready) return; var turn = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(-16f, -8f, 24f), reach); var to = (knob + new Vector3(0.012f, 0.03f, 0f) - fingertip) * reach + Vector3.back * back;
            Right.localRotation = turn * rightRot; Right.localPosition = fingertip + to + turn * (rightPos - fingertip);
        }

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
