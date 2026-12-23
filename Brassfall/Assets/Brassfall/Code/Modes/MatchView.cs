using System.Collections.Generic;
using Brassfall.Characters;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Modes
{
    /// <summary>Everything you see of a match: soldiers, their guns, grenades, smoke, the charge, and what you see after you die. The camera is always inside somebody's head.</summary>
    public sealed class MatchView : MonoBehaviour
    {
        public Match Match; public FirstPerson First; public GameObject[] Soldiers = new GameObject[2], Guns, Throwables; public GameObject Charge;
        sealed class Body { public SoldierRig Rig; public readonly Dictionary<string, Transform> Guns = new(); public readonly Dictionary<Throwable, Transform> Held = new(); }
        readonly Dictionary<Fighter, Body> bodies = new(); readonly List<Transform>[] flying = { new(), new(), new() }; readonly List<SoldierRig> posed = new(); Transform charge; Light chargeLight; int watching = -1; float deadFor; Fighter killer; bool begun;
        /// <summary>Whose eyes you borrow while you are dead, or null.</summary>
        public Fighter Watching { get; private set; }
        public IEnumerable<SoldierRig> Rigs { get { foreach (var b in bodies.Values) yield return b.Rig; } }
        Transform Eye => First.Camera.transform;

        public void Hook()
        {
            Match.Spawned += OnSpawned; Match.Killed += (k, v, _, _) => { if (v == Match.Me) { killer = k; deadFor = 0f; watching = -1; falling = true; side = Random.value < 0.5f ? -1f : 1f; tip = 0f; fallFrom = Eye.position; heading = v.Input.Yaw; gaze = Mathf.DeltaAngle(0f, v.Input.Pitch); if (Match.Player != null) Match.Player.enabled = false; First.Hidden = true; } };
            Match.Burst += g => { var e = Match.Effects; if (e == null) return; if (g.Kind == Throwable.Frag) e.Explosion(g.Position, g.Owner < 0 ? 2.2f : 1f); else if (g.Kind == Throwable.Flash) e.Pop(g.Position); };
            begun = true; foreach (var p in posed) Destroy(p.gameObject); posed.Clear();
        }

        void OnSpawned(Fighter f)
        {
            if (!bodies.TryGetValue(f, out var b))
            {
                b = bodies[f] = new Body { Rig = Instantiate(Soldiers[f.Team & 1], transform).GetComponent<SoldierRig>() }; b.Rig.name = "Soldier " + f.DisplayName; b.Rig.Effects = Match.Effects; b.Rig.Blend = () => Match.Blend; if (b.Rig.Gun != null) { b.Rig.Gun.gameObject.SetActive(false); b.Rig.Gun = null; }
                b.Rig.Grenades = kind => { var prefab = Throwables != null ? Throwables[(int)kind] : null; if (prefab == null) return null; if (!b.Held.TryGetValue(kind, out var g)) { g = b.Held[kind] = Instantiate(prefab, b.Rig.transform).transform; if (f == Match.Eyes) b.Rig.ShadowOnly(true); } return g; };
                b.Rig.Bind(f); f.Shooter.Changed += () => Give(f, b); f.Shooter.Bullets = Match.Bullets;
            }
            Give(f, b); b.Rig.Place(f.State); if (f != Match.Me) return;
            falling = false; watching = -1; Match.Eyes = Match.Eyes == f ? null : Match.Eyes; See(f); Dark = 0f; if (Match.Player != null) Match.Player.enabled = true; if (Match.Effects != null && Match.Config.Rounds) Match.Effects.ClearAir();
        }

        void Give(Fighter f, Body b)
        {
            string id = f.Shooter.Info.Id; var rig = GunRig.Of(id); if (rig == null) return;
            if (!b.Guns.TryGetValue(id, out var gun)) { int i = System.Array.IndexOf(GunRig.All, rig); if (Guns == null || i >= Guns.Length || Guns[i] == null) return; gun = b.Guns[id] = Instantiate(Guns[i], b.Rig.transform).transform; }
            b.Rig.Carry(gun, rig.Hold); if (f == Match.Eyes || f == Match.Me && !f.Alive && falling) b.Rig.ShadowOnly(true);
        }

        /// <summary>Soldiers standing in front of the menu camera.</summary>
        /// <summary>Where one of the two menu soldiers stands and which way it looks.</summary>
        public static PlayerState MenuPlace(int i, Vector3 spot, float yaw) { var turn = Quaternion.Euler(0f, yaw, 0f); return new PlayerState { Position = spot + turn * Vector3.right * (i == 0 ? -0.62f : 0.62f) + turn * Vector3.back * (i * 0.35f), Yaw = yaw + (i == 0 ? 24f : -20f) }; }

        public void PoseForMenu(Vector3 spot, float yaw)
        {
            if (posed.Count == 0) { posed.Add(Instantiate(Soldiers[0], transform).GetComponent<SoldierRig>()); posed.Add(Instantiate(Soldiers[1], transform).GetComponent<SoldierRig>()); for (int i = 0; i < posed.Count; i++) posed[i].Place(MenuPlace(i, spot, yaw)); }
            for (int i = 0; i < posed.Count; i++) { var at = MenuPlace(i, spot, yaw); posed[i].Pose(at.Position, default, at.Yaw, 16f + Mathf.Sin(Time.time * 0.6f + i) * 1.2f, 1.8f, 0f, true, Mathf.Min(Time.deltaTime, 0.05f)); }
        }

        void LateUpdate()
        {
            if (!begun) return; ShowGrenades(); ShowCharge(); if (Match.Config.Mode == GameMode.Colours) ShowFlags(); if (Match.Me == null || !Match.Me.Alive) Follow();
        }

        void ShowGrenades()
        {
            var g = Match.Grenades; int[] used = { 0, 0, 0 };
            for (int i = 0; i < g.Count; i++)
            {
                int k = (int)g.Live[i].Kind; if (Throwables == null || Throwables[k] == null) continue; if (used[k] == flying[k].Count) flying[k].Add(Instantiate(Throwables[k], transform).transform); var t = flying[k][used[k]++]; if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                t.position = g.Live[i].Position + g.Live[i].Velocity * (Match.Blend * Match.FixedStep); float spin = Mathf.Min(g.Live[i].Velocity.magnitude * 60f, 720f); t.Rotate(new Vector3(0.8f, 0.3f, 0.5f), spin * Time.deltaTime, Space.World);
            }
            for (int k = 0; k < 3; k++) for (int i = used[k]; i < flying[k].Count; i++) if (flying[k][i].gameObject.activeSelf) flying[k][i].gameObject.SetActive(false);
            if (Match.Effects != null) for (int i = 0; i < g.CloudCount; i++) if (g.Clouds[i].Age < 1.6f) Match.Effects.Veil(g.Clouds[i].Centre, Mathf.Max(0.5f, g.Clouds[i].Radius * 0.95f), g.Clouds[i].Life - g.Clouds[i].Age, Mathf.Clamp(Mathf.RoundToInt(75f * Time.deltaTime), 1, 6));
        }

        void ShowCharge()
        {
            bool show = Match.Config.Mode == GameMode.BreachCharge && (Match.ChargeLoose || Match.Rules.Planted); if (charge == null) { if (!show || Charge == null) return; charge = Instantiate(Charge, transform).transform; chargeLight = charge.GetComponentInChildren<Light>(); }
            if (charge.gameObject.activeSelf != show) charge.gameObject.SetActive(show); if (!show) return; charge.position = Match.Charge; if (chargeLight == null) return;
            float left = Match.Rules.ChargeLeft, beat = left > 10f ? 1f : left > 4f ? 0.5f : 0.22f; chargeLight.enabled = Match.Rules.Planted && Mathf.Repeat(Match.Now, beat) < 0.09f;
        }

        readonly FlagCloth[] flags = new FlagCloth[2];
        void ShowFlags()
        {
            for (int t = 0; t < 2; t++)
            {
                if (flags[t] == null) { var p = Resources.Load<GameObject>(t == 0 ? "FlagStillwater" : "FlagFerrymen"); if (p == null) return; flags[t] = Instantiate(p, transform).GetComponent<FlagCloth>(); }
                var r = Match.Rules; var f = flags[t].transform; int by = r.FlagBy[t]; bool stand = r.FlagHome[t]; if (flags[t].Stand.gameObject.activeSelf != stand) flags[t].Stand.gameObject.SetActive(stand); bool mine = by >= 0 && Match.All[by] == Match.Eyes && !First.Hidden; if (f.gameObject.activeSelf == mine) f.gameObject.SetActive(!mine); if (mine) continue;
                if (by >= 0)
                {   // Slung across the back, leaning away from the head.
                    var who = Match.All[by]; var at = Vector3.Lerp(who.Previous.Position, who.State.Position, Match.Blend); var turn = Quaternion.Euler(0f, who.Input.Yaw, 0f); f.SetPositionAndRotation(at + turn * new Vector3(0.16f, who.State.Height * 0.35f - 0.25f, -0.24f), turn * Quaternion.Euler(-14f, 0f, 9f) * Quaternion.Euler(0f, 90f, 0f));
                }
                else if (stand) f.SetPositionAndRotation(Match.FlagPost(t), Quaternion.Euler(0f, 35f, 0f)); else f.SetPositionAndRotation(Match.FlagAt(t), Quaternion.Euler(0f, 35f, 7f));
            }
        }

        /// <summary>Puts the camera into this fighter's head. The body then only casts a shadow, and the hands and the gun in view are theirs.</summary>
        void See(Fighter f)
        {
            if (Match.Eyes == f && f != null) return; if (Match.Eyes != null && bodies.TryGetValue(Match.Eyes, out var old)) old.Rig.ShadowOnly(false); Match.Eyes = f; Watching = f != null && f != Match.Me ? f : null; if (f == null) { First.Hidden = true; return; }
            if (bodies.TryGetValue(f, out var b)) b.Rig.ShadowOnly(true); First.Through(f, b?.Rig, InHand); First.Hidden = false; gaze = f.Input.Pitch; heading = f.Input.Yaw; Dark = 1f;
        }

        readonly Dictionary<Throwable, Transform> inHand = new();
        /// <summary>The grenade in your own hand before you throw it.</summary>
        Transform InHand(Throwable kind) { if (inHand.TryGetValue(kind, out var t)) return t; var prefab = Throwables != null ? Throwables[(int)kind] : null; return inHand[kind] = prefab != null ? Instantiate(prefab, transform).transform : null; }

        const float FallTime = 2.3f; float gaze, heading, tip, side = 1f; Vector3 fallFrom; bool falling;
        /// <summary>0 = clear view, 1 = black, for the moment between two pairs of eyes.</summary>
        public float Dark { get; private set; }

        void Follow()
        {
            float dt = Time.deltaTime; deadFor += dt; var me = Match.Me; if (falling && deadFor < FallTime) { Fall(dt); return; }
            if (falling) { falling = false; if (!Match.Config.Solo) Next(1); if (watching < 0) deadFor = FallTime; else if (bodies.TryGetValue(me, out var own)) own.Rig.ShadowOnly(false); }
            if (me != null && Match.Config.Solo) { Dark = Mathf.MoveTowards(Dark, 0.55f, dt); Fall(dt); return; }
            if (watching < 0 || !Match.All[watching].Alive) Next(1); if (watching < 0) { if (me != null) { Dark = Mathf.MoveTowards(Dark, 0.55f, dt); Fall(dt); } return; }
            // Another fighter's view, smoothed between ticks. It is exactly what that fighter sees.
            var f = Match.All[watching]; See(f); Dark = Mathf.MoveTowards(Dark, 0f, dt * 3.5f); float b = Match.Blend, k = 1f - Mathf.Exp(-26f * dt); heading = Mathf.LerpAngle(heading, f.Input.Yaw, k); gaze = Mathf.LerpAngle(gaze, f.Input.Pitch, k); Eye.SetPositionAndRotation(Vector3.Lerp(f.Previous.Eye, f.State.Eye, b), Quaternion.Euler(gaze, heading, -8f * Mathf.Lerp(f.Previous.Lean, f.State.Lean, b)));
        }

        /// <summary>You fall with your own head: the view drops, tips over and comes to rest on the ground, turning a little towards whoever did it.</summary>
        void Fall(float dt)
        {
            if (!bodies.TryGetValue(Match.Me, out var b)) return; var head = b.Rig.BoneOf("head").position + Vector3.up * 0.07f; float in01 = Mathf.Clamp01(deadFor / 0.25f), low = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.35f, 0.35f, head.y - Match.Me.State.Position.y));
            if (killer != null && killer != Match.Me && deadFor > 0.15f && deadFor < FallTime) { var d = killer.Chest - Eye.position; heading = Mathf.MoveTowardsAngle(heading, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 75f * dt); }
            tip = Mathf.MoveTowards(tip, low * 68f, 260f * dt); gaze = Mathf.Lerp(gaze, -6f * low, 1f - Mathf.Exp(-5f * dt)); var to = Vector3.Lerp(fallFrom, head, in01 * in01 * (3f - 2f * in01)); if (Physics.Linecast(fallFrom, to, out var wall, 1, QueryTriggerInteraction.Ignore)) to = wall.point + wall.normal * 0.08f; if (Physics.Raycast(to + Vector3.up * 0.4f, Vector3.down, out var floor, 0.56f, 1, QueryTriggerInteraction.Ignore)) to.y = Mathf.Max(to.y, floor.point.y + 0.14f);
            Eye.SetPositionAndRotation(deadFor < 0.05f ? to : Vector3.Lerp(Eye.position, to, 1f - Mathf.Exp(-22f * dt)), Quaternion.Euler(gaze, heading, side * tip)); if (deadFor < FallTime) Dark = Mathf.InverseLerp(FallTime - 0.7f, FallTime - 0.1f, deadFor);
        }

        /// <summary>Moves on to the eyes of the next living friend, or of anyone if you are only watching.</summary>
        public void Next(int step)
        {
            if (falling || Match.Me != null && Match.Config.Solo) return; int n = Match.All.Count, from = watching < 0 ? 0 : watching; watching = -1; for (int i = 1; i <= n; i++) { int k = ((from + i * step) % n + n) % n; var f = Match.All[k]; if (f.Alive && (Match.Me == null || f.Team == Match.Me.Team)) { watching = k; return; } }
        }
    }
}
