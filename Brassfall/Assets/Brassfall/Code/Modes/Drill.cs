using System;
using System.Collections.Generic;
using System.Linq;
using Brassfall.Sim;
using Brassfall.World;
using UnityEngine;
using UnityEngine.AI;

namespace Brassfall.Modes
{
    /// <summary>The Proving Ground: a short lesson, then a timed course of steel targets through the whole map. The course of a map is always the same, so times can be compared.</summary>
    public sealed class Drill
    {
        public enum Lesson { Walk, Sprint, Jump, Crouch, Shoot, Aim, Reload, Throw, Done }
        public const int Length = 12, Shown = 3; const string Learned = "bf.learned";
        readonly Match match; readonly List<(Vector3 at, float yaw)> course = new(); readonly List<SteelTarget> plates = new(); readonly GameObject model; float done, soon; bool used; Vector3 from;
        public Lesson Now { get; private set; } public bool Going { get; private set; } public float Time { get; private set; } public int Down { get; private set; } public float Last { get; private set; } public bool Record { get; private set; }
        public int Count => course.Count; public IReadOnlyList<(Vector3 at, float yaw)> Course => course;
        string Key => "bf.drill." + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        public float Best => PlayerPrefs.GetFloat(Key, 0f);
        /// <summary>The next plate to hit, or null.</summary>
        public Vector3? Next { get; private set; }
        public event Action Finished;

        public Drill(Match m, IEnumerable<Vector3> places)
        {
            match = m; model = Resources.Load<GameObject>("SteelTarget"); from = m.SpawnCentre(0); Plan(places.ToList()); Now = PlayerPrefs.GetInt(Learned, 0) == 1 ? Lesson.Done : Lesson.Walk;
            m.Thrown += g => { if (Now == Lesson.Throw && m.Me != null && g.Owner == m.Me.Id) soon = 1.5f; };
        }

        /// <summary>From plate to plate through the map, never far and never back to where you were.</summary>
        void Plan(List<Vector3> free)
        {
            if (!NavMesh.SamplePosition(from, out var h, 4f, -1)) return; var at = h.position; from = at; var path = new NavMeshPath();
            while (course.Count < Length && free.Count > 0)
            {
                int pick = -1; float best = float.MaxValue, turn = 0f;
                for (int i = 0; i < free.Count; i++) { if (!NavMesh.CalculatePath(at, free[i], -1, path) || path.status != NavMeshPathStatus.PathComplete) continue; float d = 0f; var c = path.corners; for (int k = 1; k < c.Length; k++) d += Vector3.Distance(c[k - 1], c[k]); if (d < 6f || c.Length < 2) continue; float cost = Mathf.Abs(d - 12f); if (cost >= best) continue; best = cost; pick = i; var back = c[^2] - c[^1]; turn = Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg; }
                if (pick < 0) return; at = free[pick]; free.RemoveAt(pick); course.Add((at, turn));
            }
        }

        SteelTarget Raise(int k, Vector3 at, float yaw)
        {
            while (plates.Count <= k) { if (model == null) return null; var g = UnityEngine.Object.Instantiate(model, match.transform); foreach (var box in g.GetComponentsInChildren<Hitbox>()) box.OwnerId = -1; var p = g.GetComponentInChildren<SteelTarget>(); p.ResetAfter = float.PositiveInfinity; plates.Add(p); }
            var t = plates[k]; t.transform.parent.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); t.transform.parent.gameObject.SetActive(true); t.Stand(); return t;
        }
        void Clear() { foreach (var p in plates) p.transform.parent.gameObject.SetActive(false); }

        void Learn(Lesson next)
        {
            Now = next; done = 0f; soon = 0f; Clear(); var me = match.Me; if (next is Lesson.Shoot or Lesson.Aim) { var turn = Quaternion.Euler(0f, me.Input.Yaw, 0f); Vector3 spot = course.Count > 0 ? course[0].at : me.State.Position; float far = 0f; for (int a = -4; a <= 4; a++) { var way = turn * Quaternion.Euler(0f, a * 20f, 0f) * Vector3.forward; for (float d = 14f; d >= 5f; d -= 1.5f) { var p = me.State.Position + way * d; if (d <= far || !NavMesh.SamplePosition(p, out var h, 0.6f, -1) || Physics.Linecast(me.Eye, h.position + Vector3.up * 1.2f, 1)) continue; far = d; spot = h.position; } } var back = me.State.Position - spot; Raise(0, spot, Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg); }
            if (next == Lesson.Throw) match.Rules.Cards[me.Id].Throwables[(int)Throwable.Frag] = 1; if (next == Lesson.Done) { PlayerPrefs.SetInt(Learned, 1); PlayerPrefs.Save(); }
        }
        /// <summary>Goes through the lesson once more.</summary>
        public void Again() { Going = false; Next = null; Learn(Lesson.Walk); }

        public void Begin()
        {
            if (course.Count == 0 || model == null) return; Now = Lesson.Done; Going = true; Time = 0f; Down = 0; Record = false; Clear(); var to = course[0].at - from; if (match.Player != null) match.Player.Place(from, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg); match.Arm(match.Me); for (int i = 0; i < Mathf.Min(Shown, course.Count); i++) Raise(i, course[i].at, course[i].yaw); up = Mathf.Min(Shown, course.Count);
        }
        int up;

        public void Tick(in PlayerInput input, float dt)
        {
            var me = match.Me; bool use = input.Has(Buttons.Use), press = use && !used; used = use; if (match.Rules.Phase != MatchPhase.Live) return; Next = null;
            if (Going)
            {
                Time += dt; int down = 0; SteelTarget first = null; float near = float.MaxValue; for (int i = 0; i < up; i++) { if (plates[i].Down) { down++; continue; } float d = (plates[i].transform.position - me.State.Position).sqrMagnitude; if (d < near) { near = d; first = plates[i]; } } Down = down; if (first != null) Next = first.transform.position;
                while (up < course.Count && up - down < Shown) { Raise(up, course[up].at, course[up].yaw); up++; } if (down < course.Count) return;
                Going = false; Last = Time; Record = Best <= 0f || Time < Best; if (Record) { PlayerPrefs.SetFloat(Key, Time); PlayerPrefs.Save(); } Finished?.Invoke(); return;
            }
            if (Now == Lesson.Done) { if (press) Begin(); return; }
            if (soon > 0f) { if ((soon -= dt) <= 0f) Learn(Now + 1); return; }
            var s = me.State; float speed = new Vector2(s.Velocity.x, s.Velocity.z).magnitude; bool ok = false;
            switch (Now)
            {
                case Lesson.Walk: ok = (done += speed * dt) > 6f; break;
                case Lesson.Sprint: ok = (done += speed > 5.4f ? dt : 0f) > 0.9f; break;
                case Lesson.Jump: ok = !s.Grounded && s.Velocity.y > 1f; break;
                case Lesson.Crouch: ok = (done += s.Stance == Stance.Crouch ? dt : 0f) > 0.4f; break;
                case Lesson.Shoot: case Lesson.Aim: if (plates.Count == 0) { ok = true; break; } Next = plates[0].transform.position; ok = plates[0].Down && (Now == Lesson.Shoot || me.Shooter.Aim01 > 0.6f); if (plates[0].Down && !ok) plates[0].Stand(); break;
                case Lesson.Reload: if (me.Shooter.State.Phase == WeaponPhase.Reloading) done = 1f; else ok = done > 0f; break;
            }
            if (ok) soon = 0.45f;
        }
    }
}
