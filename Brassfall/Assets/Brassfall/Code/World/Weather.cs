using UnityEngine;

namespace Brassfall.World
{
    /// <summary>Rain or snow that follows the camera and stops at roofs.</summary>
    public sealed class Weather : MonoBehaviour
    {
        public Material Drop; public bool Snow; public float Amount = 1f; public Vector3 Wind;
        ParticleSystem system; Camera eye;

        void Start()
        {
            if (Application.isBatchMode || Drop == null) { enabled = false; return; }
            system = gameObject.AddComponent<ParticleSystem>(); system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); float fall = Snow ? 1.3f : 13f, high = 11f;
            var m = system.main; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startSpeed = 0f; m.startLifetime = Snow ? 9f : 1.05f; m.startSize = Snow ? new ParticleSystem.MinMaxCurve(0.012f, 0.03f) : new ParticleSystem.MinMaxCurve(0.006f, 0.011f); m.maxParticles = 4000; m.startColor = Snow ? new Color(1f, 1f, 1f, 0.85f) : new Color(0.75f, 0.82f, 0.9f, 0.32f);
            var e = system.emission; e.rateOverTime = (Snow ? 330f : 2600f) * Amount; var s = system.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = Snow ? new Vector3(26f, 9f, 26f) : new Vector3(26f, 0.5f, 26f); s.position = Vector3.up * (Snow ? 2f : high);
            var v = system.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = Wind.x; v.y = -fall; v.z = Wind.z; if (Snow) { var n = system.noise; n.enabled = true; n.strength = 0.35f; n.frequency = 0.4f; }
            var c = system.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.mode = ParticleSystemCollisionMode.Collision3D; c.quality = ParticleSystemCollisionQuality.Medium; c.maxCollisionShapes = 32; c.lifetimeLoss = 1f; c.bounce = 0f; c.collidesWith = 1; c.radiusScale = 0.1f;
            var r = GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Drop; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.renderMode = Snow ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch; r.velocityScale = 0f; r.lengthScale = 34f; if (!Snow) { r.velocityScale = 0.022f; r.lengthScale = 1f; } system.Play();
        }

        void LateUpdate() { if (eye == null || !eye.isActiveAndEnabled) eye = Camera.main; if (eye != null) transform.position = eye.transform.position + Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up) * 5f; }
    }
}
