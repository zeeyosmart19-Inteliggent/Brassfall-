using System.IO; using System.Linq; using System.Text.RegularExpressions; using Brassfall.Core; using NUnit.Framework; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.HighDefinition;
namespace Brassfall.Tests
{
    public class FoundationTests
    {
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
