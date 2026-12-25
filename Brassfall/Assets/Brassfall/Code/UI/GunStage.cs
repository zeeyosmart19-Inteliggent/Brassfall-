using Brassfall.Characters;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>A small photo studio far below the map. It shows the real gun, slowly turning, inside the shop. Dragging turns it by hand. It only works while it is on screen.</summary>
    public sealed class GunStage : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler
    {
        /// <summary>Nothing of the match is on this layer, and the player's camera leaves it out.</summary>
        public const int Layer = 10; const uint Lit = 1u << 7;
        public RawImage Picture; Transform room, table; Camera eye; RenderTexture film; string wanted; GameObject shown; string id; float yaw, pitch, size = 1f; bool held;

        /// <summary>A gun by its name, or any other thing. Null for both clears the table.</summary>
        public void Show(string gun, GameObject thing) { if (gun != null && gun == id) return; Clear(); id = wanted = gun; yaw = 28f; pitch = 0f; if (gun == null && thing != null) Put(thing); Picture.color = shown != null ? Color.white : new Color(1f, 1f, 1f, 0.02f); if (gun != null) GunStore.Want(gun, false); }
        /// <summary>Something is on the table.</summary>
        public bool Full => shown != null;
        void Clear() { if (shown != null) Destroy(shown); shown = null; wanted = id = null; }

        void Put(GameObject source)
        {
            if (room == null) Build(); shown = Instantiate(source, table); shown.transform.SetLocalPositionAndRotation(Vector3.zero, source.transform.localRotation); shown.SetActive(true); table.localRotation = Quaternion.identity; bool any = false; var b = new Bounds();
            foreach (var r in shown.GetComponentsInChildren<Renderer>()) { r.gameObject.layer = Layer; r.renderingLayerMask = Lit; r.shadowCastingMode = ShadowCastingMode.Off; if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; } }
            foreach (var c in shown.GetComponentsInChildren<Collider>()) Destroy(c); foreach (var c in shown.GetComponentsInChildren<Rigidbody>()) Destroy(c); shown.transform.position += table.position - b.center; size = Mathf.Max(b.size.z, b.size.x, b.size.y * 1.9f); Picture.color = Color.white;
        }

        void Build()
        {
            room = new GameObject("GunStage").transform; room.position = new Vector3(0f, -900f, 0f); table = new GameObject("Table").transform; table.SetParent(room, false); if (Camera.main != null) Camera.main.cullingMask &= ~(1 << Layer);
            film = new RenderTexture(1416, 804, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "GunStage" }; Picture.texture = film;
            eye = new GameObject("StageCamera").AddComponent<Camera>(); eye.transform.SetParent(room, false); eye.fieldOfView = 20f; eye.nearClipPlane = 0.05f; eye.farClipPlane = 20f; eye.cullingMask = 1 << Layer; eye.targetTexture = film; eye.allowDynamicResolution = false;
            var hd = eye.gameObject.AddComponent<HDAdditionalCameraData>(); hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing; hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color; hd.backgroundColorHDR = new Color(0.040f, 0.046f, 0.052f); hd.volumeLayerMask = 1 << Layer; hd.volumeAnchorOverride = room; hd.customRenderingSettings = true;
            foreach (var f in new[] { FrameSettingsField.ShadowMaps, FrameSettingsField.ContactShadows, FrameSettingsField.SSR, FrameSettingsField.SSGI, FrameSettingsField.SSAO, FrameSettingsField.Volumetrics, FrameSettingsField.AtmosphericScattering, FrameSettingsField.Decals, FrameSettingsField.MotionVectors, FrameSettingsField.Bloom, FrameSettingsField.DepthOfField, FrameSettingsField.MotionBlur, FrameSettingsField.Water, FrameSettingsField.VolumetricClouds, FrameSettingsField.ReflectionProbe, FrameSettingsField.PlanarProbe, FrameSettingsField.AdaptiveProbeVolume }) { hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = true; hd.renderingPathCustomFrameSettings.SetEnabled(f, false); }
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.LightLayers] = true; hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.LightLayers, true);
            var look = new GameObject("StageLook") { layer = Layer }.AddComponent<Volume>(); look.transform.SetParent(room, false); look.isGlobal = true; look.priority = 100f; var p = look.profile; var e = p.Add<Exposure>(true); e.mode.Override(ExposureMode.Fixed); e.fixedExposure.Override(7.1f);
            var env = p.Add<VisualEnvironment>(true); env.skyType.Override((int)SkyType.Gradient); env.skyAmbientMode.Override(SkyAmbientMode.Dynamic); var sky = p.Add<GradientSky>(true); sky.top.Override(new Color(0.9f, 0.96f, 1.05f) * 520f); sky.middle.Override(new Color(0.55f, 0.58f, 0.62f) * 190f); sky.bottom.Override(new Color(0.42f, 0.36f, 0.30f) * 60f); sky.gradientDiffusion.Override(2.2f); p.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            Lamp(new Vector3(-1.1f, 1.5f, -1.5f), 5200f, new Color(1f, 0.95f, 0.88f)); Lamp(new Vector3(1.6f, 0.5f, -1.0f), 1700f, new Color(0.80f, 0.90f, 1f)); Lamp(new Vector3(0.5f, 1.1f, 1.7f), 4200f, new Color(1f, 0.86f, 0.66f));
        }
        void Lamp(Vector3 at, float power, Color colour)
        {
            var l = new GameObject("Lamp").AddComponent<Light>(); l.transform.SetParent(room, false); l.transform.localPosition = at; l.transform.localRotation = Quaternion.LookRotation(-at); l.type = LightType.Rectangle; l.areaSize = new Vector2(0.9f, 0.6f); var d = l.gameObject.AddComponent<HDAdditionalLightData>(); d.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)Lit; l.lightUnit = LightUnit.Lumen; l.intensity = power; l.range = 8f; l.color = colour; l.shadows = LightShadows.None;
        }

        void Update()
        {
            if (wanted != null) { var made = GunStore.Get(wanted, false); if (made != null) { wanted = null; Put(made.transform.Find("Model").gameObject); } }
            if (eye == null) return; bool on = shown != null; eye.enabled = on && (Time.frameCount & 1) == 0; if (!on) return; if (!held) yaw += Time.unscaledDeltaTime * 22f; if (!held) pitch = Mathf.MoveTowards(pitch, 0f, Time.unscaledDeltaTime * 12f);
            // The barrel points to the left at the start, as in a catalogue.
            table.localRotation = Quaternion.Euler(pitch, 0f, 0f) * Quaternion.Euler(0f, -90f + yaw, 0f); float far = size * 0.5f / Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) / eye.aspect * 1.12f + size * 0.12f; eye.transform.localPosition = new Vector3(0f, far * 0.16f, -far); eye.transform.localRotation = Quaternion.LookRotation(-eye.transform.localPosition);
        }
        public void OnBeginDrag(PointerEventData e) => held = true;
        public void OnDrag(PointerEventData e) { yaw -= e.delta.x * 0.4f; pitch = Mathf.Clamp(pitch + e.delta.y * 0.25f, -60f, 60f); }
        public void OnEndDrag(PointerEventData e) => held = false;
        void OnDisable() { held = false; if (eye != null) eye.enabled = false; }
        void OnDestroy() { if (room != null) Destroy(room.gameObject); if (film != null) film.Release(); }
    }
}
