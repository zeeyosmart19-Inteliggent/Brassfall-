using System.IO;
using System.Linq;
using Brassfall.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    /// <summary>The app icon picture: one of the game's guns, photographed inside one of its maps.
    /// Batch: -executeMethod Brassfall.Editor.IconShot.Run [-iconScene name] [-iconView label] [-iconGun id] [-iconOut file]</summary>
    public static class IconShot
    {
        static float Num(string name, float fallback) => float.Parse(Capture.Arg(name, fallback.ToString(System.Globalization.CultureInfo.InvariantCulture)), System.Globalization.CultureInfo.InvariantCulture);

        public static void Run()
        {
            EditorSceneManager.OpenScene($"Assets/Brassfall/Maps/{Capture.Arg("-iconScene", "RedQuarry")}.unity");
            Capture.InstantExposure();
            var views = Object.FindObjectsByType<CaptureViewpoint>().OrderBy(v => v.Label).ToArray();
            Debug.Log("ICON_VIEWS " + string.Join(",", views.Select(v => v.Label)));
            var view = views.FirstOrDefault(v => v.Label == Capture.Arg("-iconView", "")) ?? views.First();
            view.transform.Rotate(0f, Num("-iconTurn", 0f), 0f, Space.World);
            view.FieldOfView = Num("-iconFov", 30f);
            var eye = view.transform;

            var prefab = Resources.Load<GameObject>("Guns/" + Capture.Arg("-iconGun", "corvane_ar1"));
            var table = new GameObject("IconTable").transform;
            var gun = Object.Instantiate(prefab.transform.Find("Model").gameObject, table);
            gun.transform.SetLocalPositionAndRotation(Vector3.zero, prefab.transform.Find("Model").localRotation);
            var parts = gun.GetComponentsInChildren<Renderer>();
            var box = parts[0].bounds; foreach (var r in parts) { box.Encapsulate(r.bounds); r.shadowCastingMode = ShadowCastingMode.On; }
            gun.transform.position -= box.center;

            // The barrel rises to the upper right, turned a little towards the camera so the gun has depth.
            float far = box.size.z * 0.5f / Mathf.Tan(view.FieldOfView * 0.5f * Mathf.Deg2Rad) * Num("-iconFill", 0.95f);
            table.position = eye.position + eye.forward * far;
            table.rotation = eye.rotation * Quaternion.Euler(0f, 0f, Num("-iconRoll", 38f)) * Quaternion.Euler(0f, Num("-iconYaw", 112f), 0f);

            var dof = new GameObject("IconFocus").AddComponent<Volume>(); dof.isGlobal = true; dof.priority = 102f;
            var d = dof.profile.Add<DepthOfField>(false);
            d.focusMode.Override(DepthOfFieldMode.Manual);
            d.nearFocusStart.Override(0f); d.nearFocusEnd.Override(0.05f);
            d.farFocusStart.Override(far + 0.6f); d.farFocusEnd.Override(far + 6f); d.farMaxBlur = Num("-iconBlur", 6f);

            float power = Num("-iconPower", 1f);
            Lamp(eye, table.position, new Vector3(-0.9f, 0.9f, -0.9f), 5200f * power, new Color(1f, 0.93f, 0.82f));
            Lamp(eye, table.position, new Vector3(1.0f, 0.6f, 0.8f), 7000f * power, new Color(1f, 0.78f, 0.52f));
            Lamp(eye, table.position, new Vector3(0.8f, -0.7f, -0.9f), 1400f * power, new Color(0.72f, 0.84f, 1f));

            string file = Path.GetFullPath(Capture.Arg("-iconOut", "../captures/icon/shot.png"));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            Capture.Shoot(view, 2048, 2048, file);
            Debug.Log("ICON_OK " + file);
            Batch.Exit(0);
        }

        /// <summary>Cuts the photograph into the icon: the rounded Mac shape, and a full square kept for iPad. -iconIn file</summary>
        public static void Compose()
        {
            var shot = new Texture2D(2, 2, TextureFormat.RGB24, false);
            shot.LoadImage(File.ReadAllBytes(Capture.Arg("-iconIn", "../captures/icon/shot.png")));
            Save("Assets/Brassfall/Art/Icon/AppIcon.png", shot, 824, 185f, TextureFormat.RGBA32);
            Save("Assets/Brassfall/Art/Icon/AppIcon_iOS.png", shot, 1024, 0f, TextureFormat.RGB24);
            Object.DestroyImmediate(shot);
            AssetDatabase.Refresh();
            Batch.Exit(0);
        }

        static void Save(string path, Texture2D shot, int side, float radius, TextureFormat format)
        {
            var icon = new Texture2D(1024, 1024, format, false);
            int edge = (1024 - side) / 2;
            for (int y = 0; y < 1024; y++)
                for (int x = 0; x < 1024; x++)
                {
                    float u = (x - edge + 0.5f) / side, v = (y - edge + 0.5f) / side;
                    var c = Color.black; int n = 0;
                    // Four samples per pixel keep the thin parts of the gun smooth. The crop centres the gun.
                    for (int i = 0; i < 4; i++) { c += shot.GetPixelBilinear(0.022f + 0.943f * (u + ((i & 1) - 0.5f) * 0.5f / side), 0.055f + 0.943f * (v + ((i >> 1) - 0.5f) * 0.5f / side)); n++; }
                    c /= n;
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - 512f) - (side * 0.5f - radius), 0f), dy = Mathf.Max(Mathf.Abs(y + 0.5f - 512f) - (side * 0.5f - radius), 0f);
                    c.a = radius > 0f ? Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f) : 1f;
                    icon.SetPixel(x, y, c.a > 0f ? c : Color.clear);
                }
            File.WriteAllBytes(path, icon.EncodeToPNG());
            Object.DestroyImmediate(icon);
        }

        static void Lamp(Transform eye, Vector3 target, Vector3 offset, float lumens, Color colour)
        {
            var light = new GameObject("IconLamp").AddComponent<Light>();
            light.transform.position = target + eye.rotation * offset;
            light.transform.rotation = Quaternion.LookRotation(target - light.transform.position);
            light.type = LightType.Rectangle; light.areaSize = new Vector2(0.7f, 0.5f);
            light.gameObject.AddComponent<HDAdditionalLightData>();
            light.lightUnit = LightUnit.Lumen; light.intensity = lumens; light.range = 5f; light.color = colour;
        }
    }
}
