using System;
using System.Collections;
using Brassfall.Core;
using Brassfall.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Brassfall.UI
{
    /// <summary>With "-bfSwitch folder" a build does what a person does: picks a map card, presses PLAY, looks around, plays again and leaves, for every map in one sitting, and measures whether the map is really drawn. A map opened on its own proves nothing about one opened from another.</summary>
    public sealed class SwitchRun : MonoBehaviour
    {
        string dir; int bad, shot, blind;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-bfSwitch"); if (i < 0 || i + 1 >= a.Length) return; var g = new GameObject("SwitchRun"); DontDestroyOnLoad(g); g.AddComponent<SwitchRun>().dir = a[i + 1]; }

        static GameUi Ui => FindAnyObjectByType<GameUi>();
        IEnumerator Ready() { yield return new WaitForSecondsRealtime(0.5f); while (Ui == null) yield return null; yield return new WaitForSecondsRealtime(2.5f); }

        /// <summary>Takes one picture as it is and one with the whole map hidden. If both look alike, the map was not there to begin with.</summary>
        IEnumerator Look(string label)
        {
            var cam = Camera.main; float yaw = 0f; var ui = Ui; if (ui.Match.Running && ui.Player != null) { yaw = ui.Player.State.Yaw; ui.Player.Script = () => new PlayerInput { Yaw = yaw }; if (ui.Match.Me != null) ui.Match.Me.Puppet = true; yield return new WaitForSeconds(1f); }
            yield return new WaitForEndOfFrame(); var with = ScreenCapture.CaptureScreenshotAsTexture(); System.IO.File.WriteAllBytes($"{dir}/{shot++:00}_{label}.jpg", with.EncodeToJPG(80));
            if (with.GetPixel(with.width / 2, with.height / 3).maxColorComponent + with.GetPixel(with.width / 5, with.height * 9 / 10).maxColorComponent + with.GetPixel(with.width * 9 / 10, with.height / 2).maxColorComponent < 0.001f) { Destroy(with); blind++; Debug.Log("SWITCH BLIND (screen off) " + label); yield break; }
            var hidden = new System.Collections.Generic.List<MeshRenderer>(); int all = 0; foreach (var r in FindObjectsByType<MeshRenderer>()) { all++; if (r.forceRenderingOff || r.GetComponentInParent<Brassfall.Characters.ViewModel>() != null) continue; r.forceRenderingOff = true; hidden.Add(r); }
            yield return null; yield return null; yield return new WaitForEndOfFrame(); var bare = ScreenCapture.CaptureScreenshotAsTexture(); foreach (var r in hidden) if (r != null) r.forceRenderingOff = false;
            float sum = 0f; int n = 0; for (int y = 0; y < 30; y++) for (int x = 0; x < 48; x++) { float u = (x + 0.5f) / 48f, v = 0.1f + y / 30f * 0.8f; var p = with.GetPixelBilinear(u, v); var q = bare.GetPixelBilinear(u, v); if (Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b) > 0.10f) sum++; n++; }
            Destroy(with); Destroy(bare); float share = sum / n; Debug.Log($"SWITCH {label} scene {SceneManager.GetActiveScene().name} map fills {share * 100f:0}% of the picture, {hidden.Count}/{all} objects"); if (share < 0.25f) { bad++; Debug.Log("SWITCH EMPTY " + label); }
        }

        /// <summary>Empties the list of still objects that the engine keeps on the graphics chip, which is what a chip does that lost its memory. A map that lives through this needs no such list.</summary>
        static string Wipe()
        {
            const System.Reflection.BindingFlags any = (System.Reflection.BindingFlags)62; object Of(object o, Type t, string name) { var p = t.GetProperty(name, any); return p != null ? p.GetValue(o) : t.GetField(name, any)?.GetValue(o); } Type drawer = null; foreach (var lib in AppDomain.CurrentDomain.GetAssemblies()) drawer ??= lib.GetType("UnityEngine.Rendering.GPUResidentDrawer"); if (drawer == null) return "no such class"; var it = Of(null, drawer, "s_Instance"); if (it == null) return "no list in use";
            var data = Of(it, drawer, "m_InstanceDataSystem"); var store = Of(data, data.GetType(), "gpuBuffer"); var b = (GraphicsBuffer)Of(store, store.GetType(), "nativeBuffer"); b.SetData(new uint[b.count]); return $"emptied {b.count * 4 / 1024} KB";
        }

        /// <summary>One long sitting: a map picked from another one, a real fight, then everything a person may change on the way.</summary>
        IEnumerator Abuse()
        {
            int m = (MapList.Now + 1) % MapList.All.Length; foreach (var c in FindObjectsByType<MapCard>()) if (c.Map == m) c.GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); GameObject.Find("Rounds").transform.GetChild(0).GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); yield return Ready(); Ui.Play(GameMode.Crossfire, 8); yield return Look("start");
            for (int i = 0; i < 6; i++) { yield return new WaitForSeconds(10f); yield return Look($"fight_{(i + 1) * 10}s"); }
            int q0 = QualitySettings.GetQualityLevel(); for (int q = 0; q < QualitySettings.names.Length; q++) { int to = (q0 + q + 1) % QualitySettings.names.Length; QualitySettings.SetQualityLevel(to, true); yield return new WaitForSecondsRealtime(2f); yield return Look("quality_" + QualitySettings.names[to]); }
            bool steady = GameOptions.SteadyFrames; GameOptions.SteadyFrames = !steady; yield return new WaitForSecondsRealtime(1.5f); yield return Look("pace_other"); GameOptions.SteadyFrames = steady; yield return new WaitForSecondsRealtime(1.5f); yield return Look("pace_back");
            int w = Screen.width, h = Screen.height; Screen.SetResolution(Screen.currentResolution.width, Screen.currentResolution.height, FullScreenMode.FullScreenWindow); yield return new WaitForSecondsRealtime(4f); yield return Look("full_screen"); QualitySettings.SetQualityLevel((q0 + 1) % QualitySettings.names.Length, true); yield return new WaitForSecondsRealtime(2f); QualitySettings.SetQualityLevel(q0, true); yield return new WaitForSecondsRealtime(2f); yield return Look("full_quality"); Screen.SetResolution(w, h, FullScreenMode.Windowed); yield return new WaitForSecondsRealtime(3f); yield return Look("window");
            Ui.SendMessage("ReloadNow"); yield return Ready(); yield return Look("after_menu"); Ui.Play(GameMode.Crossfire, 8); yield return Look("again");
        }

        void End() => Debug.Log(bad > 0 ? $"SWITCH_BAD {bad} of {shot}" : blind > 0 ? $"SWITCH_BLIND {blind} of {shot}, screen was off" : $"SWITCH_OK {shot}");
        IEnumerator Start()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-bfWipe") >= 0) { Application.runInBackground = true; yield return Ready(); Ui.Play(GameMode.Crossfire, 8); yield return Look("before"); yield return new WaitForSeconds(6f); Debug.Log("SWITCH wipe: " + Wipe()); yield return new WaitForSeconds(0.5f); yield return Look("after"); End(); yield return new WaitForSecondsRealtime(1f); Application.Quit(); yield break; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-bfAbuse") >= 0) { Application.runInBackground = true; int was = MapList.Chosen; yield return Ready(); yield return Abuse(); MapList.Chosen = was; PlayerPrefs.Save(); End(); yield return new WaitForSecondsRealtime(1f); Application.Quit(); yield break; }
            Application.runInBackground = true; int keep = MapList.Chosen; yield return Ready(); int count = MapList.All.Length, first = MapList.Now; yield return Look("menu_first");
            for (int k = 1; k <= count; k++)
            {
                int m = (first + k) % count; string name = MapList.All[m].Scene; foreach (var c in FindObjectsByType<MapCard>()) if (c.Map == m) c.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                GameObject.Find("Rounds").transform.GetChild(0).GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); yield return Ready(); yield return Look(name + "_play");
                if (k == 1) { Ui.Show(GameUi.Page.Pause); yield return new WaitForSecondsRealtime(0.5f); Ui.Show(GameUi.Page.None); yield return Look(name + "_paused"); }
                Ui.SendMessage("ReloadNow"); yield return Ready(); yield return Look(name + "_menu");
            }
            MapList.Chosen = keep; PlayerPrefs.Save(); End(); yield return new WaitForSecondsRealtime(1f); Application.Quit();
        }
    }
}
