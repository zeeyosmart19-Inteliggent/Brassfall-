using UnityEngine;

namespace Brassfall.Modes
{
    /// <summary>A flag that moves in the wind, or drags behind whoever carries it.</summary>
    public sealed class FlagCloth : MonoBehaviour
    {
        public MeshFilter Cloth; public Transform Stand; public const int Wide = 18, High = 10; public const float Width = 1.15f, Height = 0.72f;
        Mesh mesh; Vector3[] at; Vector3 was; float speed;

        /// <summary>The flat cloth: starts at the pole, points along +X. Both faces are drawn by a double sided material.</summary>
        public static Mesh Flat()
        {
            var m = new Mesh { name = "Flag" }; var p = new Vector3[(Wide + 1) * (High + 1)]; var uv = new Vector2[p.Length]; var t = new int[Wide * High * 6]; int n = 0;
            for (int y = 0; y <= High; y++) for (int x = 0; x <= Wide; x++) { int i = y * (Wide + 1) + x; uv[i] = new Vector2(x / (float)Wide, y / (float)High); p[i] = new Vector3(uv[i].x * Width, (uv[i].y - 1f) * Height, 0f); if (x == Wide || y == High) continue; t[n++] = i; t[n++] = i + Wide + 1; t[n++] = i + 1; t[n++] = i + 1; t[n++] = i + Wide + 1; t[n++] = i + Wide + 2; }
            m.vertices = p; m.uv = uv; m.triangles = t; m.RecalculateNormals(); m.RecalculateTangents(); m.bounds = new Bounds(new Vector3(Width * 0.5f, -Height * 0.5f, 0f), new Vector3(Width * 2.2f, Height * 3f, Width * 1.6f)); return m;
        }

        void OnEnable() { was = transform.position; speed = 0f; }
        void OnDestroy() { if (mesh != null) Destroy(mesh); }
        void LateUpdate()
        {
            if (Cloth == null) return; if (mesh == null) { mesh = Flat(); mesh.MarkDynamic(); at = mesh.vertices; Cloth.sharedMesh = mesh; }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f), now = Time.time; var moved = transform.position - was; was = transform.position; speed = Mathf.Lerp(speed, Mathf.Clamp(moved.magnitude / dt, 0f, 8f), 1f - Mathf.Exp(-6f * dt));
            float gust = 0.65f + 0.35f * Mathf.PerlinNoise(now * 0.35f, 3.7f), wind = Mathf.Clamp01(gust * 0.75f + speed * 0.1f), rate = 5.2f + speed * 1.1f;
            for (int y = 0; y <= High; y++) for (int x = 0; x <= Wide; x++)
            {   // Free at the far edge, tied at the pole. The slower the air, the more the far edge hangs.
                float u = x / (float)Wide, v = y / (float)High, k = u * (0.35f + 0.65f * u); float wave = Mathf.Sin(u * 7.2f - now * rate + v * 0.9f) * 0.085f + Mathf.Sin(u * 12.5f - now * rate * 1.55f + v * 2.3f) * 0.028f; float sag = (1f - wind) * u * u * 0.62f;
                at[y * (Wide + 1) + x] = new Vector3(u * Width * Mathf.Lerp(0.80f, 0.965f, wind), (v - 1f) * Height - sag - u * (1f - v) * 0.03f, k * wave * (0.5f + wind) * 1.35f);
            }
            mesh.vertices = at; mesh.RecalculateNormals(); mesh.RecalculateTangents();
        }
    }
}
