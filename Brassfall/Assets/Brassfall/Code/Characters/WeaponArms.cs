using System.Collections.Generic;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>Your own gloved hands and forearms on the gun. The imported pose is a perfect grip. Loading and throwing are the same recordings the soldiers use.</summary>
    public sealed class WeaponArms : MonoBehaviour
    {
        sealed class Joint { public Transform Bone; public Quaternion Rest; public Vector3 Hinge; public float Bent; public bool Thumb, Right, Index; }
        /// <summary>One arm at rest, seen from the gun: Look = along the fingers with the palm up, Way = from the wrist to the elbow.</summary>
        sealed class Arm { public Transform Holder, Fore; public Vector3 At, Wrist, Way; public Quaternion Turn, ForeTurn, Look; }

        public Transform Left, Right, Shell;
        readonly List<Joint> joints = new(); Arm left, right; Vector3 fingertip, wrist; Quaternion look; bool ready, known;
        /// <summary>Where the hand touches a magazine, and what its fingertips touch, seen from the wrist.</summary>
        static readonly Vector3 Palm = new(0f, 0.034f, 0.088f), Tips = new(0f, 0.034f, 0.108f);

        /// <summary>While you aim: the way from the right wrist to the elbow as the eye sees it, how far the wrist may bend for it (radians), and how thin the sleeve gets.</summary>
        public static Vector3 AimElbow = new(0.30f, -0.65f, -0.70f); public static float AimBend = 0.8f, AimSlim = 0.2f;
        public float WristBend { get; private set; }
        /// <summary>How far the right hand rolls around a straight stock while you aim, in degrees. There the hand lies on top, and without this the wrist would have to fold.</summary>
        public static float StockRoll = 42f, PistolRoll = 30f, PistolBend = 0.55f; Vector3 neck;

        public void Init()
        {
            if (ready || Left == null) return; ready = true; left = Find(Left); right = Find(Right); wrist = left.Wrist; look = left.Look;
            foreach (var root in new[] { Left, Right }) foreach (var finger in new[] { "thumb", "index", "middle", "ring", "little" })
            {
                var b = new Transform[3]; for (int i = 0; i < 3; i++) b[i] = Bone(root, finger + "_" + (i + 1)); if (b[2] == null) { Debug.LogError("Hand bone missing: " + finger); continue; }
                var hinge = Vector3.Cross(b[1].position - b[0].position, b[2].position - b[1].position).normalized; for (int i = 0; i < 3; i++) joints.Add(new Joint { Bone = b[i], Rest = b[i].localRotation, Hinge = b[i].parent.InverseTransformDirection(hinge), Thumb = finger == "thumb", Right = root == Right, Index = finger == "index" });
            }
            var tip = Bone(Right, "index_2"); if (tip != null) fingertip = transform.InverseTransformPoint(tip.position); neck = right.Wrist + right.Look * Palm; neck.x = 0f; if (Shell != null) Shell.gameObject.SetActive(false);
        }
        static Transform Bone(Transform root, string name) => System.Array.Find(root.GetComponentsInChildren<Transform>(true), t => t.name == name);
        Arm Find(Transform holder)
        {
            Transform hand = Bone(holder, "Hand"), fore = Bone(holder, "Fore"), middle = Bone(holder, "middle_1"), index = Bone(holder, "index_1"), little = Bone(holder, "little_1"); Vector3 At(Transform t) => transform.InverseTransformPoint(t.position); var w = At(hand); var along = At(middle) - w;
            var palm = Vector3.Cross(At(index) - At(little), along) * (holder == Left ? 1f : -1f); if (fore == null) Debug.LogError("No forearm in " + holder.name + " of " + name);
            return new Arm { Holder = holder, Fore = fore, At = holder.localPosition, Turn = holder.localRotation, Wrist = w, Look = Quaternion.LookRotation(along, palm), Way = fore != null ? transform.InverseTransformDirection(fore.forward) : -along.normalized, ForeTurn = fore != null ? Quaternion.Inverse(transform.rotation) * fore.rotation : Quaternion.identity };
        }

        /// <summary>What the arms have to do in this picture. Moments are those of the recorded reload.</summary>
        public struct Task
        {
            public float Pump, Load, A, B, K, Aim, Roll, Bend; public bool Shells, Slide; public Vector3 Magazine, Bolt;
            /// <summary>Turn of the view, seen from the gun, and where the head of the recorded person is, seen from the gun.</summary>
            public Quaternion View; public Vector3 Head;
            /// <summary>A hand that is not at the gun: the throwing arm.</summary>
            public float Free, Open; public Vector3 FreeWrist, FreeWay; public Quaternion FreeLook;
            public Vector3 Knob; public float Reach, Back;
            /// <summary>Without a gun: the way to the right elbow, how far the right hand is open, and whether its index finger lies around a handle.</summary>
            public Vector3 RightWay; public float RightFree, RightOpen; public bool Fist;
        }
        /// <summary>Where the loose magazine is: it turns around the pivot and then moves.</summary>
        public struct Loose { public Vector3 Pivot, Move; public Quaternion Turn; public float Bolt; }

        /// <summary>Where the right wrist is on the grip, and how the right hand is turned there, seen from the gun.</summary>
        public Vector3 GripWrist { get { Init(); return right.Wrist; } } public Quaternion GripLook { get { Init(); return right.Look; } }

        public Loose Pose(in Task task, float dt)
        {
            Init(); var o = new Loose { Turn = Quaternion.identity }; if (!ready) return o; var rec = ReloadMotion.Get(); float r = Mathf.SmoothStep(0f, 1f, task.Load); bool shells = task.Shells, two = task.K > 0f && !shells;
            var at = left.Wrist + Vector3.back * task.Pump; var turn = left.Look; var way = Steady(left, task.View);
            if (r > 0f)
            {
                var touch = new HandWork.Touch { Hold = left.Wrist, Magazine = task.Magazine, Bolt = task.Bolt, Palm = shells ? Tips : Palm, Tips = Tips, Shells = shells, Stroke = HandWork.Stroke(task.Slide) }; var m = HandWork.At(rec, task.A, touch); if (two) m = ReloadMotion.Moment.Lerp(m, HandWork.At(rec, task.B, touch), task.K);
                // Between the gun and the pouch the hand goes where it went in the recording, seen from the head.
                float away = Mathf.SmoothStep(0f, 1f, (task.A - HandWork.Pull) / 0.32f) * (1f - Mathf.SmoothStep(0f, 1f, (task.A - HandWork.Fetch - 0.04f) / (HandWork.Seat - HandWork.Fetch - 0.08f))); if (two) away = 0f; var raw = rec.At(task.A); var seen = task.View * raw.Gun;
                var free = task.Head + task.View * (raw.At + raw.Gun * raw.Wrist); m.Wrist = Vector3.Lerp(m.Wrist, free, away); m.Hand = Quaternion.Slerp(m.Hand, seen * raw.Hand, away); var bent = seen * raw.Fore; if (two) bent = task.View * (m.Gun * m.Fore);
                float held = two ? task.K * HandWork.Held(task.B) : shells ? 0f : HandWork.Held(task.A); at = Vector3.Lerp(at, m.Wrist, r); turn = Quaternion.Slerp(turn, Quaternion.Slerp(m.Hand, left.Look, held), r); way = Vector3.Slerp(way, bent.normalized, r * (1f - held));
                if (shells && known) { float near = 1f - Mathf.Exp(-dt / 0.028f); at = Vector3.Lerp(wrist, at, near); turn = Quaternion.Slerp(look, turn, near); }
            }
            wrist = at; look = turn; known = r > 0f; if (task.Free > 0f) { at = Vector3.Lerp(at, task.FreeWrist, task.Free); turn = Quaternion.Slerp(turn, task.FreeLook, task.Free); way = Vector3.Slerp(way, task.FreeWay, task.Free); }
            Set(left, at, turn * Quaternion.Inverse(left.Look), way, Mathf.Max(r, task.Free));
            for (int i = 0; i < joints.Count; i++)
            {
                if (joints[i].Right) { var f = joints[i]; float b = -task.RightOpen * (f.Thumb ? 10f : 26f) + (task.Fist && f.Index ? 20f : 0f); if (b != f.Bent) { f.Bent = b; f.Bone.localRotation = Quaternion.AngleAxis(b, f.Hinge) * f.Rest; } continue; }
                float bend = 0f; if (r > 0f) { bend = rec.Bend(task.A, i); if (two) bend = Mathf.Lerp(bend, rec.Bend(task.B, i), task.K); bend = (bend - rec.Bend(HandWork.Begin, i)) * r; } var j = joints[i]; bend -= task.Open * task.Free * (j.Thumb ? 10f : 24f); j.Bone.localRotation = Quaternion.AngleAxis(bend, j.Hinge) * j.Rest;
            }
            if (r > 0f)
            {
                // The empty one leaves with the hand. At the hip it is put away, and a full one comes back the way it will go in.
                float t = task.A, inHand = shells ? t > HandWork.Fetch - 0.05f && t < HandWork.Seat - 0.005f ? 1f : 0f : two ? 0f : Mathf.InverseLerp(HandWork.Pull, HandWork.Pull + 0.05f, t) * (1f - Mathf.InverseLerp(HandWork.Seat - 0.03f, HandWork.Seat + 0.01f, t)); inHand *= r;
                var home = HandWork.At(rec, t < HandWork.Fetch && !shells ? HandWork.Pull : HandWork.Seat, new HandWork.Touch { Hold = left.Wrist, Magazine = task.Magazine, Bolt = task.Bolt, Palm = shells ? Tips : Palm, Tips = Tips, Shells = shells, Stroke = HandWork.Stroke(task.Slide) }); var carried = turn * Quaternion.Inverse(home.Hand);
                if (shells) { if (Shell != null) { bool on = inHand > 0.5f; if (Shell.gameObject.activeSelf != on) Shell.gameObject.SetActive(on); if (on) { Shell.localRotation = carried; Shell.localPosition = at + carried * (task.Magazine - home.Wrist); } } }
                else if (inHand > 0f) { o.Pivot = home.Wrist; o.Turn = Quaternion.Slerp(Quaternion.identity, carried, inHand); o.Move = (at - home.Wrist) * inHand; }
                o.Bolt = shells || two ? 0f : t < HandWork.Racked ? HandWork.Pulled(t) : 1f - Mathf.Clamp01((t - HandWork.Racked) * 25f);
            }
            else if (Shell != null && Shell.gameObject.activeSelf) Shell.gameObject.SetActive(false);
            // The right hand leaves the grip only to work a bolt.
            var lift = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(-16f, -8f, 24f), task.Reach); var to = (task.Knob + new Vector3(0.012f, 0.03f, 0f) - fingertip) * task.Reach + Vector3.back * task.Back; var roll = Quaternion.AngleAxis(-task.Roll * task.Aim * (1f - task.Reach), Vector3.forward); Set(right, neck + roll * (fingertip + to + lift * (right.Wrist - fingertip) - neck), roll * lift, Vector3.Slerp(Vector3.Slerp(Steady(right, task.View), task.View * AimElbow, task.Aim), task.RightWay, task.RightFree), task.RightFree, task.Aim, task.Bend); // the forearm runs back to the elbow beside the body, never folded at the wrist
            return o;
        }

        /// <summary>When the gun turns in the hands, the elbow stays about where it was and the wrist gives way.</summary>
        static Vector3 Steady(Arm a, Quaternion view) => Vector3.Slerp(a.Way, view * a.Way, 0.8f);

        void Set(Arm a, Vector3 wrist, Quaternion turn, Vector3 way, float reach = 0f, float aim = 0f, float bend = 1.3f)
        {
            a.Holder.localRotation = turn * a.Turn; a.Holder.localPosition = wrist + turn * (a.At - a.Wrist); if (a.Fore == null) return; var stiff = turn * a.Way; way = Vector3.RotateTowards(turn * a.Look * Vector3.back, way, Mathf.Lerp(1.3f, bend, aim), 0f); if (a == right) WristBend = Vector3.Angle(turn * a.Look * Vector3.back, way); // no wrist bends further
            a.Fore.SetPositionAndRotation(transform.TransformPoint(wrist), transform.rotation * Quaternion.FromToRotation(stiff, way) * turn * a.ForeTurn);
            a.Fore.localScale = new Vector3(1f - AimSlim * aim, 1f - AimSlim * aim, 1f + 0.4f * reach); // a sleeve that is held up in front of you must not show where it ends
        }
    }
}
