using System.Collections.Generic;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>
    /// The body of somebody who has just died. Every part goes on with the speed it had. The muscles still follow a posture for a moment, weaker and
    /// weaker, so that nobody turns into a rag from one frame to the next.
    /// </summary>
    public sealed class Ragdoll
    {
        public const int Layer = 9;

        sealed class Part
        {
            public string Name, End; public int Bone, Parent; public float Radius, Mass, Spring, Lasts; public Transform T; public Rigidbody Body; public Collider Shape; public ConfigurableJoint Joint;
            /// <summary>Turn in the rest pose, the same seen from the parent, and the axes of the joint.</summary>
            public Quaternion Rest, Start, Space; public Vector3 Was; public Quaternion TurnWas;
        }

        //             bone          up to       radius mass   parent  spring (N m per radian) and how long the muscle lasts compared to the others
        static Part[] Make() => new Part[]
        {
            new() { Name = "pelvis", End = "spine_02", Radius = 0.125f, Mass = 14f, Parent = -1 }, new() { Name = "spine_02", End = "neck_01", Radius = 0.145f, Mass = 25f, Parent = 0, Spring = 420f, Lasts = 1f }, new() { Name = "head", Radius = 0.115f, Mass = 5.5f, Parent = 1, Spring = 45f, Lasts = 0.9f },
            new() { Name = "upperarm_l", End = "lowerarm_l", Radius = 0.05f, Mass = 2.8f, Parent = 1, Spring = 55f, Lasts = 0.9f }, new() { Name = "lowerarm_l", End = "hand_l", Radius = 0.042f, Mass = 2.2f, Parent = 3, Spring = 28f, Lasts = 1f }, new() { Name = "upperarm_r", End = "lowerarm_r", Radius = 0.05f, Mass = 2.8f, Parent = 1, Spring = 55f, Lasts = 0.9f }, new() { Name = "lowerarm_r", End = "hand_r", Radius = 0.042f, Mass = 2.2f, Parent = 5, Spring = 28f, Lasts = 1f },
            new() { Name = "thigh_l", End = "calf_l", Radius = 0.078f, Mass = 9f, Parent = 0, Spring = 360f, Lasts = 0.62f }, new() { Name = "calf_l", End = "foot_l", Radius = 0.058f, Mass = 4.2f, Parent = 7, Spring = 260f, Lasts = 0.55f }, new() { Name = "foot_l", End = "ball_l", Radius = 0.042f, Mass = 1.5f, Parent = 8, Spring = 45f, Lasts = 0.5f },
            new() { Name = "thigh_r", End = "calf_r", Radius = 0.078f, Mass = 9f, Parent = 0, Spring = 360f, Lasts = 0.62f }, new() { Name = "calf_r", End = "foot_r", Radius = 0.058f, Mass = 4.2f, Parent = 10, Spring = 260f, Lasts = 0.55f }, new() { Name = "foot_r", End = "ball_r", Radius = 0.042f, Mass = 1.5f, Parent = 11, Spring = 45f, Lasts = 0.5f }
        };

        readonly Part[] parts = Make(); readonly System.Func<string, Transform> find; float sinceWas = 1f / 60f, still; static PhysicsMaterial cloth;
        /// <summary>True from the moment the body is left to itself until it stands up again.</summary>
        public bool Loose { get; private set; }
        /// <summary>True once it lies still and no longer costs anything.</summary>
        public bool Settled { get; private set; }
        public float Time { get; private set; }

        /// <summary>The body must stand in its rest pose while this is called.</summary>
        public Ragdoll(Transform root, System.Func<string, Transform> bone)
        {
            find = bone; foreach (var p in parts) { p.T = bone(p.Name); p.Bone = System.Array.IndexOf(MotionLibrary.Names, p.Name); p.Rest = Quaternion.Inverse(root.rotation) * p.T.rotation; p.Was = p.T.position; p.TurnWas = p.T.rotation; } foreach (var p in parts) if (p.Parent >= 0) p.Start = Quaternion.Inverse(parts[p.Parent].Rest) * p.Rest;
        }

        /// <summary>Notes where every part is now. Call before the body is moved, so that its speed is known if somebody dies next.</summary>
        public void Remember(float dt) { sinceWas = Mathf.Max(dt, 1e-3f); foreach (var p in parts) { p.T.GetPositionAndRotation(out p.Was, out p.TurnWas); } }

        /// <summary>Adds bodies and joints. The body must stand in its rest pose, because every joint measures its angles from there.</summary>
        public void Build()
        {
            if (cloth == null) cloth = new PhysicsMaterial("Cloth") { dynamicFriction = 0.75f, staticFriction = 0.85f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Maximum, bounceCombine = PhysicsMaterialCombine.Minimum, hideFlags = HideFlags.DontSave };
            Physics.IgnoreLayerCollision(Layer, Fighter.BodyLayer, true); Physics.IgnoreLayerCollision(Layer, Layer, false);
            foreach (var p in parts)
            {
                var g = p.T.gameObject; g.layer = Layer; var r = p.Body = g.AddComponent<Rigidbody>(); r.isKinematic = true; r.mass = p.Mass; r.linearDamping = 0.05f; r.angularDamping = 0.35f; r.solverIterations = 14; r.solverVelocityIterations = 4; r.maxAngularVelocity = 22f; r.maxDepenetrationVelocity = 1.5f; r.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; r.interpolation = Application.isPlaying ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
                if (p.End == null) { var c = g.AddComponent<SphereCollider>(); c.radius = p.Radius; c.center = p.T.InverseTransformVector(new Vector3(0f, 0.095f, 0.01f)); p.Shape = c; }
                else { var c = g.AddComponent<CapsuleCollider>(); var v = p.T.InverseTransformPoint(find(p.End).position); int axis = Mathf.Abs(v.x) > Mathf.Abs(v.y) ? (Mathf.Abs(v.x) > Mathf.Abs(v.z) ? 0 : 2) : (Mathf.Abs(v.y) > Mathf.Abs(v.z) ? 1 : 2); c.direction = axis; c.center = v * 0.5f; c.radius = p.Radius; c.height = v.magnitude + p.Radius * (p.Name.StartsWith("lowerarm") ? 2.6f : 0.9f); p.Shape = c; }
                p.Shape.sharedMaterial = cloth;
            }
            foreach (var p in parts) if (p.Parent >= 0) Join(p);
        }

        void Join(Part p)
        {
            var j = p.Joint = p.T.gameObject.AddComponent<ConfigurableJoint>(); j.connectedBody = parts[p.Parent].Body; j.anchor = Vector3.zero; j.enablePreprocessing = false; j.projectionMode = JointProjectionMode.PositionAndRotation; j.projectionDistance = 0.02f; j.projectionAngle = 8f;
            // The first axis is the one that bends most. A positive turn about it counts as a negative angle in Unity.
            var along = p.End != null ? (find(p.End).position - p.T.position).normalized : Vector3.up; Vector3 x = Vector3.right, y = Vector3.up; float lowest, highest, second, third;
            switch (p.Name[..4])
            {
                case "spin": lowest = -42f; highest = 20f; second = 28f; third = 24f; break;
                case "head": lowest = -45f; highest = 26f; second = 50f; third = 32f; break;
                case "uppe": x = along; y = Vector3.Cross(along, Vector3.forward).normalized; lowest = -70f; highest = 70f; second = 88f; third = 84f; break;
                case "lowe": x = Vector3.Cross(along, Vector3.forward).normalized; y = along; lowest = -140f; highest = 4f; second = 45f; third = 5f; break;
                case "thig": y = along; lowest = -18f; highest = 118f; second = 35f; third = 42f; break;
                case "calf": y = along; lowest = -142f; highest = 3f; second = 8f; third = 4f; break;
                default: lowest = -28f; highest = 48f; second = 14f; third = 16f; break;
            }
            j.axis = p.T.InverseTransformDirection(x); j.secondaryAxis = p.T.InverseTransformDirection(y); j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked; j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited; j.lowAngularXLimit = new SoftJointLimit { limit = lowest }; j.highAngularXLimit = new SoftJointLimit { limit = highest }; j.angularYLimit = new SoftJointLimit { limit = second }; j.angularZLimit = new SoftJointLimit { limit = third }; j.rotationDriveMode = RotationDriveMode.Slerp;
            var ahead = Vector3.Cross(j.axis, j.secondaryAxis).normalized; p.Space = Quaternion.LookRotation(ahead, Vector3.Cross(ahead, j.axis).normalized);
        }

        /// <summary>Lets go of the body in the pose it has now.</summary>
        public void Release()
        {
            Physics.SyncTransforms(); Loose = true; Settled = false; Time = still = 0f;
            // Parts that already touch, such as an arm on the chest, would be pushed apart with a jerk.
            for (int a = 0; a < parts.Length; a++) for (int b = a + 1; b < parts.Length; b++) if (Physics.ComputePenetration(parts[a].Shape, parts[a].T.position, parts[a].T.rotation, parts[b].Shape, parts[b].T.position, parts[b].T.rotation, out _, out float deep) && deep > 0.004f) Physics.IgnoreCollision(parts[a].Shape, parts[b].Shape, true);
            foreach (var p in parts)
            {
                p.Body.isKinematic = false; var spin = Vector3.ClampMagnitude(Turning(p.T.rotation * Quaternion.Inverse(p.TurnWas)) / sinceWas, 12f); var v = Vector3.ClampMagnitude((p.T.position - p.Was) / sinceWas, 9f); p.Body.angularVelocity = spin; p.Body.linearVelocity = v + Vector3.Cross(spin, p.Body.worldCenterOfMass - p.T.position);
            }
        }
        static Vector3 Turning(Quaternion t) { if (t.w < 0f) t = new Quaternion(-t.x, -t.y, -t.z, -t.w); var v = new Vector3(t.x, t.y, t.z); float s = v.magnitude; return s < 1e-6f ? default : v * (2f * Mathf.Atan2(s, t.w) / s); }

        /// <summary>Changes the speed of the whole body, more at the top than at the feet.</summary>
        public void Push(Vector3 speed, float feet) { float low = parts[0].T.position.y - 0.8f; foreach (var p in parts) p.Body.linearVelocity += speed * Mathf.Lerp(feet, 1f, Mathf.InverseLerp(low, low + 1.4f, p.Body.worldCenterOfMass.y)); }

        /// <summary>Lets the whole body turn over, around its middle.</summary>
        public void Spin(Vector3 turning) { var middle = parts[0].Body.worldCenterOfMass; foreach (var p in parts) { p.Body.linearVelocity += Vector3.Cross(turning, p.Body.worldCenterOfMass - middle); p.Body.angularVelocity += turning; } }

        /// <summary>A bullet: a push at one point.</summary>
        public void Hit(Vector3 at, Vector3 impulse) { Part near = null; float best = 9e9f; foreach (var p in parts) { float d = (p.Shape.ClosestPoint(at) - at).sqrMagnitude; if (d < best) { best = d; near = p; } } if (near == null || best > 1f) return; near.Body.AddForceAtPosition(Vector3.ClampMagnitude(impulse, near.Mass * 3.2f), near.Shape.ClosestPoint(at), ForceMode.Impulse); }

        /// <summary>Muscles that follow a posture, given as turns away from the rest pose. They are used up after some seconds.</summary>
        public void Follow(Quaternion[] posture, float seconds, float strength, float dt)
        {
            Time += dt; if (!Loose || Settled) return;
            foreach (var p in parts)
            {
                if (p.Parent < 0) continue; float k = strength * (1f - Mathf.SmoothStep(0f, 1f, Time / Mathf.Max(0.02f, seconds * p.Lasts))); var up = parts[p.Parent]; var j = p.Joint;
                if (k > 0f) { var goal = Quaternion.Inverse(up.Rest) * Quaternion.Inverse(posture[up.Bone]) * posture[p.Bone] * p.Rest; j.targetRotation = Quaternion.Inverse(p.Space) * Quaternion.Inverse(goal) * p.Start * p.Space; }
                // What is left in the end is the stiffness of joints and clothes.
                j.slerpDrive = new JointDrive { positionSpring = p.Spring * k, positionDamper = p.Spring * (0.012f + 0.05f * k) + 0.25f, maximumForce = 900f };
            }
            float fastest = 0f; foreach (var p in parts) fastest = Mathf.Max(fastest, p.Body.linearVelocity.sqrMagnitude + 0.02f * p.Body.angularVelocity.sqrMagnitude); still = fastest < 0.004f ? still + dt : 0f; if (still > 0.5f && Time > 1f || Time > 7f) { Settled = true; foreach (var p in parts) p.Body.isKinematic = true; }
        }

        /// <summary>Takes all bodies and joints away again. A living soldier has none.</summary>
        public void Clear() { if (!Loose) return; Loose = false; foreach (var p in parts) if (p.Joint != null) Object.DestroyImmediate(p.Joint); foreach (var p in parts) { Object.DestroyImmediate(p.Shape); Object.DestroyImmediate(p.Body); } }

        public void Ignore(Collider other) { foreach (var p in parts) if (p.Name.StartsWith("lowerarm") || p.Name == "spine_02" || p.Name.StartsWith("upperarm")) Physics.IgnoreCollision(p.Shape, other, true); }
        /// <summary>For tests: how far a knee or an elbow is bent, in degrees. Negative means bent the wrong way.</summary>
        public float Bend(string part) { var p = System.Array.Find(parts, x => x.Name == part); var up = parts[p.Parent]; var now = p.T.rotation * Quaternion.Inverse(p.Rest); var above = up.T.rotation * Quaternion.Inverse(up.Rest); var x = p.T.rotation * (p.Joint != null ? p.Joint.axis : Vector3.right); var v = Turning(now * Quaternion.Inverse(above)) * Mathf.Rad2Deg; return Vector3.Dot(v, x.normalized); }
        public IEnumerable<Rigidbody> Bodies { get { foreach (var p in parts) if (p.Body != null) yield return p.Body; } }
    }
}
