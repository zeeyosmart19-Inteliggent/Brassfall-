using System.Collections.Generic;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>
    /// Fits the recorded reload to our guns: when each part of it happens, and where the hand has to be on a gun that is not the recorded one.
    /// Both views and the sounds take their times from here, so that they agree.
    /// </summary>
    public static class HandWork
    {
        // Moments in the recording, in seconds: the hand lies on the magazine, pulls it out, is at the hip, has seated the new one, holds the bolt, has pulled it.
        public const float Begin = 0.05f, Grab = 0.45f, Pull = 0.58f, Fetch = 1.22f, Seat = 1.62f, Grasp = 2.05f, Racked = 2.17f, End = 2.65f;
        const float Whole = End - Begin, Short = 2.05f, Leave = Seat - Begin + 0.03f;

        /// <summary>The same moments as a share of the reload in the game. With a round left in the gun nobody works the action.</summary>
        public static float Out(bool dry) => (Pull - Begin) / (dry ? Whole : Short);
        public static float In(bool dry) => (Seat - Begin) / (dry ? Whole : Short);
        public const float RackStart = (Grasp - Begin) / Whole, RackEnd = (Racked - Begin) / Whole;
        /// <summary>For guns that are loaded shell by shell: from the port to the hip and back, once for each shell.</summary>
        public const float ShellIn = 0.92f;

        /// <summary>Which moment of the recording to show. Two of them, and how much of the second.</summary>
        public static void When(float t, bool shells, bool dry, out float a, out float b, out float k)
        {
            b = End; k = 0f; if (shells) { a = Mathf.Lerp(Pull, Seat, Mathf.Clamp01(t / ShellIn)); return; } if (dry) { a = Begin + Whole * t; return; }
            float s = t * Short; a = Begin + Mathf.Min(s, Leave + 0.02f); if (s < Leave) return; float left = (s - Leave) / (Short - Leave); k = Mathf.SmoothStep(0f, 1f, left / 0.62f); b = Mathf.Lerp(2.42f, End, left);
        }

        /// <summary>Where the hand touches a gun, in its space. Palm and Tips are the places of the hand that do the touching, seen from the wrist.</summary>
        public struct Touch { public Vector3 Hold, Magazine, Bolt, Palm, Tips; public bool Shells; /* how far the bolt comes back in the hand */ public float Stroke; }
        /// <summary>The slide of an empty pistol is already locked back, it only needs a tug.</summary>
        public static float Stroke(bool slide) => slide ? 0.012f : 0.05f;

        /// <summary>The left hand at a moment of the recording, moved so that it really touches this gun.</summary>
        public static ReloadMotion.Moment At(ReloadMotion rec, float t, in Touch g)
        {
            var m = rec.At(t); Vector3 fix; var touch = g;
            Vector3 Mag(float when) { var r = rec.At(when); return touch.Magazine - r.Hand * touch.Palm - r.Wrist; }
            Vector3 Pin(float when) { var r = rec.At(when); return touch.Bolt - r.Hand * touch.Tips - r.Wrist + Vector3.back * (touch.Stroke * Pulled(when)); }
            Vector3 Rest(float when) => touch.Hold - rec.At(when).Wrist;
            if (t < Grab) fix = touch.Shells ? Mag(t) : Vector3.Lerp(Rest(Begin), Mag(Grab), Ease(t, Begin, Grab)); else if (t < Pull) fix = Mag(t); else if (t < Fetch) fix = Vector3.Lerp(Mag(Pull), default, Ease(t, Pull, Fetch)); else if (t < Seat) fix = Vector3.Lerp(default, Mag(Seat), Ease(t, Fetch + 0.1f, Seat - 0.05f));
            else if (t < Grasp) fix = Vector3.Lerp(Mag(Seat), Pin(Grasp), Ease(t, Seat + 0.05f, Grasp)); else if (t < Racked) fix = Pin(t); else fix = Vector3.Lerp(Pin(Racked), Rest(End), Ease(t, Racked, End));
            m.Wrist += fix; return m;
        }
        /// <summary>0 to 1: how far the bolt is pulled back.</summary>
        public static float Pulled(float t) => Ease(t, Grasp, Racked);
        /// <summary>How much the hand holds the gun the way it is held for shooting, at the start and at the end of loading.</summary>
        public static float Held(float t) => t < 1f ? 1f - Mathf.SmoothStep(0f, 1f, (t - Begin) / 0.30f) : Mathf.SmoothStep(0f, 1f, (t - End + 0.35f) / 0.35f);
        static float Ease(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, (t - a) / (b - a));
    }

    /// <summary>The parts of a gun in a soldier's hands that move, and where they rest.</summary>
    public sealed class GunParts
    {
        public sealed class Part { public Transform T; public Vector3 At; public Quaternion Turn; }
        public readonly List<Part> Magazine = new(), Pump = new(), Bolt = new(), Charging = new(); public readonly Transform Gun; public GunRig Rig;
        /// <summary>Gun space: the lower end of the magazine and the knob of the bolt.</summary>
        public Vector3 MagazineEnd, Knob;

        public GunParts(Transform gun, GunRig rig)
        {
            Gun = gun; Rig = rig; Bounds mag = default, bolt = default; var toGun = gun.worldToLocalMatrix;
            foreach (var f in gun.GetComponentsInChildren<MeshFilter>(true))
            {
                var list = f.name.StartsWith("Magazine_") ? Magazine : f.name.StartsWith("Pump_") ? Pump : f.name.StartsWith("Bolt_") ? Bolt : f.name.StartsWith("Charging_") ? Charging : null; if (list == null) continue;
                list.Add(new Part { T = f.transform, At = gun.InverseTransformPoint(f.transform.position), Turn = Quaternion.Inverse(gun.rotation) * f.transform.rotation });
                if (list != Magazine && list != Bolt || f.sharedMesh == null) continue; var m = toGun * f.transform.localToWorldMatrix; var b = f.sharedMesh.bounds; var box = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero); for (int i = 0; i < 8; i++) box.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                if (list == Magazine) { if (Magazine.Count == 1) mag = box; else mag.Encapsulate(box); } else if (Bolt.Count == 1) bolt = box; else bolt.Encapsulate(box);
            }
            MagazineEnd = Magazine.Count > 0 ? new Vector3(mag.center.x, mag.min.y + 0.03f, mag.center.z) : new Vector3(0f, -0.10f, 0f); Knob = Bolt.Count > 0 ? new Vector3(bolt.max.x - 0.012f, 0.008f, -0.125f) : Vector3.zero;
        }

        /// <summary>Moves parts away from where they rest, in gun space.</summary>
        public void Move(List<Part> parts, Vector3 by) => Move(parts, by, Quaternion.identity, Vector3.zero);
        public void Move(List<Part> parts, Vector3 by, Quaternion turn, Vector3 around) { foreach (var p in parts) p.T.SetPositionAndRotation(Gun.TransformPoint(around + turn * (p.At - around) + by), Gun.rotation * turn * p.Turn); }
    }
}
