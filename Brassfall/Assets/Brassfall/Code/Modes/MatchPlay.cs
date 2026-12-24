using System.Collections.Generic;
using System.Linq;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Sim;
using Brassfall.Weapons;
using Brassfall.World;
using UnityEngine;
using UnityEngine.AI;

namespace Brassfall.Modes
{
    /// <summary>What only some modes need: strokes with blades and claws, the Crusted, the hauler and the crate.</summary>
    public sealed partial class Match
    {
        // ---------------------------------------------------------------- strokes
        readonly List<(float at, Vector3 where, int who)> bursts = new(); static readonly RaycastHit[] ray = new RaycastHit[16];
        /// <summary>Something of the Crusted that everybody should see and hear: who, where and what.</summary>
        public event System.Action<int, Vector3, Crust> CrustDid;
        /// <summary>A stroke lands. Blades and claws hit the nearest enemy in front, fists and howls everybody in front.</summary>
        void Strike(Fighter f)
        {
            var w = f.Shooter.Info; var kind = Rules.Cards[f.Id].Crust; var way = f.Aim * Vector3.forward; if (Bullets.Lag > 0) Rewind(Bullets.Lag);
            if (kind == Crust.Spitter) { Bullets.Fire(f.Id, SpitStats, f.Eye + way * 0.3f, (way + Vector3.up * 0.06f).normalized); CrustDid?.Invoke(f.Id, f.Eye + way * 0.4f, kind); }
            else if (kind == Crust.Burster) { f.Fall(new HitInfo { Weapon = blast, Zone = HitZone.Chest, Point = f.Chest, Direction = Vector3.up, Attacker = f.Id }); BurstNow(f.Chest, f.Id); }
            else
            {
                bool all = kind is Crust.Brute or Crust.Howler; if (kind == Crust.Howler) { CrustDid?.Invoke(f.Id, f.Eye, kind); Rally(f); } Fighter best = null; float near = float.MaxValue;
                foreach (var e in All)
                {
                    if (!e.Alive || e == f || e.Team == f.Team && !Config.Solo) continue; var to = Nearest(e, f.Eye) - f.Eye; float d = to.magnitude; if (d > w.Reach + 0.25f || Vector3.Angle(way, to) > (d < 0.9f ? 75f : w.Wide) || !Clear(f.Eye, e.Chest) && !Clear(f.Eye, e.Eye)) continue;
                    if (all) Cut(f, e, w, way); else if (d < near) { near = d; best = e; }
                }
                if (best != null) Cut(f, best, w, way);
                else if (!all && Effects != null && Physics.Raycast(f.Eye, way, out var wall, w.Reach, 1, QueryTriggerInteraction.Ignore)) { MakeNoise(wall.point, 14f, f.Id, "clang"); }
            }
            if (Bullets.Lag > 0) Rewind(0);
        }
        /// <summary>The point of a body, between belt and head, that is closest to an eye.</summary>
        static Vector3 Nearest(Fighter e, Vector3 eye) { var p = e.State.Position; p.y = Mathf.Clamp(eye.y, p.y + e.State.Height * 0.5f, p.y + e.State.Height * 0.9f); return p; }
        void Cut(Fighter f, Fighter e, WeaponInfo w, Vector3 way)
        {
            // Where the blade really meets the body decides the zone. A stroke that only grazes counts for the chest.
            var zone = HitZone.Chest; var point = e.Chest; int n = Physics.SphereCastNonAlloc(f.Eye, 0.07f, way, ray, w.Reach + 0.4f, 1 << Fighter.BodyLayer, QueryTriggerInteraction.Collide); float first = float.MaxValue; for (int i = 0; i < n; i++) if (ray[i].distance > 0f && ray[i].distance < first && ray[i].collider.TryGetComponent(out Hitbox h) && h.OwnerId == e.Id) { first = ray[i].distance; zone = h.Zone; point = ray[i].point; }
            MakeNoise(point, 12f, f.Id, "stab"); e.TakeHit(new HitInfo { Weapon = w.Stats, Zone = zone, Point = point, Direction = way, Speed = w.Stats.MuzzleVelocity, Attacker = f.Id });
            if (Rules.Cards[f.Id].Crust == Crust.Howler) { e.BlindUntil = Mathf.Max(e.BlindUntil, Now + 1.1f); e.BlindFull = 1.1f; }
        }
        static WeaponStats spit; static WeaponStats SpitStats { get { if (spit != null) return spit; var w = WeaponCatalog.Get("crust_spit").Stats; return spit = new WeaponStats { Id = w.Id, Damage = w.Damage, HeadMultiplier = 1.2f, LimbMultiplier = 1f, ArmorPierce = w.ArmorPierce, MuzzleVelocity = 27f, Drag = 0f, Penetration = 0f }; } }
        void BurstNow(Vector3 at, int who) { CrustDid?.Invoke(who, at, Crust.Burster); MakeNoise(at, 45f, who, "burst"); if (!Replica) Explode(at, who, WeaponCatalog.Get("crust_burst").Reach, WeaponCatalog.Get("crust_burst").Stats.Damage); }
        void LateBursts() { for (int i = bursts.Count - 1; i >= 0; i--) if (bursts[i].at <= Now) { var b = bursts[i]; bursts.RemoveAt(i); BurstNow(b.where, b.who); } }
        /// <summary>A howl tells every other Crusted bot where people are.</summary>
        void Rally(Fighter f) { MakeNoise(f.Eye, 60f, f.Id, "howl"); foreach (var e in All) if (e.Alive && e.Team != f.Team && Vector3.Distance(e.Chest, f.Eye) < 30f) foreach (var b in Bots) if (b.Me.Team == f.Team && b.Me.Alive) b.Senses.Told(e.Id, e.State.Position); }
        /// <summary>The host says that one of the Crusted did something.</summary>
        public void MirrorCrustDid(int who, Vector3 at, Crust kind) { if (who < 0 || who >= All.Count) return; if (kind == Crust.Spitter) { var way = All[who].Aim * Vector3.forward; Bullets.Fire(who, SpitStats, at, (way + Vector3.up * 0.06f).normalized); } CrustDid?.Invoke(who, at, kind); MakeNoise(at, 45f, who, kind == Crust.Burster ? "burst" : kind == Crust.Howler ? "howl" : "crust"); }

