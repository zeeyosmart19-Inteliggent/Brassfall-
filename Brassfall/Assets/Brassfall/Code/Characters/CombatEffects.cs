using Brassfall.Core;
using Brassfall.Sim;
using Brassfall.Weapons;
using Brassfall.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Characters
{
    /// <summary>Everything a shot leaves behind: flash, smoke, tracer, casing, impact dust, sparks, splinters and holes. All pooled.</summary>
    public sealed class CombatEffects : MonoBehaviour
    {
        /// <summary>The brightest a flash may be on the screen, where 1 is white. Without it a shot in a dark room covers the view.</summary>
        public static float Peak = 7f;
        static float glare; static int glareScene;
        /// <summary>How strong a flash may be on the open map. The eye is wide open at night, so daylight strength would white out the screen.</summary>
        public static float Glare
        {
            get
            {
                int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex; if (glare > 0f && scene == glareScene) return glare; glareScene = scene; glare = 1f;
                foreach (var v in FindObjectsByType<UnityEngine.Rendering.Volume>()) if (v.isGlobal && v.sharedProfile != null && v.sharedProfile.TryGet(out Exposure e)) glare = Mathf.Min(1f, 1.5f * Mathf.Pow(2f, e.fixedExposure.value - 11.7f)); return glare;
            }
        }
        const int MaxDecals = 160, MaxCasings = 40;
        public Material Smoke, Flash, Streak, Chip, WoodChip;
        public Material[] ConcreteHoles, MetalHoles, WoodHoles, BloodMarks;
        public Mesh ChipMesh;
        public GameObject Casing, Brass;
        public Light Sun;
        /// <summary>A hit on something that makes a sound: point, material, strength 0 to 1.</summary>
        public event System.Action<Vector3, SurfaceKind, float> Struck;
        ParticleSystem smoke, glow, sparks, chips, splinters, tracers, veil; Light blast; float blastAge = 9f, blastPower;
        readonly DecalProjector[] decals = new DecalProjector[MaxDecals]; int nextDecal;
        readonly Rigidbody[] casings = new Rigidbody[MaxCasings], brass = new Rigidbody[MaxCasings]; int nextCasing, nextBrass;
        readonly RaycastHit[] one = new RaycastHit[1];
        float ambient = 1f;
        public int DecalCount { get; private set; }

        void Awake()
        {
            smoke = System("Smoke", Smoke, 900, ParticleSystemRenderMode.Billboard); Sheet(smoke, 4); Curves(smoke, 1f, 3.2f); smoke.GetComponent<ParticleSystemRenderer>().sortMode = ParticleSystemSortMode.Distance;
            var limit = smoke.limitVelocityOverLifetime; limit.enabled = true; limit.dampen = 0.16f; limit.limit = 0.25f; var noise = smoke.noise; noise.enabled = true; noise.strength = 0.12f; noise.frequency = 0.7f;
            Material screen = Smoke; if (Smoke != null) { screen = new Material(Smoke) { name = "Smoke screen" }; screen.SetFloat("_Soft", 1.4f); } // big cards need a long fade where they meet the ground
            veil = System("Veil", screen, 700, ParticleSystemRenderMode.Billboard); Sheet(veil, 4); veil.GetComponent<ParticleSystemRenderer>().sortMode = ParticleSystemSortMode.Distance; veil.GetComponent<ParticleSystemRenderer>().maxParticleSize = 5f; Fade(veil); var drift = veil.noise; drift.enabled = true; drift.strength = 0.10f; drift.frequency = 0.25f; drift.scrollSpeed = 0.15f;
            glow = System("Flash", Flash, 60, ParticleSystemRenderMode.Billboard); Sheet(glow, 2); var dim = glow.colorOverLifetime; dim.enabled = true; var ember = new Gradient(); ember.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.42f, 0.14f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(0f, 1f) }); dim.color = ember;
            sparks = System("Sparks", Streak, 500, ParticleSystemRenderMode.Stretch); var r = sparks.GetComponent<ParticleSystemRenderer>(); r.velocityScale = 0.018f; r.lengthScale = 1f; var m = sparks.main; m.gravityModifier = 1f; Bounce(sparks, 0.35f);
            tracers = System("Tracers", Streak, 80, ParticleSystemRenderMode.Stretch); r = tracers.GetComponent<ParticleSystemRenderer>(); r.velocityScale = 0.012f; r.lengthScale = 1f;
            chips = System("Chips", Chip, 300, ParticleSystemRenderMode.Mesh); Solid(chips); splinters = System("Splinters", WoodChip, 200, ParticleSystemRenderMode.Mesh); Solid(splinters);
        }

        void Update()
        {
            if (blast != null) { blastAge += Time.deltaTime; blast.enabled = blastAge < 0.22f && !GameOptions.ReducedFlash; if (blast.enabled) blast.intensity = blastPower * Mathf.Pow(1f - blastAge / 0.22f, 2f); }
            // Flashes must outshine sunlit ground, or nobody sees them by day.
            Shader.SetGlobalFloat("_FxPeak", Peak); Shader.SetGlobalFloat("_FxGlow", Sun != null ? Mathf.Max(Sun.intensity * 1.6f, 600f) : 8000f);
            if (Sun == null) return;
            var c = Mathf.CorrelatedColorTemperatureToRGB(Sun.colorTemperature); float lux = Sun.intensity;
            Shader.SetGlobalVector("_FxSunDirection", -Sun.transform.forward); Shader.SetGlobalVector("_FxSunColor", new Vector4(c.r, c.g, c.b) * (lux * 0.20f)); Shader.SetGlobalVector("_FxAmbient", new Vector4(0.80f, 0.92f, 1.1f) * (lux * 0.045f * ambient));
        }

        ParticleSystem System(string label, Material material, int max, ParticleSystemRenderMode mode)
        {
            var g = new GameObject(label); g.transform.SetParent(transform, false); g.SetActive(false); var p = g.AddComponent<ParticleSystem>();
            var main = p.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max; main.playOnAwake = false; main.loop = true; main.startSpeed = 0f;
            var e = p.emission; e.enabled = false; var s = p.shape; s.enabled = false;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = material; r.renderMode = mode; r.shadowCastingMode = ShadowCastingMode.Off; r.maxParticleSize = 3f; if (mode == ParticleSystemRenderMode.Mesh) r.mesh = ChipMesh;
            g.SetActive(true); p.Play(); return p;
        }
        /// <summary>A particle system of its own for something that keeps burning, see Pyre. Kind: 0 smoke, 1 fire, 2 embers.</summary>
        Material flame;
        internal ParticleSystem Extra(string label, Transform parent, int max, int sheet, int kind)
        {
            if (kind == 1 && flame == null) { flame = new Material(Flash) { name = "Flame" }; flame.SetTexture("_MainTex", Resources.Load<Texture2D>("Home/Flame")); }
            var p = System(label, kind == 0 ? Smoke : kind == 1 ? flame : Streak, max, kind == 2 ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard); p.transform.SetParent(parent, false); var r = p.GetComponent<ParticleSystemRenderer>(); if (sheet > 0) Sheet(p, sheet); if (kind == 0) { Curves(p, 1f, 4f); r.sortMode = ParticleSystemSortMode.Distance; } else Fade(p);
            var n = p.noise; n.enabled = true; n.strength = kind == 0 ? 0.25f : kind == 1 ? 0.08f : 0.5f; if (kind == 1) { var t = p.textureSheetAnimation; t.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.999f)); } n.frequency = 0.5f; n.scrollSpeed = 0.4f; if (kind == 2) { r.velocityScale = 0.02f; r.lengthScale = 1f; } return p;
        }
        /// <summary>Sets a place on fire. Destroy what it gives back to put it out.</summary>
        public Pyre Burn(Vector3 at, float size) => Pyre.Light(this, at, size, Openness(at + Vector3.up));
        /// <summary>A small fire that has only just started.</summary>
        public Pyre Burn(Vector3 at, float size, bool lit) => Pyre.Light(this, at, size, Openness(at + Vector3.up), lit, true);
        static void Sheet(ParticleSystem p, int n) { var t = p.textureSheetAnimation; t.enabled = true; t.numTilesX = t.numTilesY = n; t.animation = ParticleSystemAnimationType.WholeSheet; t.frameOverTime = 0f; t.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f); }
        static void Curves(ParticleSystem p, float from, float to)
        {
            var s = p.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from / to, 0f, 3f), new Keyframe(1f, 1f, 0.2f, 0f)));
            var c = p.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.04f), new GradientAlphaKey(0.45f, 0.4f), new GradientAlphaKey(0f, 1f) }); c.color = g;
        }
        static void Bounce(ParticleSystem p, float bounce) { var c = p.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.mode = ParticleSystemCollisionMode.Collision3D; c.quality = ParticleSystemCollisionQuality.Low; c.bounce = bounce; c.dampen = 0.4f; c.lifetimeLoss = 0.1f; }
        static void Solid(ParticleSystem p) { var m = p.main; m.gravityModifier = 1f; m.startRotation3D = true; var r = p.rotationOverLifetime; r.enabled = true; r.separateAxes = true; r.x = r.y = r.z = new ParticleSystem.MinMaxCurve(-9f, 9f); Bounce(p, 0.25f); }

        /// <summary>1 outdoors, about a tenth under a roof. Smoke must not glow in dark rooms.</summary>
        public float Openness(Vector3 p) => Sun != null && Physics.RaycastNonAlloc(p, -Sun.transform.forward, one, 60f, 1, QueryTriggerInteraction.Ignore) > 0 ? (Peak > 100f ? 0.32f : 0.2f) : 1f;

        void Puff(Vector3 at, Vector3 velocity, float size, float life, Color colour, float light)
        {
            smoke.Emit(new ParticleSystem.EmitParams { position = at, velocity = velocity, startSize = size * 3.2f, startLifetime = life, startColor = new Color(colour.r * light, colour.g * light, colour.b * light, colour.a), rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-25f, 25f), applyShapeToPosition = false }, 1);
        }

        public void Muzzle(Vector3 at, Vector3 forward, float power, bool suppressed = false)
        {
            float light = Openness(at); bool calm = GameOptions.ReducedFlash;
            if (!suppressed) glow.Emit(new ParticleSystem.EmitParams { position = at + forward * 0.05f, velocity = forward * 2f, startSize = (calm ? 0.16f : 0.34f) * power, startLifetime = calm ? 0.09f : 0.035f, startColor = Color.white * (calm ? 0.25f : 1f), rotation = Random.Range(0f, 360f) }, 1);
            int n = Mathf.RoundToInt(3 + 5 * power);
            for (int i = 0; i < n; i++) Puff(at + forward * (0.04f + i * 0.05f), forward * Random.Range(1.5f, 7f) * power + Random.insideUnitSphere * 0.35f + Vector3.up * 0.15f, Random.Range(0.05f, 0.11f) * power, Random.Range(0.5f, 1.3f), new Color(0.62f, 0.60f, 0.57f, 0.16f), light);
            if (!suppressed && !calm) Sparks(at, forward, 3, 9f, 16f, 0.12f);
        }

        void Sparks(Vector3 at, Vector3 axis, int count, float slow, float fast, float life)
        {
            for (int i = 0; i < count; i++) sparks.Emit(new ParticleSystem.EmitParams { position = at, velocity = (axis + Random.insideUnitSphere * 0.75f).normalized * Random.Range(slow, fast), startSize = Random.Range(0.004f, 0.011f), startLifetime = life * Random.Range(0.5f, 1.6f), startColor = new Color(1f, Random.Range(0.45f, 0.8f), 0.25f, 1f) }, 1);
        }

        public void Tracer(Vector3 from, Vector3 to, float speed)
        {
            var d = to - from; float length = d.magnitude; if (length < 4f) return; d /= length;
            tracers.Emit(new ParticleSystem.EmitParams { position = from + d * 1.5f, velocity = d * Mathf.Min(speed, 420f), startSize = 0.022f, startLifetime = length / Mathf.Min(speed, 420f), startColor = new Color(1f, 0.72f, 0.36f, 0.7f) }, 1);
        }

        static void Fade(ParticleSystem p) { var c = p.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(1f, 0.82f), new GradientAlphaKey(0f, 1f) }); c.color = g; }

        /// <summary>Throws out a spent case. Length 0 is a shotgun shell, anything else a brass case that long.</summary>
        public void Eject(Vector3 at, Quaternion turn, Vector3 velocity, float length = 0f)
        {
            bool shell = length <= 0f; var source = shell ? Casing : Brass; if (source == null) return; var pool = shell ? casings : brass; ref int next = ref (shell ? ref nextCasing : ref nextBrass); var body = pool[next];
            if (body == null)
            {
                var g = Instantiate(source, transform); g.name = "Casing"; g.SetActive(true); foreach (var old in g.GetComponentsInChildren<Collider>()) Destroy(old); var c = g.AddComponent<CapsuleCollider>(); c.direction = 2; c.radius = shell ? 0.0105f : 0.14f; c.height = shell ? 0.068f : 1f; g.layer = 2;
                body = g.AddComponent<Rigidbody>(); body.mass = 0.012f; body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; body.interpolation = RigidbodyInterpolation.Interpolate; pool[next] = body;
            }
            next = (next + 1) % MaxCasings; if (!shell) body.transform.localScale = new Vector3(Mathf.Max(length, 0.034f), Mathf.Max(length, 0.034f), length); body.transform.SetPositionAndRotation(at, turn); body.position = at; body.rotation = turn; body.linearVelocity = velocity; body.angularVelocity = turn * new Vector3(Random.Range(-25f, 25f), Random.Range(-14f, 14f), 0f);
        }

        /// <summary>A grenade or charge going off: light, fireball, sparks, thrown dirt and a rolling dust cloud.</summary>
        public void Explosion(Vector3 at, float power)
        {
            float light = Openness(at + Vector3.up * 0.4f); bool calm = GameOptions.ReducedFlash;
            if (blast == null) { blast = new GameObject("BlastLight").AddComponent<Light>(); blast.transform.SetParent(transform, false); blast.type = LightType.Point; blast.gameObject.AddComponent<HDAdditionalLightData>(); blast.lightUnit = LightUnit.Lumen; blast.color = new Color(1f, 0.66f, 0.34f); }
            blast.transform.position = at + Vector3.up * 0.6f; blast.range = 26f * power; blastPower = 1600000f * power * Glare * (Peak > 100f ? 1f : light); blastAge = 0f;
            for (int i = 0; i < (calm ? 2 : 14); i++) glow.Emit(new ParticleSystem.EmitParams { position = at + Vector3.up * 0.3f + Random.insideUnitSphere * 0.5f * power, velocity = Random.insideUnitSphere * 5f + Vector3.up * 3f, startSize = Random.Range(1.4f, 3.4f) * power, startLifetime = Random.Range(0.08f, 0.30f), startColor = Color.white * (calm ? 0.2f : 1f), rotation = Random.Range(0f, 360f) }, 1);
            Sparks(at + Vector3.up * 0.1f, Vector3.up * 0.6f, 60, 6f, 26f, 0.5f);
            for (int i = 0; i < 26; i++) { float turn = Random.Range(0f, 6.283f); var d = new Vector3(Mathf.Cos(turn), Random.Range(0.02f, 0.14f), Mathf.Sin(turn)); Puff(at + d * 0.5f, d * Random.Range(7f, 17f) * power, Random.Range(0.45f, 0.9f) * power, Random.Range(1.8f, 4.2f), new Color(0.44f, 0.40f, 0.35f, 0.5f), light); } // dust racing along the ground
            for (int i = 0; i < 52; i++) { var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 1.3f + 0.2f; Puff(at + d * 0.3f, d * Random.Range(2f, 14f) * power, Random.Range(0.45f, 1.15f) * power, Random.Range(2.2f, 5.5f), i % 3 == 0 ? new Color(0.13f, 0.12f, 0.11f, 0.75f) : new Color(0.42f, 0.39f, 0.35f, 0.58f), light); }
            Fly(chips, at + Vector3.up * 0.1f, Vector3.up * 1.6f, 46, Vector3.one * 0.022f);
            if (Physics.RaycastNonAlloc(at + Vector3.up * 0.3f, Vector3.down, one, 1.5f, 1, QueryTriggerInteraction.Ignore) > 0) Hole(ConcreteHoles, new Impact { Point = one[0].point, Normal = one[0].normal, Collider = one[0].collider }, 1.7f * power, 1f);
            Struck?.Invoke(at, SurfaceKind.Dirt, 1f);
        }

        /// <summary>A flash grenade: a white pop and a thin puff.</summary>
        public void Pop(Vector3 at)
        {
            if (!GameOptions.ReducedFlash) for (int i = 0; i < 3; i++) glow.Emit(new ParticleSystem.EmitParams { position = at + Vector3.up * 0.1f, startSize = 1.6f, startLifetime = 0.06f, startColor = Color.white, rotation = Random.Range(0f, 360f) }, 1);
            for (int i = 0; i < 10; i++) Puff(at, Random.insideUnitSphere * 3f + Vector3.up, 0.14f, 1.2f, new Color(0.8f, 0.8f, 0.8f, 0.3f), Openness(at + Vector3.up * 0.3f)); Sparks(at, Vector3.up, 20, 3f, 10f, 0.3f);
        }

        /// <summary>Adds to a standing smoke screen. Called every frame while it fills up.</summary>
        public void Veil(Vector3 centre, float radius, float life, int count)
        {
            float light = Openness(centre);
            for (int i = 0; i < count; i++) { var p = Random.insideUnitSphere * radius; p.y *= 0.62f; float lit = Mathf.Clamp01(0.5f + 0.32f * p.y / (radius * 0.62f) + (Sun != null ? 0.38f * Vector3.Dot(p / radius, -Sun.transform.forward) : 0f)), shade = Mathf.Lerp(0.34f, 0.60f, lit) * Random.Range(0.94f, 1.06f) * Mathf.Lerp(light, Openness(centre + p), 0.7f); veil.Emit(new ParticleSystem.EmitParams { position = centre + p, velocity = p.normalized * 0.12f, startSize = Random.Range(2.2f, 3.6f), startLifetime = life * Random.Range(0.88f, 1f), startColor = new Color(shade, shade, shade * 1.02f, 0.62f), rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-7f, 7f) }, 1); }
        }
        public void ClearAir() { veil.Clear(); smoke.Clear(); }

        /// <param name="power">1 = rifle bullet, about 0.35 for one shotgun pellet.</param>
        public void Impact(in Impact i, SurfaceKind kind, float power)
        {
            if (!i.Exit) Struck?.Invoke(i.Point, kind, power);
            float light = Openness(i.Point + i.Normal * 0.05f); var bounce = Vector3.Reflect(i.Direction, i.Normal); var side = (i.Normal * 1.4f + bounce).normalized;
            switch (kind)
            {
                case SurfaceKind.Metal:
                    if (!GameOptions.ReducedFlash) glow.Emit(new ParticleSystem.EmitParams { position = i.Point + i.Normal * 0.02f, startSize = 0.09f * power, startLifetime = 0.03f, startColor = Color.white * 0.8f, rotation = Random.Range(0f, 360f) }, 1);
                    Sparks(i.Point + i.Normal * 0.01f, side, Mathf.CeilToInt(11 * power), 3f, 13f, 0.32f); Dust(i, side, new Color(0.40f, 0.36f, 0.32f, 0.16f), 2, power * 0.7f, light); Hole(MetalHoles, i, 0.075f, power); break;
                case SurfaceKind.Wood:
                    Dust(i, side, new Color(0.46f, 0.35f, 0.24f, 0.24f), 4, power, light); Fly(splinters, i.Point, side, Mathf.CeilToInt(7 * power), new Vector3(0.004f, 0.004f, 0.035f)); Hole(WoodHoles, i, 0.14f, power); break;
                case SurfaceKind.Flesh:
                    if (!GameOptions.Blood) { Dust(i, side, new Color(0.5f, 0.48f, 0.44f, 0.2f), 2, power, light); break; }
                    for (int k = 0; k < 3; k++) Puff(i.Point, i.Direction * Random.Range(0.5f, 2.2f) + Random.insideUnitSphere * 0.5f, 0.05f * power + 0.02f, 0.4f, new Color(0.22f, 0.012f, 0.01f, 0.42f), light);
                    if (Physics.RaycastNonAlloc(i.Point, (i.Direction + Vector3.down * 0.4f).normalized, one, 3f, 1, QueryTriggerInteraction.Ignore) > 0) Hole(BloodMarks, new Impact { Point = one[0].point, Normal = one[0].normal, Collider = one[0].collider }, 0.42f, power); break;
                case SurfaceKind.Fabric: Dust(i, side, new Color(0.30f, 0.29f, 0.27f, 0.22f), 3, power, light); Hole(WoodHoles, i, 0.03f, power); break;
                case SurfaceKind.Water: for (int k = 0; k < 6; k++) Puff(i.Point, Vector3.up * Random.Range(1.5f, 4f) + Random.insideUnitSphere * 0.5f, 0.05f * power, 0.5f, new Color(0.75f, 0.8f, 0.85f, 0.4f), light); break;
                case SurfaceKind.Glass: Sparks(i.Point, side, 3, 2f, 6f, 0.2f); Fly(chips, i.Point, side, Mathf.CeilToInt(8 * power), new Vector3(0.012f, 0.002f, 0.01f)); break;
                case SurfaceKind.Dirt: case SurfaceKind.Sand: case SurfaceKind.Snow:
                    var c = kind == SurfaceKind.Snow ? new Color(0.85f, 0.88f, 0.92f, 0.5f) : kind == SurfaceKind.Sand ? new Color(0.60f, 0.50f, 0.36f, 0.45f) : new Color(0.27f, 0.21f, 0.15f, 0.5f);
                    for (int k = 0; k < Mathf.CeilToInt(8 * power); k++) Puff(i.Point, i.Normal * Random.Range(1f, 5f) * Mathf.Sqrt(power) + Random.insideUnitSphere * 0.8f, 0.05f + 0.04f * power, Random.Range(0.6f, 1.6f), c, light);
                    Fly(chips, i.Point, i.Normal, Mathf.CeilToInt(6 * power), Vector3.one * 0.01f); break;
                default:
                    Dust(i, side, kind == SurfaceKind.Plaster ? new Color(0.78f, 0.76f, 0.71f, 0.42f) : new Color(0.55f, 0.53f, 0.49f, 0.36f), 6, power, light); Fly(chips, i.Point, side, Mathf.CeilToInt(8 * power), Vector3.one * 0.009f); if (Random.value < 0.35f) Sparks(i.Point, side, 2, 2f, 7f, 0.15f); Hole(ConcreteHoles, i, 0.13f, power); break;
            }
        }

        void Dust(in Impact i, Vector3 side, Color c, int n, float power, float light)
        {
            for (int k = 0; k < Mathf.CeilToInt(n * Mathf.Sqrt(power)); k++) Puff(i.Point + i.Normal * 0.03f, side * Random.Range(0.6f, 4.2f) * Mathf.Sqrt(power) + Random.insideUnitSphere * 0.45f, (0.035f + 0.07f * power) * Random.Range(0.7f, 1.3f), Random.Range(0.6f, 1.9f), c, light);
        }
        static void Fly(ParticleSystem p, Vector3 at, Vector3 axis, int n, Vector3 size)
        {
            for (int k = 0; k < n; k++) p.Emit(new ParticleSystem.EmitParams { position = at + axis * 0.02f, velocity = (axis + Random.insideUnitSphere * 0.8f) * Random.Range(1.2f, 5f), startSize3D = size * Random.Range(0.5f, 1.7f), startLifetime = Random.Range(0.9f, 2.4f), rotation3D = Random.insideUnitSphere * 180f }, 1);
        }

        void Hole(Material[] set, in Impact i, float size, float power)
        {
            if (set == null || set.Length == 0 || i.Collider == null) return;
            var d = decals[nextDecal];
            if (d == null) { var fresh = new GameObject("Hole"); fresh.SetActive(false); d = fresh.AddComponent<DecalProjector>(); d.gameObject.layer = 2; decals[nextDecal] = d; DecalCount++; }
            nextDecal = (nextDecal + 1) % MaxDecals; float s = size * Mathf.Lerp(0.55f, 1f, power) * Random.Range(0.85f, 1.2f);
            d.transform.SetParent(i.Collider.gameObject.isStatic ? transform : i.Collider.transform, true); d.transform.SetPositionAndRotation(i.Point, Quaternion.LookRotation(-i.Normal) * Quaternion.Euler(0f, 0f, set == WoodHoles ? Random.Range(-12f, 12f) : Random.Range(0f, 360f)));
            d.scaleMode = DecalScaleMode.InheritFromHierarchy; var l = d.transform.lossyScale; d.transform.localScale = Vector3.Scale(d.transform.localScale, new Vector3(1f / l.x, 1f / l.y, 1f / l.z));
            d.pivot = Vector3.zero; d.size = new Vector3(s, s, 0.06f); d.material = set[Random.Range(0, set.Length)]; d.drawDistance = 45f; d.fadeFactor = 1f; d.gameObject.SetActive(true);
        }
    }
}
