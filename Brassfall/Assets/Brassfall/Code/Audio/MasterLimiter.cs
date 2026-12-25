using UnityEngine;

namespace Brassfall.Audio
{
    /// <summary>Sits on the listener and rounds off peaks, so sixteen guns at once never clip. Also adds the echo of the room you stand in.</summary>
    [RequireComponent(typeof(AudioListener))]
    public sealed class MasterLimiter : MonoBehaviour
    {
        float gain = 1f, peak; AudioReverbFilter room; float inside; readonly RaycastHit[] one = new RaycastHit[1]; float wait;
        /// <summary>Loudest output sample so far. Stays below 1.</summary>
        public float Peak => peak;

        /// <summary>Test runs (any "-bf…" word on the command line, or no window) are never heard, so that nobody is disturbed by them.</summary>
        bool silent;
        void Awake() { silent = Application.isBatchMode || System.Array.Exists(System.Environment.GetCommandLineArgs(), x => x.StartsWith("-bf", System.StringComparison.Ordinal)); room = gameObject.AddComponent<AudioReverbFilter>(); room.reverbPreset = AudioReverbPreset.User; Apply(0f); }

        void Update()
        {
            wait -= Time.unscaledDeltaTime; if (wait <= 0f) { wait = 0.2f; int walls = 0; var at = transform.position; for (int i = 0; i < 6; i++) if (Physics.RaycastNonAlloc(at, i == 0 ? Vector3.up : Quaternion.Euler(-12f, i * 72f, 0f) * Vector3.forward, one, i == 0 ? 9f : 14f, 1, QueryTriggerInteraction.Ignore) > 0) walls += i == 0 ? 4 : 1; target = Mathf.InverseLerp(3f, 9f, walls); }
            inside = Mathf.MoveTowards(inside, target, Time.unscaledDeltaTime * 1.5f); Apply(inside);
        }
        float target;
        void Apply(float k) { room.dryLevel = 0f; room.room = Mathf.Lerp(-1900f, -900f, k); room.roomHF = Mathf.Lerp(-1400f, -500f, k); room.decayTime = Mathf.Lerp(0.9f, 1.7f, k); room.decayHFRatio = 0.55f; room.reflectionsLevel = Mathf.Lerp(-2600f, -500f, k); room.reflectionsDelay = 0.02f; room.reverbLevel = Mathf.Lerp(-1500f, -300f, k); room.reverbDelay = 0.03f; room.diffusion = 90f; room.density = 90f; }

        void OnAudioFilterRead(float[] data, int channels)
        {
            float loud = 0f; for (int i = 0; i < data.Length; i++) { float a = data[i] < 0f ? -data[i] : data[i]; if (a > loud) loud = a; }
            float want = loud > 0.85f ? 0.85f / loud : 1f, from = gain; gain = want < gain ? want : Mathf.Min(want, gain + 0.04f);
            for (int i = 0; i < data.Length; i++) { float x = data[i] * Mathf.Lerp(from, gain, Mathf.Min(1f, i * 8f / data.Length)), a = x < 0f ? -x : x; if (a > 0.7f) { a = 0.7f + 0.28f * (1f - Mathf.Exp(-(a - 0.7f) / 0.28f)); x = x < 0f ? -a : a; } data[i] = x; if (a > peak) peak = a; }
            if (silent) System.Array.Clear(data, 0, data.Length);   // measured, but not heard
        }
    }
}