        // ---------------------------------------------------------------- the Crusted
        void OnTurned(int id)
        {
            var f = All[id]; f.Team = Rules.Cards[id].Team; if (Replica) return; if (f.Alive) Enter(f, f.State.Position, f.State.Yaw); else fell[id] = f.State.Position;
        }
        readonly Vector3[] fell = new Vector3[32];
        void SpawnCrusted(Fighter f)
        {
            if (fell[f.Id] != default) { var p = fell[f.Id]; fell[f.Id] = default; if (NavMesh.SamplePosition(p, out var h, 2f, -1)) { Enter(f, h.position, f.State.Yaw); return; } }
            var people = All.Where(e => e.Alive && e.Team == 0).ToArray(); var from = spawns.OrderByDescending(s => people.Select(e => Mathf.Min(30f, Vector3.Distance(e.State.Position, s.transform.position)) - (Physics.Linecast(e.Eye, s.transform.position + Vector3.up * 1.5f, 1) ? 0f : 18f)).DefaultIfEmpty(0f).Min() + rng.Next(10)).First().transform; Enter(f, from.position, from.eulerAngles.y);
        }
        void SpawnSurvivor(Fighter f) { fell[f.Id] = default; var at = spawns[f.Id * 7 % spawns.Length].transform; for (int k = 0; k < spawns.Length; k++) { var s = spawns[(f.Id * 7 + k) % spawns.Length].transform; if (All.Any(o => o != f && o.Alive && Vector3.Distance(o.State.Position, s.position) < 1f)) continue; at = s; break; } Enter(f, at.position, at.eulerAngles.y); }

