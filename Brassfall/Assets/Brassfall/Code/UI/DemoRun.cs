using System;
using System.Collections;
using Brassfall.Characters;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.UI
{
    /// <summary>With "-bfDemo folder" a build plays itself: it shoots, pumps and reloads while taking pictures, then quits.</summary>
    public sealed class DemoRun : MonoBehaviour
    {
        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-bfDemo"); if (i < 0 || i + 1 >= args.Length) yield break;
            string dir = args[i + 1]; var player = FindAnyObjectByType<LocalPlayer>(); float yaw = player.State.Yaw, pitch = 0f; Buttons press = 0; Vector2 move = default; Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;   // vsync would wait forever while the window is hidden
            int shot = 0;
            int at = Array.IndexOf(args, "-bfFrom"); if (at > 0) { var p = args[at + 1].Split(','); float F(int k) => float.Parse(p[k], System.Globalization.CultureInfo.InvariantCulture); player.State.Position = new Vector3(F(0), F(1), F(2)); yaw = F(3); pitch = F(4); }
            player.Script = () => new PlayerInput { Yaw = yaw, Pitch = pitch, Buttons = press, Move = move };
            IEnumerator Take(string label) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot($"{dir}/{shot++:00}_{label}.png"); yield return null; }
            yield return new WaitForSecondsRealtime(5f); yield return Take("ready");
            press = Buttons.Fire; yield return new WaitForSeconds(0.02f); yield return Take("fire"); press = 0; yield return new WaitForSeconds(0.10f); yield return Take("smoke"); yield return new WaitForSeconds(0.14f); yield return Take("eject"); yield return new WaitForSeconds(0.7f);
            for (int k = 0; k < 3; k++) { yaw += 5f; press = Buttons.Fire; yield return new WaitForSeconds(0.06f); press = 0; yield return new WaitForSeconds(0.95f); }
            yield return Take("holes"); press = Buttons.Aim; yield return new WaitForSeconds(0.6f); yield return Take("aim"); press = Buttons.Reload; yield return new WaitForSeconds(0.05f); press = 0;
            for (int k = 0; k < 6; k++) { yield return new WaitForSeconds(0.13f); yield return Take("load"); }
            Debug.Log("DEMO_OK " + shot); yield return new WaitForSecondsRealtime(1f); Application.Quit();
        }
    }
}
