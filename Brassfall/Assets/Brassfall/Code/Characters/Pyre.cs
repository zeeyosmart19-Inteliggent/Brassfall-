using Brassfall.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Characters
{
    /// <summary>Something burning: flames at the ground, a column of dark smoke in the wind, embers, and a light that flickers.</summary>
    public sealed class Pyre : MonoBehaviour
    {
        ParticleSystem smoke, fire, embers; Light glow; float size, puffs, flames, bits, power, shade;
        public static Pyre Light(CombatEffects owner, Vector3 at, float size, float openness, bool lit = true, bool young = false)
        {
            var p = new GameObject("Pyre").AddComponent<Pyre>(); p.transform.SetParent(owner.transform, false); p.transform.position = at; p.size = size; p.shade = openness;
            p.smoke = owner.Extra("PyreSmoke", p.transform, 260, 4, 0); p.fire = owner.Extra("PyreFire", p.transform, 60, 4, 1); p.embers = owner.Extra("PyreEmbers", p.transform, 80, 0, 2);
            var g = new GameObject("PyreLight"); g.transform.SetParent(p.transform, false); g.transform.localPosition = Vector3.up * (0.8f * size); p.glow = g.AddComponent<Light>(); p.glow.type = LightType.Point; g.AddComponent<HDAdditionalLightData>(); p.glow.lightUnit = LightUnit.Lumen; p.glow.color = new Color(1f, 0.52f, 0.20f); p.glow.range = 14f * size; p.power = 260000f * size * CombatEffects.Glare; p.glow.intensity = p.power;
            p.glow.enabled = lit; if (lit && !young) for (int i = 0; i < 90; i++) p.Puff(i / 90f * 7f); return p;
        }
        /// <summary>How far the flames reach to the sides, 1 for a bonfire.</summary>
        public float Spread = 1f; bool dying;
        /// <summary>Stops burning. What is in the air fades by itself.</summary>
        public void Die() { dying = true; Destroy(gameObject, 6f); }
        void Puff(float age)
        {
            float life = Random.Range(7f, 10f); if (age >= life) return; var v = new Vector3(0.55f, Random.Range(1.3f, 1.9f), 0.25f) * Mathf.Sqrt(size) + Random.insideUnitSphere * 0.25f; float c = Random.Range(0.05f, 0.13f) * shade;
            smoke.Emit(new ParticleSystem.EmitParams { position = transform.position + Vector3.up * 0.6f * size + Random.insideUnitSphere * 0.35f * size + v * age, velocity = v, startSize = Random.Range(3.2f, 5.0f) * size, startLifetime = life, startColor = new Color(c, c * 0.96f, c * 0.92f, 0.62f), rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-14f, 14f) }, 1);
        }
        void Update()
        {
            if (dying) { glow.intensity = Mathf.MoveTowards(glow.intensity, 0f, power * Time.deltaTime * 2f); return; } float dt = Mathf.Min(Time.deltaTime, 0.1f); for (puffs += dt * 13f; puffs > 1f; puffs--) Puff(0f);
            for (flames += dt * 15f; flames > 1f; flames--)
            {
                var o = Random.insideUnitCircle * 0.62f * size * Spread; float tall = Random.Range(1.0f, 2.1f) * size * (1f - 0.45f * o.magnitude / (0.62f * size * Spread)); fire.Emit(new ParticleSystem.EmitParams { position = transform.position + new Vector3(o.x, tall * 0.42f, o.y), velocity = new Vector3(0.10f, Random.Range(0.15f, 0.5f), 0.05f) * size, startSize3D = new Vector3(tall * Random.Range(0.8f, 1.25f), tall, 1f), startLifetime = Random.Range(0.7f, 1.2f), startColor = new Color(1f, 0.92f, 0.85f, 0.30f), rotation = Random.Range(-9f, 9f) }, 1);
            }
            for (bits += dt * 9f; bits > 1f; bits--) embers.Emit(new ParticleSystem.EmitParams { position = transform.position + Random.insideUnitSphere * 0.5f * size + Vector3.up * size, velocity = new Vector3(Random.Range(-0.2f, 1.2f), Random.Range(1.5f, 3.4f), Random.Range(-0.4f, 0.8f)), startSize = Random.Range(0.012f, 0.03f), startLifetime = Random.Range(1.5f, 4f), startColor = new Color(1f, 0.5f, 0.18f, 1f) }, 1);
            float wave = GameOptions.ReducedFlash ? 1f : Mathf.Lerp(0.65f, 1.15f, Mathf.PerlinNoise(Time.time * 7f, size * 10f)); glow.intensity = power * wave;
        }
    }
}
