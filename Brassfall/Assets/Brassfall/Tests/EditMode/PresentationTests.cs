using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Brassfall.Tests
{
    public sealed class PresentationTests
    {
        const string Art = "Assets/Brassfall/Art/";
        static SoldierRig Soldier(string team) { var r = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}Characters/Fighters/{team}.prefab")).GetComponent<SoldierRig>(); r.Init(); return r; }

        [Test] public void EveryGunHasItsModelAndPlaces()
        {
            foreach (var w in WeaponCatalog.All)
            {
                var g = GunRig.Of(w.Id); Assert.NotNull(g, w.Id); var held = GunStore.Get(w.Id, false); Assert.NotNull(held, g.Model); Assert.NotNull(GunStore.Get(w.Id, true), g.Model + " world"); var v = held.GetComponent<ViewModel>(); Assert.AreEqual(w.Id, v.WeaponId); Assert.NotNull(v.Arms, w.Id); if (w.Melee) continue;
                Assert.IsTrue(held.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m => m != null && m.GetTexture("_BaseColorMap") != null)), w.Id + " has a bare surface"); Assert.IsTrue(w.Stats.ShellByShell || v.Magazine.Length > 0, w.Id + " has nothing to reload");
            }
        }

        /// <summary>A frame that is a little late must not cost a whole beat, and a long stop must not be followed by a burst.</summary>
        [Test] public void ALateFrameIsCaughtUpInTheNext()
        {
            var p = new Brassfall.UI.FramePace(); double t = p.Next(100.0); t = p.Next(t + 0.001); /* the first frame has no beat yet */ for (int i = 0; i < 5; i++) { double n = p.Next(t + 0.010); Assert.AreEqual(Brassfall.UI.FramePace.Beat, n - t, 1e-6); t = n; }
            double late = t + 0.019; Assert.AreEqual(late, p.Next(late), 1e-9, "starts at once"); double after = p.Next(late + 0.010); Assert.AreEqual(2 * Brassfall.UI.FramePace.Beat, after - t, 1e-6, "back on the beat");
            double stop = after + 0.5; Assert.AreEqual(stop, p.Next(stop), 1e-9); double one = p.Next(stop + 0.001), two = p.Next(one + 0.001); Assert.Greater(one - stop, 0.008); Assert.AreEqual(Brassfall.UI.FramePace.Beat, two - one, 1e-6);
        }

        /// <summary>The Crusted are real models too: crystals for each kind that hang on the bones, and strokes that were recorded.</summary>
        [Test] public void EveryKindOfTheCrustedHasItsBody()
        {
            var p = Resources.Load<GameObject>("Crusted"); Assert.NotNull(p); var b = p.GetComponent<CrustBody>(); Assert.AreEqual(5, b.Crystals.Length); foreach (var c in b.Crystals) { Assert.NotNull(c.sharedMesh); Assert.Greater(c.sharedMesh.vertexCount, 1000, c.name); Assert.IsTrue(c.bones.All(t => t != null), c.name); Assert.AreEqual(c.bones.Length, c.sharedMesh.bindposes.Length, c.name); }
            foreach (Crust k in System.Enum.GetValues(typeof(Crust))) if (k != Crust.None) { var w = WeaponCatalog.Get(MatchRules.CrustWeapon(k)); Assert.IsTrue(w.Melee, w.Id); Assert.IsTrue(GunRig.Of(w.Id).Bare, w.Id); }
        }
        [Test] public void TheThingsOfTheNewModesExist() { foreach (var n in new[] { "Hauler", "Crate", "SteelTarget" }) { var p = Resources.Load<GameObject>(n); Assert.NotNull(p, n); foreach (var r in p.GetComponentsInChildren<Renderer>()) Assert.IsTrue(r.sharedMaterials.All(m => m != null), n + " " + r.name); } }

        [Test] public void EverySoundTheCodeAsksForExists()
        {
            var have = new HashSet<string>(Directory.GetFiles("Assets/Brassfall/Audio", "*.wav").Select(f => Regex.Replace(Path.GetFileNameWithoutExtension(f), @"_\d$", ""))); foreach (var w in WeaponCatalog.All) if (!w.Melee) Assert.IsTrue(have.Contains("shot_" + w.Id), w.Id);
            var code = File.ReadAllText("Assets/Brassfall/Code/Audio/GameAudio.cs"); foreach (Match m in Regex.Matches(code, "(?:Play|Flat|Bed|Later|Handling)\\((?:\\w+, )?\"([a-z_]+)\"")) if (!m.Groups[1].Value.EndsWith("_")) Assert.IsTrue(have.Contains(m.Groups[1].Value), m.Groups[1].Value);
        }

        [Test] public void KeysCanBeMovedSwappedSavedAndReset()
        {
            var kept = new int[Bindings.Count]; for (int i = 0; i < kept.Length; i++) kept[i] = Bindings.Get((Act)i);
            try
            {
                Bindings.Reset(); int jump = Bindings.Get(Act.Jump), use = Bindings.Get(Act.Use); Assert.AreEqual(Bindings.Count, System.Enum.GetValues(typeof(Act)).Length); Assert.AreEqual(Bindings.Count, Enumerable.Range(0, Bindings.Count).Select(i => Bindings.Get((Act)i)).Distinct().Count(), "a default key is used twice");
                Assert.IsTrue(Bindings.Set(Act.Jump, use)); Assert.AreEqual(jump, Bindings.Get(Act.Use), "the two swap"); Assert.IsTrue(Bindings.Set(Act.Reload, Bindings.Mouse0 + 3)); Assert.AreEqual(4, Bindings.MouseNumber(Act.Reload)); Assert.IsFalse(Bindings.Set(Act.Fire, 0)); Assert.IsFalse(Bindings.Set(Act.Fire, 60), "Escape stays the way out");
                Bindings.Load(); Assert.AreEqual(use, Bindings.Get(Act.Jump)); Assert.AreEqual(Bindings.Mouse0 + 3, Bindings.Get(Act.Reload)); PlayerPrefs.SetInt("bf.key.Fire", use); Bindings.Load(); Assert.AreEqual(jump, Bindings.Get(Act.Jump), "a broken save falls back to the defaults"); Bindings.Reset(); Assert.AreEqual(use, Bindings.Get(Act.Use));
            }
            finally { Bindings.Reset(); for (int i = 0; i < kept.Length; i++) Bindings.Set((Act)i, kept[i]); }
        }

        /// <summary>A new sound that nobody sorts into a group could not be switched off by itself.</summary>
        [Test] public void EverySoundBelongsToASwitch()
        {
            var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Brassfall" }).Select(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g))).ToArray(); Assert.Greater(clips.Length, 40); var used = new HashSet<SoundGroup>();
            foreach (var c in clips) { string n = c.Length > 2 && c[^2] == '_' && char.IsDigit(c[^1]) ? c[..^2] : c; var g = SoundGroups.Of(n); Assert.IsTrue(g.HasValue, "no switch for " + c); used.Add(g.Value); }
            Assert.AreEqual(SoundGroups.Count, used.Count, "a switch without sounds");
        }

        [Test] public void SwitchesWorkOneByOneAndKeepTheVolume()
        {
            bool sound = SoundGroups.Sound; float volume = GameOptions.Volume; var kept = System.Enum.GetValues(typeof(SoundGroup)).Cast<SoundGroup>().ToDictionary(g => g, SoundGroups.On);
            try
            {
                foreach (var g in kept.Keys) SoundGroups.Set(g, true);
                foreach (var g in kept.Keys) { SoundGroups.Set(g, false); foreach (var o in kept.Keys) Assert.AreEqual(o != g, SoundGroups.On(o), $"{g} off, {o}"); SoundGroups.Set(g, true); Assert.IsTrue(SoundGroups.On(g)); }
                SoundGroups.Sound = false; Assert.IsFalse(SoundGroups.Sound); Assert.AreEqual(volume, GameOptions.Volume); SoundGroups.Sound = true; Assert.IsTrue(SoundGroups.Sound);
            }
            finally { SoundGroups.Sound = sound; foreach (var k in kept) SoundGroups.Set(k.Key, k.Value); }
        }

        [Test] public void EveryTextIsTranslatedAndDrawable()
        {
            var keys = new HashSet<string>(L.Keys); Assert.AreEqual(12, L.Codes.Count);
            foreach (var f in Directory.GetFiles("Assets/Brassfall/Code/UI", "*.cs")) foreach (Match m in Regex.Matches(File.ReadAllText(f), "L\\.T\\(\"([^\"]+)\"\\)")) Assert.IsTrue(keys.Contains(m.Groups[1].Value), Path.GetFileName(f) + ": " + m.Groups[1].Value);
            var font = TMPro.TMP_Settings.defaultFontAsset; Assert.NotNull(font); foreach (var k in keys) for (int i = 0; i < 12; i++) { var s = L.In(k, i); Assert.IsFalse(string.IsNullOrWhiteSpace(s), k + " " + L.Codes[i]); foreach (char c in s) Assert.IsTrue(font.HasCharacter(c, true, true), $"No glyph for '{c}' in {L.Codes[i]}"); }
        }

        [TestCase(1.9f)] [TestCase(4.4f)] [TestCase(6.2f)] public void PlantedFeetDoNotSlide(float speed)
        {
            var r = Soldier("stillwater"); try
            {
                const float dt = 1f / 60f; var p = new Vector3(300f, 0f, 300f); r.Place(new PlayerState { Position = p }); var was = new Vector3[2]; var down = new bool[2]; float worst = 0f; int planted = 0;
                for (int n = 0; n < 300; n++) { p += Vector3.forward * (speed * dt); r.Pose(p, Vector3.forward * speed, 0f, 0f, 1.8f, 0f, true, dt); for (int i = 0; i < 2; i++) { bool d = r.FootDown(i); if (d && down[i] && n > 60) { planted++; worst = Mathf.Max(worst, Vector3.Distance(was[i], r.FootAt(i))); } was[i] = r.FootAt(i); down[i] = d; } }
                Assert.Greater(planted, 60); Assert.Less(worst, 0.02f, "ankle moved while planted, metres per frame");
            }
            finally { Object.DestroyImmediate(r.gameObject); }
        }

        [Test] public void HandsReachEveryGun()
        {
            var r = Soldier("ferrymen"); try
            {
                foreach (var g in GunRig.All)
                {
                    var gun = new GameObject(g.Id).transform; gun.SetParent(r.transform); r.Carry(gun, g.Hold); r.Place(default); for (int i = 0; i < 40; i++) r.Pose(Vector3.zero, Vector3.zero, 0f, 0f, 1.8f, 0f, true, 1f / 60f);
                    Assert.Less(Vector3.Distance(r.BoneOf("hand_r").position, gun.TransformPoint(g.Hold.Right)), 0.03f, g.Id + " right"); Assert.Less(Vector3.Distance(r.BoneOf("hand_l").position, gun.TransformPoint(g.Hold.Left)), 0.05f, g.Id + " left");
                }
            }
            finally { Object.DestroyImmediate(r.gameObject); }
        }
    }
}