        // ---------------------------------------------------------------- the hauler
        readonly List<Vector3> route = new(); float routeLength; public float RouteLength => routeLength; public IReadOnlyList<Vector3> Route => route;
        /// <summary>From the start of the attackers to the start of the defenders by the middle, kept away from walls so that a vehicle fits.</summary>
        void FindRoute()
        {
            route.Clear(); var way = new List<Vector3>(); var path = new NavMeshPath(); Vector3 a = centre[End(1)], b = centre[End(0)]; NavMesh.SamplePosition(a, out var ha, 4f, -1); NavMesh.SamplePosition(b, out var hb, 4f, -1); a = ha.position; b = hb.position; var stops = new List<Vector3> { a }; if (zones.Length > 0 && NavMesh.SamplePosition(zones[zones.Length / 2].transform.position, out var hm, 3f, -1)) stops.Add(hm.position); stops.Add(b);
            for (int i = 1; i < stops.Count; i++) { if (!NavMesh.CalculatePath(stops[i - 1], stops[i], -1, path)) continue; var c = path.corners; for (int k = 1; k < c.Length; k++) for (float t = 0f, d = Vector3.Distance(c[k - 1], c[k]); t < d; t += 0.5f) way.Add(Vector3.Lerp(c[k - 1], c[k], t / Mathf.Max(d, 0.01f))); } if (way.Count < 20) { route.AddRange(stops); routeLength = 40f; return; }
            for (int pass = 0; pass < 40; pass++)
            {
                for (int i = 1; i < way.Count - 1; i++) if (NavMesh.FindClosestEdge(way[i], out var edge, -1) && edge.distance < 1.25f) { var off = way[i] - edge.position; off.y = 0f; if (off.sqrMagnitude < 1e-4f) off = edge.normal; way[i] += off.normalized * Mathf.Min(0.12f, 1.25f - edge.distance); }
                for (int i = 1; i < way.Count - 1; i++) { var mid = (way[i - 1] + way[i + 1]) * 0.5f; way[i] = Vector3.Lerp(way[i], mid, 0.5f); if (NavMesh.SamplePosition(way[i], out var h, 1f, -1)) way[i] = h.position; }
            }
            foreach (var p in way) if (route.Count == 0 || Vector3.Distance(route[^1], p) > 0.25f) route.Add(Physics.Raycast(p + Vector3.up, Vector3.down, out var g, 2.5f, 1) ? g.point : p);
            int start = Mathf.Min(route.Count / 6, 12), end = Mathf.Min(route.Count / 6, 14); route.RemoveRange(0, start); route.RemoveRange(route.Count - end, end); routeLength = 0f; for (int i = 1; i < route.Count; i++) routeLength += Vector3.Distance(route[i - 1], route[i]);
        }
        /// <summary>Where the hauler is after a share of its way, and which way it faces.</summary>
        public Vector3 HaulAt(float progress, out Vector3 ahead)
        {
            ahead = Vector3.forward; if (route.Count < 2) return default; float left = Mathf.Clamp01(progress) * routeLength; int i = 1; for (; i < route.Count - 1; i++) { float d = Vector3.Distance(route[i - 1], route[i]); if (left <= d) break; left -= d; }
            int from = Mathf.Max(0, i - 3), to = Mathf.Min(route.Count - 1, i + 3); ahead = (route[to] - route[from]).normalized; return Vector3.Lerp(route[i - 1], route[i], left / Mathf.Max(0.01f, Vector3.Distance(route[i - 1], route[i])));
        }
        public Vector3 HaulNow => HaulAt(Rules.Progress, out _); public Vector3 HaulAhead(float metres) => HaulAt(Rules.Progress + metres / Mathf.Max(1f, routeLength), out _);
        void Haul(float dt) { var at = HaulNow; int push = 0, hold = 0; foreach (var f in All) { if (!f.Alive) continue; var d = f.State.Position - at; if (Mathf.Abs(d.y) > 2f || d.x * d.x + d.z * d.z > MatchRules.HaulReach * MatchRules.HaulReach) continue; if (f.Team == Rules.Attackers) push++; else hold++; } Rules.Haul(push, hold, routeLength, dt); }

        // ---------------------------------------------------------------- the crate
        const float CrateLoad = 0.84f; readonly List<Vector3> hiding = new(); Vector3 crateAt;
        /// <summary>Places that are about as far from one end as from the other.</summary>
        void FindHidingPlaces()
        {
            hiding.Clear(); var path = new NavMeshPath(); float Way(Vector3 a, Vector3 b) { if (!NavMesh.SamplePosition(a, out var h, 4f, -1) || !NavMesh.CalculatePath(h.position, b, -1, path) || path.status != NavMeshPathStatus.PathComplete) return -1f; float d = 0f; var c = path.corners; for (int i = 1; i < c.Length; i++) d += Vector3.Distance(c[i - 1], c[i]); return d; }
            foreach (var p in places) { float a = Way(centre[0], p.at), b = Way(centre[1], p.at); if (a > 0f && b > 0f && Mathf.Abs(a - b) < 0.16f * (a + b)) hiding.Add(p.at); if (hiding.Count == 12) break; } if (hiding.Count == 0) hiding.Add(zones.Length > 0 ? zones[zones.Length / 2].transform.position : (centre[0] + centre[1]) * 0.5f); Config.CratePlaces = hiding.Count;
        }
        public Vector3 CrateAt => Rules.CrateBy >= 0 ? All[Rules.CrateBy].State.Position : crateAt; public void MirrorCrateAt(Vector3 at) => crateAt = at; public int HidingCount => hiding.Count;
        void OnCrate(FlagEvent what, int who) { if (Replica) return; if (what == FlagEvent.Returned) crateAt = hiding[Mathf.Clamp(Rules.CrateSpot, 0, hiding.Count - 1)]; else if (what == FlagEvent.Dropped) crateAt = NavMesh.SamplePosition(All[who].State.Position, out var h, 3f, -1) ? h.position : All[who].State.Position; }
        void TouchCrate(Fighter f) { if (Rules.CrateOut && Rules.CrateBy < 0 && Near(f, crateAt, 1.2f)) Rules.TouchCrate(f.Id); if (Rules.CrateBy == f.Id && Near(f, posts[f.Team], 1.6f)) Rules.DeliverCrate(f.Id); }
    }
}
