using System.Collections.Generic;
using Brassfall.Characters;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Modes
{
    /// <summary>Everything you see of a match: soldiers, their guns, grenades, smoke, the charge, and the camera after you die.</summary>
    public sealed class MatchView : MonoBehaviour
    {
        public Match Match; public FirstPerson First; public GameObject[] Soldiers = new GameObject[2], Guns, Throwables; public GameObject Charge;
        sealed class Body { public SoldierRig Rig; public readonly Dictionary<string, Transform> Guns = new(); }
        readonly Dictionary<Fighter, Body> bodies = new(); readonly List<Transform>[] flying = { new(), new(), new() }; readonly List<SoldierRig> posed = new(); Transform charge; Light chargeLight; int watching = -1; float deadFor; Fighter killer; bool begun; Vector3 cameraAt; Quaternion cameraTurn;
        /// <summary>Who the camera follows while you are dead, or null.</summary>
        public Fighter Watching { get; private set; }
        public IEnumerable<SoldierRig> Rigs { get { foreach (var b in bodies.Values) yield return b.Rig; } }
        Transform Eye => First.Camera.transform;

        public void Hook()
        {
            Match.Spawned += OnSpawned; Match.Killed += (k, v, _, _) => { if (v == Match.Me) { killer = k; deadFor = 0f; watching = -1; if (Match.Player != null) Match.Player.enabled = false; First.Hidden = true; if (bodies.TryGetValue(v, out var b)) b.Rig.ShadowOnly(false); } };
            Match.Burst += g => { var e = Match.Effects; if (e == null) return; if (g.Kind == Throwable.Frag) e.Explosion(g.Position, g.Owner < 0 ? 2.2f : 1f); else if (g.Kind == Throwable.Flash) e.Pop(g.Position); };
            begun = true; foreach (var p in posed) Destroy(p.gameObject); posed.Clear();
        }

        void OnSpawned(Fighter f)
        {
            if (!bodies.TryGetValue(f, out var b))
            {
                b = bodies[f] = new Body { Rig = Instantiate(Soldiers[f.Team & 1], transform).GetComponent<SoldierRig>() }; b.Rig.name = "Soldier " + f.DisplayName; b.Rig.Effects = Match.Effects; b.Rig.Blend = () => Match.Blend; if (b.Rig.Gun != null) { b.Rig.Gun.gameObject.SetActive(false); b.Rig.Gun = null; }
                b.Rig.Bind(f); f.Shooter.Changed += () => Give(f, b); f.Shooter.Bullets = Match.Bullets;
            }
            Give(f, b); b.Rig.Place(f.State); if (f != Match.Me) return;
            b.Rig.ShadowOnly(true); if (Match.Player != null) Match.Player.enabled = true; First.Hidden = false; Watching = null; if (Match.Effects != null && Match.Config.Rounds) Match.Effects.ClearAir();
        }

        void Give(Fighter f, Body b)
        {
            string id = f.Shooter.Info.Id; var rig = GunRig.Of(id); if (rig == null) return;
            if (!b.Guns.TryGetValue(id, out var gun)) { int i = System.Array.IndexOf(GunRig.All, rig); if (Guns == null || i >= Guns.Length || Guns[i] == null) return; gun = b.Guns[id] = Instantiate(Guns[i], b.Rig.transform).transform; }
            b.Rig.Carry(gun, rig.Hold); if (f == Match.Me) b.Rig.ShadowOnly(f.Alive);
        }

        /// <summary>Soldiers standing in front of the menu camera.</summary>
        public void PoseForMenu(Vector3 spot, float yaw)
        {
            if (posed.Count == 0) { posed.Add(Instantiate(Soldiers[0], transform).GetComponent<SoldierRig>()); posed.Add(Instantiate(Soldiers[1], transform).GetComponent<SoldierRig>()); foreach (var p in posed) p.Place(new PlayerState { Position = spot, Yaw = yaw }); }
            var side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right; for (int i = 0; i < posed.Count; i++) posed[i].Pose(spot + side * (i == 0 ? -0.62f : 0.62f) + Quaternion.Euler(0f, yaw, 0f) * Vector3.back * (i * 0.35f), default, yaw + (i == 0 ? 24f : -20f), 16f + Mathf.Sin(Time.time * 0.6f + i) * 1.2f, 1.8f, 0f, true, Mathf.Min(Time.deltaTime, 0.05f));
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
                var r = Match.Rules; var f = flags[t].transform; int by = r.FlagBy[t]; bool stand = r.FlagHome[t]; if (flags[t].Stand.gameObject.activeSelf != stand) flags[t].Stand.gameObject.SetActive(stand); bool mine = by >= 0 && Match.All[by] == Match.Me && !First.Hidden; if (f.gameObject.activeSelf == mine) f.gameObject.SetActive(!mine); if (mine) continue;
                if (by >= 0)
                {   // Slung across the back, leaning away from the head.
                    var who = Match.All[by]; var at = Vector3.Lerp(who.Previous.Position, who.State.Position, Match.Blend); var turn = Quaternion.Euler(0f, who.Input.Yaw, 0f); f.SetPositionAndRotation(at + turn * new Vector3(0.16f, who.State.Height * 0.35f - 0.25f, -0.24f), turn * Quaternion.Euler(-14f, 0f, 9f) * Quaternion.Euler(0f, 90f, 0f));
                }
                else if (stand) f.SetPositionAndRotation(Match.FlagPost(t), Quaternion.Euler(0f, 35f, 0f)); else f.SetPositionAndRotation(Match.FlagAt(t), Quaternion.Euler(0f, 35f, 7f));
            }
        }

        void Follow()
        {
            deadFor += Time.deltaTime; var me = Match.Me;
            if (me != null && deadFor < 2.4f)
            {   // First your own body, then who did it.
                var at = me.State.Position + Vector3.up * 1.1f; var look = killer != null && killer != me && deadFor > 0.9f ? killer.Chest - at : me.Aim * Vector3.forward; Aim(at, Quaternion.LookRotation(look.normalized), 2.6f, deadFor < 0.05f); return;
            }
            if (watching < 0 || !Match.All[watching].Alive) Next(1); if (watching < 0) return; var f = Match.All[watching]; Watching = f; float b = Match.Blend;
            Aim(Vector3.Lerp(f.Previous.Eye, f.State.Eye, b), Quaternion.Euler(f.Input.Pitch * 0.7f + 4f, f.Input.Yaw, 0f), 2.3f, false);
        }

        /// <summary>Moves the spectator camera to the next living friend, or to anyone if you are only watching.</summary>
        public void Next(int step)
        {
            int n = Match.All.Count, from = watching < 0 ? 0 : watching; watching = -1; Watching = null; for (int i = 1; i <= n; i++) { int k = ((from + i * step) % n + n) % n; var f = Match.All[k]; if (f.Alive && (Match.Me == null || Match.Config.Solo || f.Team == Match.Me.Team)) { watching = k; return; } }
        }

        void Aim(Vector3 around, Quaternion turn, float distance, bool cut)
        {
            var back = turn * new Vector3(0.45f, 0.18f, -1f); back.Normalize(); if (Physics.SphereCast(around, 0.16f, back, out var h, distance, 1, QueryTriggerInteraction.Ignore)) distance = Mathf.Max(0.3f, h.distance); var at = around + back * distance; if (cut || (cameraAt - at).sqrMagnitude > 36f) { cameraAt = at; cameraTurn = turn; }
            float k = 1f - Mathf.Exp(-12f * Time.deltaTime); cameraAt = Vector3.Lerp(cameraAt, at, k); cameraTurn = Quaternion.Slerp(cameraTurn, turn, k); Eye.SetPositionAndRotation(cameraAt, cameraTurn);
        }
    }
}
