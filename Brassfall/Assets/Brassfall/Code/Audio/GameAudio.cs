using System;
using System.Collections.Generic;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Modes;
using Brassfall.Sim;
using Brassfall.World;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Brassfall.Audio
{
    /// <summary>Plays the match: guns near and far, steps, impacts, handling, ambience and music. Walls muffle, distance delays.</summary>
    public sealed class GameAudio : MonoBehaviour
    {
        public Match Match; public CombatEffects Effects; public AudioClip[] Clips = Array.Empty<AudioClip>();
        sealed class Voice { public AudioSource Source; public AudioLowPassFilter Muffle; public float Until; public int Weight; public SoundGroup Group; }
        readonly Dictionary<string, List<AudioClip>> bank = new(); readonly List<Voice> voices = new(); AudioSource ambience, calm, tense, tick; bool pulled; Transform ear; float beep, tension, impactBudget; bool hooked; int beeps;
        /// <summary>Sounds that found no free voice, for the performance report.</summary>
        public int Dropped { get; private set; }

        void Awake()
        {
            foreach (var c in Clips) { if (c == null) continue; string n = c.name; int cut = n.LastIndexOf('_'); if (cut > 0 && cut == n.Length - 2 && char.IsDigit(n[^1])) n = n[..cut]; if (!bank.TryGetValue(n, out var l)) bank[n] = l = new List<AudioClip>(); l.Add(c); }
            for (int i = 0; i < 44; i++) { var g = new GameObject("Voice"); g.transform.SetParent(transform, false); var s = g.AddComponent<AudioSource>(); s.playOnAwake = false; s.dopplerLevel = 0f; s.rolloffMode = AudioRolloffMode.Custom; s.maxDistance = 160f; s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0f, 1f, 0f, -14f), new Keyframe(0.03f, 0.62f, -9f, -9f), new Keyframe(0.12f, 0.24f, -1.6f, -1.6f), new Keyframe(0.4f, 0.06f, -0.12f, -0.12f), new Keyframe(1f, 0f, 0f, 0f))); s.SetCustomCurve(AudioSourceCurveType.Spread, AnimationCurve.EaseInOut(0f, 70f, 0.1f, 12f)); voices.Add(new Voice { Source = s, Muffle = g.AddComponent<AudioLowPassFilter>() }); }
            AudioSource Bed(string n) { var s = gameObject.AddComponent<AudioSource>(); s.clip = Pick(n); s.loop = true; s.spatialBlend = 0f; s.volume = 0f; s.ignoreListenerPause = n.StartsWith("music"); if (s.clip != null) s.Play(); return s; }
            ambience = Bed("ambience"); calm = Bed("music_menu"); tense = Bed("music_tension"); tick = gameObject.AddComponent<AudioSource>(); tick.playOnAwake = false; tick.spatialBlend = 0f; tick.ignoreListenerPause = true; SoundGroups.Clicked += Tick; SoundGroups.Asked += Asked; SoundGroups.Test = Mutes; if (Effects != null) Effects.Struck += Struck;
        }

        /// <summary>Plays one real sound of every kind, twice: with its switch on it must be open, with its switch off it must be mute, and nothing else may change.</summary>
        System.Collections.IEnumerator Mutes(Action<bool, string> check)
        {
            string Plain(string n) => System.Text.RegularExpressions.Regex.Replace(n, "_\\d$", "");
            foreach (SoundGroup g in Enum.GetValues(typeof(SoundGroup)))
            {
                var clip = Array.Find(Clips, c => c != null && SoundGroups.Of(Plain(c.name)) == g && c.length > 0.2f) ?? Array.Find(Clips, c => c != null && SoundGroups.Of(Plain(c.name)) == g); bool was = SoundGroups.On(g);
                (int on, int off) Count() { int on = 0, off = 0; foreach (var v in GetComponentsInChildren<AudioSource>()) if (v.isPlaying && v.clip != null && SoundGroups.Of(Plain(v.clip.name)) == g) { if (v.mute) off++; else on++; } return (on, off); }
                SoundGroups.Set(g, true); Flat(Plain(clip.name), 0.3f, 9); yield return null; var heard = Count(); Flat(Plain(clip.name), 0.3f, 9); SoundGroups.Set(g, false); yield return null; var silent = Count(); SoundGroups.Set(g, was);
                check(heard.on > 0 && heard.off == 0 && silent.on == 0 && silent.off > 0, $"{g}: {clip.name}, {heard.on} heard with the switch on, {silent.on} heard and {silent.off} silent with it off");
            }
        }

        void OnDestroy() { SoundGroups.Clicked -= Tick; SoundGroups.Asked -= Asked; }
        void Asked(string name, Vector3 at, float volume) => Play(name, at, volume, 3, 260f);
        void Tick() { var c = Pick("click"); if (c != null && SoundGroups.On(SoundGroup.Menu)) tick.PlayOneShot(c, 0.35f); }

        AudioClip Pick(string n) => bank.TryGetValue(n, out var l) ? l[Random.Range(0, l.Count)] : null;
        /// <summary>The sound of this very gun, or the common one if it has none of its own.</summary>
        string Own(string what, Fighter f) { string n = what + "_" + f.Shooter.Info.Id; return bank.ContainsKey(n) ? n : what; }
        Transform Ear { get { if (ear == null) { var l = FindAnyObjectByType<AudioListener>(); ear = l != null ? l.transform : transform; } return ear; } }

        /// <param name="weight">When every voice is busy, a heavier sound takes over a lighter one.</param>
        public void Play(string name, Vector3 at, float volume, int weight, float reach = 160f, bool mine = false, float pitch = 1f)
        {
            var clip = Pick(name); if (clip == null || volume <= 0f) return; float d = mine ? 0f : Vector3.Distance(at, Ear.position); if (d > reach) return;
            Voice v = null; foreach (var x in voices) if (Time.unscaledTime >= x.Until) { v = x; break; } if (v == null) { foreach (var x in voices) if (x.Weight < weight && (v == null || x.Weight < v.Weight || x.Weight == v.Weight && x.Until < v.Until)) v = x; if (v == null) { Dropped++; return; } }
            var s = v.Source; s.Stop(); s.transform.position = mine ? Ear.position : at; s.clip = clip; s.volume = volume; s.pitch = pitch * Random.Range(0.97f, 1.03f); s.spatialBlend = mine ? 0f : 1f; s.maxDistance = reach; s.priority = 200 - weight * 20; v.Group = SoundGroups.Of(name) ?? SoundGroup.Signals; s.mute = !SoundGroups.On(v.Group);
            float open = 22000f; if (!mine) { open = Mathf.Lerp(22000f, 3200f, Mathf.Clamp01(d / 110f)); if (Physics.Linecast(at + Vector3.up * 0.1f, Ear.position, 1, QueryTriggerInteraction.Ignore)) { open = Mathf.Min(open, 1500f); s.volume *= 0.72f; } } v.Muffle.enabled = open < 21000f; v.Muffle.cutoffFrequency = open;
            float delay = d > 18f ? d / 343f : 0f; v.Weight = weight; v.Until = Time.unscaledTime + delay + clip.length / s.pitch; if (delay > 0f) s.PlayDelayed(delay); else s.Play();
        }
        public void Flat(string name, float volume, int weight = 6) => Play(name, default, volume, weight, 1e9f, true);

        void Hook()
        {
            hooked = true; Match.Noise += OnNoise; Match.Burst += g => { float d = Vector3.Distance(g.Position, Ear.position); if (g.Kind is Throwable.Frag or Throwable.Shell or Throwable.Breach) { Play("explosion", g.Position, g.Kind == Throwable.Shell ? 0.85f : 1f, 9, 160f); if (d > 30f) Play("explosion_far", g.Position, 0.9f, 8, 260f); } else if (g.Kind == Throwable.Fire) { Play("fire_start", g.Position, 0.9f, 8, 70f); Play("fire_burn", g.Position, 0.8f, 7, 45f); } else if (g.Kind == Throwable.Stun) { Play("stun_pop", g.Position, 1f, 8); if (Match.Me != null && Match.Me.StunUntil > Match.Now + 0.8f) Flat("tinnitus", 0.3f); } else if (g.Kind is Throwable.Decoy or Throwable.Sensor) Play("fire_click", g.Position, 0.5f, 3, 25f); else if (g.Kind == Throwable.Flash) { Play("flash_pop", g.Position, 1f, 8); if (Match.Me != null && Match.Me.BlindUntil > Match.Now + 0.8f) Flat("tinnitus", 0.4f); } else Play("smoke_hiss", g.Position, 0.7f, 5, 60f); };
            Match.Hurt += (f, h, d) => { if (Match.Me == null) return; if (h.Attacker == Match.Me.Id && f != Match.Me) Flat(f.Health <= 0.01f ? "kill" : "hit", 0.42f); if (f == Match.Me) Flat("impact_flesh", 0.75f); }; Match.Killed += (_, v, _, _) => Play("body_fall", v.State.Position, 0.8f, 4, 40f);
            var r = Match.Rules; r.RoundLive += () => Flat("sting_round", 0.4f * GameOptions.Music); r.ChargePlanted += () => { Flat("planted", 0.5f); beep = 0f; }; r.FlagMoved += (t, what, _) => { bool own = Match.Me != null && Match.Me.Team == t; if (what == FlagEvent.Captured) Flat(own ? "sting_lose" : "sting_win", 0.7f * GameOptions.Music, 9); else if (what == FlagEvent.Taken) Flat(own ? "planted" : "radio", 0.45f); else if (what == FlagEvent.Returned && own) Flat("defused", 0.45f); }; r.AreaTaken += (_, t) => { if (Match.Me != null && t >= 0) Flat(t == Match.Me.Team ? "defused" : "radio", 0.35f); }; r.Climbed += id => { if (Match.Me != null && id == Match.Me.Id) Flat("rack", 0.5f); }; r.RoundEnded += (w, how) => { if (how == RoundEnd.ChargeDefused) Flat("defused", 0.5f); }; r.Finished += w => { if (Match.Me != null) Flat(w == Match.Me.Team ? "sting_win" : "sting_lose", 0.9f * GameOptions.Music, 9); };
            foreach (var f in Match.All) { var who = f; f.Shooter.Changed += () => { if (who.Alive) Handling(who, Own("swap", who), 0.45f); }; f.Shooter.Fired += () => { if (who != Match.Eyes) return; var a = who.Shooter.Info.Stats.Mode; if (a == FireMode.Pump) StartCoroutine(Later(Own("pump", who), 0.18f, 0.6f)); else if (a == FireMode.Bolt) StartCoroutine(Later(Own("bolt", who), 0.30f, 0.6f)); else if (who.Shooter.Info.Class != WeaponClass.Launcher) StartCoroutine(Later("brass", Random.Range(0.45f, 0.6f), 0.13f)); }; }
        }
        System.Collections.IEnumerator Later(string n, float wait, float volume) { yield return new WaitForSeconds(wait); Flat(n, volume); }
        void Handling(Fighter f, string n, float v) => Play(n, f.Eye, v, 3, 25f, f == Match.Eyes);

        void OnNoise(Vector3 at, float radius, int source, string what)
        {
            var f = source >= 0 ? Match.All[source] : null; bool mine = f != null && f == Match.Eyes && f.Alive;
            switch (what)
            {
                case "shot":
                    var info = f.Shooter.Info; float d = Vector3.Distance(at, Ear.position); Play((mine ? "own_" : "shot_") + info.Id, at, (mine ? 0.85f : 1f) * (info.Quiet ? 0.6f : 1f), mine ? 9 : 7, info.Quiet ? 55f : 130f, mine); if (!mine && d > 25f) Play("far_" + info.Id, at, Mathf.InverseLerp(25f, 60f, d) * (info.Quiet ? 0.35f : 1f), 6, info.Quiet ? 90f : 240f);
                    if (!mine && Match.Me != null && Match.Me.Alive && f.Team != Match.Me.Team) { var dir = f.Aim * Vector3.forward; var to = Ear.position - at; float along = Vector3.Dot(to, dir); if (along > 4f && (to - dir * along).magnitude < 2.2f) Play("whizz", Ear.position + (at + dir * along - Ear.position) * 0.9f, 0.6f, 5, 20f); } break;
                case "ping": Play("sensor_ping", at, 0.55f, 5, 30f); break;
                case "decoy": { var gun = WeaponCatalog.Get(Match.Rules.Cards[f.Id].Primary ?? "corvane_ar1"); if (gun == null || gun.Class == WeaponClass.Launcher) gun = WeaponCatalog.Get("corvane_ar1"); Play("shot_" + gun.Id, at, 0.95f, 6, 130f); break; }
                case "step": string ground = "concrete"; if (Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out var h, 0.8f, 1, QueryTriggerInteraction.Ignore)) ground = Surface.Of(h.collider) switch { SurfaceKind.Metal => "metal", SurfaceKind.Wood => "wood", SurfaceKind.Dirt or SurfaceKind.Sand or SurfaceKind.Snow => "dirt", _ => "concrete" }; bool foe = f != null && Match.Me != null && f.Team != Match.Me.Team; float loud = Mathf.InverseLerp(0f, 22f, radius); Play("step_" + ground, at, (mine ? 0.24f : foe ? 0.95f : 0.45f) * Mathf.Lerp(0.35f, 1f, loud), foe ? 6 : 2, radius * 1.9f, mine); break;
                case "land": Play("land", at, 0.6f, 4, 40f, mine); break;
                case "throw": Play("throw", at, 0.5f, 4, 25f, mine); break;
                case "swing": Play("swing", at, 0.55f, 5, 22f, mine); break;
                case "stab": Play("stab", at, 0.8f, 6, 30f, mine); break;
                case "clang": Play("clang", at, 0.7f, 5, 45f); break;
                case "crust": if (f != null && f.Shooter.Info.Id is "crust_howl" or "crust_burst") break; Play(f != null && f.Shooter.Info.Id == "crust_spit" ? "spit" : "crust", at, mine ? 0.5f : 0.9f, 6, 45f, mine, Throat(f)); break;
                case "howl": Play("howl", at, mine ? 0.7f : 1f, 9, 160f, mine); break;
                case "burst": Play("burst", at, 1f, 9, 170f); break;
                case "bounce": Play("bounce", at, 0.8f, 5, 35f); break;
                case "reload": if (f.Shooter.Weapon.ShellByShell) { Play(Own("shell_in", f), at, 0.5f, 4, 28f, mine); if (mine) StartCoroutine(Shells(f)); } else StartCoroutine(Reload(f, mine)); break;
            }
        }
        /// <summary>Everybody who turned has a voice of their own, and a brute's is deeper.</summary>
        float Throat(Fighter f) => f == null ? 1f : (0.9f + (f.Id * 7 % 5) * 0.05f) * (Match.Rules.Cards[f.Id].Crust == Crust.Brute ? 0.78f : 1f); float growl;
        void Growl(float dt)
        {
            if ((growl -= dt) > 0f) return; growl = Random.Range(0.5f, 1.3f); Fighter one = null; int n = 0; foreach (var f in Match.All) if (f.Alive && f != Match.Eyes && Match.Rules.Cards[f.Id].Crust != Crust.None && (f.State.Position - Ear.position).sqrMagnitude < 900f && Random.Range(0, ++n) == 0) one = f; if (one != null) Play("growl", one.Eye, 0.75f, 4, 38f, false, Throat(one));
        }
        System.Collections.IEnumerator Reload(Fighter f, bool mine)
        {
            var w = f.Shooter.Info; float whole = f.Shooter.State.PhaseTime; bool empty = f.Shooter.State.Ammo == 0; bool Same() => f.Alive && f.Shooter.Info == w; yield return new WaitForSeconds(whole * HandWork.Out(empty)); if (!Same()) yield break; Play(Own("mag_out", f), f.Eye, 0.55f, 4, 28f, mine); yield return new WaitForSeconds(whole * (HandWork.In(empty) - HandWork.Out(empty))); if (!Same()) yield break; Play(Own("mag_in", f), f.Eye, 0.6f, 4, 28f, mine); if (!empty) yield break; yield return new WaitForSeconds(whole * (HandWork.RackStart - HandWork.In(true))); if (Same()) Play(Own("rack", f), f.Eye, 0.6f, 4, 28f, mine);
        }
        System.Collections.IEnumerator Shells(Fighter f) { int seen = f.Shooter.State.Ammo; while (f.Alive && f.Shooter.State.Phase == WeaponPhase.Reloading) { if (f.Shooter.State.Ammo > seen) { seen = f.Shooter.State.Ammo; Flat(Own("shell_in", f), 0.5f); } yield return null; } }

        void Struck(Vector3 at, SurfaceKind kind, float power)
        {
            if (impactBudget > 6f) return; impactBudget += 1f; string n = kind switch { SurfaceKind.Metal => "metal", SurfaceKind.Wood => "wood", SurfaceKind.Flesh => "flesh", SurfaceKind.Dirt or SurfaceKind.Sand or SurfaceKind.Snow or SurfaceKind.Fabric => "dirt", _ => "concrete" }; Play("impact_" + n, at, Mathf.Lerp(0.3f, 0.7f, power), 2, 45f);
        }

        void Update()
        {
            AudioListener.volume = SoundGroups.Sound ? GameOptions.Volume : 0f; foreach (var v in voices) v.Source.mute = !SoundGroups.On(v.Group); calm.mute = tense.mute = !SoundGroups.On(SoundGroup.Music); ambience.mute = !SoundGroups.On(SoundGroup.Surroundings);
            if (Match == null) return; if (!hooked && Match.Running) Hook(); impactBudget = Mathf.Max(0f, impactBudget - Time.deltaTime * 60f); float dt = Time.unscaledDeltaTime; ambience.volume = Mathf.MoveTowards(ambience.volume, 0.30f, dt * 0.2f); var r = Match.Running ? Match.Rules : null; if (r != null && Match.Config.Infects) Growl(Time.deltaTime);
            bool menu = r == null || r.Phase == MatchPhase.Finished, hot = r != null && r.Phase == MatchPhase.Live && (r.Planted || Match.Config.Rounds && (r.Living(0) <= 1 || r.Living(1) <= 1) || !Match.Config.Rounds && r.Clock < 45f); tension = Mathf.MoveTowards(tension, hot ? 1f : 0f, dt * 0.4f);
            calm.volume = Mathf.MoveTowards(calm.volume, menu ? 0.75f * GameOptions.Music : 0f, dt * 0.35f); tense.volume = tension * 0.45f * GameOptions.Music;
            // The empty click of the player's own gun.
            var me = Match.Running ? Match.Eyes : null; if (me != null) { bool pull = (me.Input.Buttons & Buttons.Fire) != 0; if (pull && !pulled && me.Alive && me.Shooter.State.Ammo == 0 && me.Shooter.State.Phase == WeaponPhase.Ready) Flat(Own("dry", me), 0.6f, 4); pulled = pull; }
            if (r == null || !r.Planted) return; beep -= Time.deltaTime; if (beep > 0f) return; beep = r.ChargeLeft > 10f ? 1f : r.ChargeLeft > 4f ? 0.5f : 0.22f; Play("beep", Match.Charge + Vector3.up * 0.2f, 0.9f, 7, 60f);
        }
    }
}
