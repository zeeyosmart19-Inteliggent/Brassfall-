using System;
using System.Collections.Generic;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>
    /// What the hands do while a gun is loaded, as other players see it. There is no free recording of anybody reloading, so the left hand travels
    /// between key places. The times are those of WeaponArms, so that both views and the sounds agree.
    /// </summary>
    public static class HandWork
    {
        public enum Spot : byte { Hold, Magazine, Below, Pouch, Rack, Racked, Port, Pushed }
        static readonly (float at, Spot spot)[] partial = { (0f, Spot.Hold), (0.15f, Spot.Magazine), (0.21f, Spot.Magazine), (0.29f, Spot.Below), (0.40f, Spot.Pouch), (0.47f, Spot.Pouch), (0.62f, Spot.Below), (0.69f, Spot.Magazine), (0.74f, Spot.Magazine), (0.96f, Spot.Hold), (1.01f, Spot.Hold) };
        static readonly (float at, Spot spot)[] empty = { (0f, Spot.Hold), (0.15f, Spot.Magazine), (0.21f, Spot.Magazine), (0.29f, Spot.Below), (0.40f, Spot.Pouch), (0.47f, Spot.Pouch), (0.62f, Spot.Below), (0.69f, Spot.Magazine), (0.74f, Spot.Magazine), (0.83f, Spot.Rack), (0.88f, Spot.Racked), (1.01f, Spot.Hold) };
        static readonly (float at, Spot spot)[] shell = { (0f, Spot.Pushed), (0.32f, Spot.Pouch), (0.40f, Spot.Pouch), (0.68f, Spot.Port), (0.90f, Spot.Pushed), (1.01f, Spot.Pushed) };
        public const float Out = 0.21f, In = 0.69f, RackStart = 0.83f, RackEnd = 0.88f;

        /// <summary>Between which two places the hand is, and how far along.</summary>
        public static void At(float t, bool shells, bool dry, out Spot from, out Spot to, out float k)
        {
            var keys = shells ? shell : dry ? empty : partial; int i = 0; while (i < keys.Length - 2 && t >= keys[i + 1].at) i++;
            from = keys[i].spot; to = keys[i + 1].spot; float u = Mathf.Clamp01((t - keys[i].at) / (keys[i + 1].at - keys[i].at)); k = u * u * u * (10f + u * (6f * u - 15f));
        }
        /// <summary>0 to 1: how much the eyes are on the magazine well.</summary>
        public static float Look(float t, bool shells) => shells ? 0.45f : Mathf.Max(Hump(t, 0.02f, 0.26f), Hump(t, 0.48f, 0.76f));
        static float Hump(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(t - a, b - t) * 12f));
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
