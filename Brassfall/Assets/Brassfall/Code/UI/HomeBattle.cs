using System.Collections;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Modes;
using Brassfall.Weapons;
using Brassfall.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.UI
{
    /// <summary>The fight behind the home page: bursts across the map, blasts in the distance, and spent brass raining down in front. All of it uses the effects and sounds of the real match.</summary>
    public sealed class HomeBattle : MonoBehaviour
    {
        public Match Match; public Camera Eye;
        static readonly string[] guns = { "corvane_ar1", "tallis_hornet", "varrow_anvil" };
        public int Shots, Blasts, Fires; float burst = 0.4f, blast = 0.8f, drop = 0.1f, shake; Volume look; Light key; readonly Pyre[] fires = new Pyre[3]; int tries; bool over; public float Shake => shake;
        CombatEffects Effects => Match.Effects;

        void Update()
        {
            if (Match == null || Match.Running || Effects == null || Eye == null) { End(); return; } if (look == null) Look(); for (int i = 0; i < fires.Length && tries < 240; i++) if (fires[i] == null) { tries++; Kindle(i); } float dt = Mathf.Min(Time.deltaTime, 0.1f); shake = Mathf.MoveTowards(shake, 0f, dt * 1.6f);
            if ((burst -= dt) <= 0f) { burst = Random.Range(0.15f, 0.8f); StartCoroutine(Burst()); }
            if ((blast -= dt) <= 0f) blast = Blast() ? Random.Range(5f, 9f) : 0.5f;
            if ((drop -= dt) <= 0f)
            {
                drop = Random.Range(0.04f, 0.16f); var t = Eye.transform; var at = t.position + t.forward * Random.Range(0.7f, 2.0f) + t.right * Random.Range(-0.9f, 0.9f) + Vector3.up * 1.3f; Effects.Eject(at, Random.rotation, new Vector3(Random.Range(-0.4f, 0.4f), -0.6f, Random.Range(-0.4f, 0.4f)), 0.045f); if (Random.value < 0.15f) SoundGroups.Ask("brass", at, 0.10f);
            }
        }

        /// <summary>Darker, harder colours than in a match, only while the home page is up.</summary>
        void Look()
        {
            look = new GameObject("HomeLook").AddComponent<Volume>(); look.isGlobal = true; look.priority = 50f; var p = look.profile; var c = p.Add<ColorAdjustments>(); c.postExposure.Override(-0.40f); c.contrast.Override(18f); c.saturation.Override(-24f); c.colorFilter.Override(new Color(1f, 0.93f, 0.84f)); var v = p.Add<Vignette>(); v.intensity.Override(0.36f); v.smoothness.Override(0.5f);
            // A soft light from the front left, so the soldiers never drown in the shade of a wall.
            var g = new GameObject("HomeLight"); g.transform.SetParent(Eye.transform, false); g.transform.localPosition = new Vector3(-1.7f, 1.0f, 0.2f); g.transform.localRotation = Quaternion.LookRotation(new Vector3(1.7f, -1.35f, 2.6f)); key = g.AddComponent<Light>(); key.type = LightType.Spot; key.spotAngle = 75f; key.innerSpotAngle = 30f; key.range = 6f; var h = g.AddComponent<HDAdditionalLightData>(); h.affectsVolumetric = false; key.lightUnit = LightUnit.Candela; key.color = new Color(1f, 0.90f, 0.78f); key.intensity = 85000f * CombatEffects.Glare;
        }
        void End() { StopAllCoroutines(); if (over || look == null) return; over = true; Destroy(look.gameObject); Destroy(key.gameObject); foreach (var f in fires) if (f != null) Destroy(f.gameObject); if (Effects != null) Effects.ClearAir(); }
        void OnDestroy() { if (look != null) Destroy(look.gameObject); if (key != null) Destroy(key.gameObject); }

        /// <summary>Lights one fire where the picture shows the ground: the first one close, the others further away.</summary>
        void Kindle(int i)
        {
            float x = i == 0 ? Random.Range(0.44f, 0.56f) : i == 1 ? Random.Range(0.32f, 0.44f) : Random.Range(0.50f, 0.68f); if (!Physics.Raycast(Eye.ViewportPointToRay(new Vector3(x, Random.Range(0.40f, 0.58f))), out var h, 70f, 1, QueryTriggerInteraction.Ignore)) return;
            if (!Physics.Raycast(h.point + h.normal * 0.9f + Vector3.up * 0.3f, Vector3.down, out var g, 12f, 1, QueryTriggerInteraction.Ignore) || g.normal.y < 0.85f) return; float d = Vector3.Distance(g.point, Eye.transform.position); if (d < (i == 0 ? 8f : 12f) || Physics.Linecast(Eye.transform.position, g.point + Vector3.up * 0.8f, 1, QueryTriggerInteraction.Ignore)) return;
            foreach (var f in fires) if (f != null && (f.transform.position - g.point).sqrMagnitude < 25f) return; bool roof = Physics.Raycast(g.point + Vector3.up, Vector3.up, 14f, 1, QueryTriggerInteraction.Ignore); Fires++; fires[i] = Effects.Burn(g.point, (roof ? 0.55f : 1f) * Mathf.Clamp(d / 16f, 0.7f, 1.5f));
        }

        /// <summary>A place on the map that the picture shows, at least this far away.</summary>
        bool Seen(float nearest, out RaycastHit hit) { for (int i = 0; i < 12; i++) { var ray = Eye.ViewportPointToRay(new Vector3(Random.Range(0.30f, 0.80f), Random.Range(0.42f, 0.62f))); if (Physics.Raycast(ray, out hit, 90f, 1, QueryTriggerInteraction.Ignore) && hit.distance > nearest) return true; } hit = default; return false; }

        IEnumerator Burst()
        {
            if (!Seen(7f, out var a)) yield break; var from = a.point + a.normal * 0.7f; from.y = Mathf.Max(from.y, a.point.y + (a.normal.y > 0.5f ? 1.4f : 0f)); var to = Vector3.zero; bool found = false;
            for (int i = 0; i < 8 && !found; i++) if (Seen(7f, out var b)) { to = b.point; var way = to - from; found = way.magnitude > 5f && Physics.Raycast(from, way.normalized, out var first, way.magnitude + 1f, 1, QueryTriggerInteraction.Ignore) && (first.point - to).sqrMagnitude < 4f; }
            if (!found) yield break; string gun = guns[Random.Range(0, guns.Length)]; int shots = Random.Range(3, 8);
            for (int i = 0; i < shots; i++)
            {
                var way = ((to - from).normalized + Random.insideUnitSphere * 0.02f).normalized; Shots++; float d = Vector3.Distance(from, Eye.transform.position); Effects.Muzzle(from, way, Mathf.Clamp(d / 9f, 1.4f, 3.2f)); SoundGroups.Ask("shot_" + gun, from, 0.45f); if (d > 25f) SoundGroups.Ask("far_" + gun, from, 0.4f);
                if (Physics.Raycast(from, way, out var h, 120f, 1, QueryTriggerInteraction.Ignore)) { Effects.Tracer(from, h.point, 260f); Effects.Impact(new Impact { Point = h.point, Normal = h.normal, Direction = way, Collider = h.collider, Speed = 700f }, Surface.Of(h.collider), 1f); }
                yield return new WaitForSeconds(gun == "varrow_anvil" ? 0.10f : 0.08f);
            }
        }

        bool Blast()
        {
            if (!Seen(13f, out var h)) return false; if (!Physics.Raycast(h.point + h.normal * 1.2f + Vector3.up * 0.3f, Vector3.down, out var ground, 12f, 1, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.8f) return false; float d = Vector3.Distance(ground.point, Eye.transform.position); if (d < 13f || Physics.Linecast(Eye.transform.position, ground.point + Vector3.up * 1.2f, 1, QueryTriggerInteraction.Ignore)) return false;
            Blasts++; Effects.Explosion(ground.point, 1.15f); SoundGroups.Ask("explosion", ground.point, 0.55f); if (d > 25f) SoundGroups.Ask("explosion_far", ground.point, 0.5f); if (!GameOptions.ReducedShake) shake = Mathf.Clamp01(16f / d); return true;
        }
    }
}
