using System.IO; using System.Linq; using System.Text.RegularExpressions; using Brassfall.Core; using NUnit.Framework; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.HighDefinition;
namespace Brassfall.Tests
{
    public class FoundationTests
    {
        /// <summary>A pretend graphics chip: part of its time depends on the picture size. Too slow for one screen beat means the frame takes two.</summary>
        static (float share, float late, int changes) Play(FrameBudget b, float whole, float steady, int seconds, float wall = 15f)
        {
            int late = 0, frames = 0, changes = 0; for (float t = 0f; t < seconds * 1000f; frames++) { float gpu = steady + (whole - steady) * b.Share * b.Share, ms = gpu > wall ? FrameBudget.Frame * 2f : FrameBudget.Frame; t += ms; if (ms > 20f && t > 8000f) late++; if (b.Add(ms, gpu)) changes++; } return (b.Share, late / (float)frames, changes);
        }

        [Test]
        public void FrameBudgetKeepsFullSizeWhenThereIsRoom() { var r = Play(new FrameBudget(), 11f, 6f, 60); Assert.AreEqual(1f, r.share); Assert.AreEqual(0, r.changes); }

        [Test]
        public void FrameBudgetTrimsASlowPictureAndStaysCalm()
        {
            foreach (float wall in new[] { 11.5f, 13f, 15f, 16f }) { var r = Play(new FrameBudget(), 16.5f, 5f, 120, wall); Assert.Less(r.share, 1f, $"wall {wall}"); Assert.GreaterOrEqual(r.share, FrameBudget.Least); Assert.Less(r.late, 0.04f, $"wall {wall}"); Assert.Less(r.changes, 30, $"wall {wall}"); }
        }

        [Test]
        public void FrameBudgetGivesSharpnessBack() { var b = new FrameBudget(); Play(b, 17f, 5f, 20); Assert.Less(b.Share, 1f); Play(b, 8f, 5f, 120); Assert.AreEqual(1f, b.Share, 0.001f); }

        [Test]
        public void FrameBudgetDoesNotBlurWithoutGain()
        {
            var b = new FrameBudget(); Play(b, 40f, 38f, 20); Assert.IsTrue(b.GaveUp); Assert.AreEqual(1f, b.Share); // cannot be saved by a smaller picture
            var c = new FrameBudget(); for (int i = 0; i < 900; i++) c.Add(33f, 5f); Assert.AreEqual(1f, c.Share, "the processor is slow, not the graphics");
        }

        [Test] public void TickRateMatchesDelta() => Assert.AreEqual(1f, GameInfo.TickRate * GameInfo.TickDelta, 1e-5f);
        [Test] public void ProjectUsesLinearColor() => Assert.AreEqual(ColorSpace.Linear, QualitySettings.activeColorSpace);
        [Test] public void ProjectUsesHdrp() => Assert.IsInstanceOf<HDRenderPipelineAsset>(GraphicsSettings.currentRenderPipeline);

        [TestCase(new string[0], 1, 1)] [TestCase(new string[0], 3, 3)] [TestCase(new string[0], 9, 1)] [TestCase(new[] { "-bfPreset", "0" }, 2, 0)] [TestCase(new[] { "-bfPreset", "oops" }, 2, 2)]
        public void StartPresetIsSavedOneOrHigh(string[] args, int saved, int expected) => Assert.AreEqual(expected, QualityBoot.Pick(args, saved, 4));

        // A component without its own file is saved as a script inside the scene. The Editor accepts that, a built game crashes on it.
        [Test] public void EveryComponentHasItsOwnFile()
        {
            var bad = Directory.GetFiles("Assets/Brassfall/Code", "*.cs", SearchOption.AllDirectories)
                .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"class\s+(\w+)\s*:\s*(?:MonoBehaviour|ScriptableObject|NetworkBehaviour|CustomPass)\b").Select(m => (File: f, Class: m.Groups[1].Value)))
                .Where(x => Path.GetFileNameWithoutExtension(x.File) != x.Class).Select(x => x.Class + " in " + x.File).ToArray();
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
        [Test] public void ScenesOnlyUseRealScriptFiles()
        {
            var bad = new[] { "*.unity", "*.prefab" }.SelectMany(p => Directory.GetFiles("Assets/Brassfall", p, SearchOption.AllDirectories))
                .Where(f => Regex.IsMatch(File.ReadAllText(f), @"m_Script: \{fileID: -?\d+\}")).ToArray();
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}
