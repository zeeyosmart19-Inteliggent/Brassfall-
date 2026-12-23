using Brassfall.Core; using NUnit.Framework; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.HighDefinition;
namespace Brassfall.Tests
{
    public class FoundationTests
    {
        [Test] public void TickRateMatchesDelta() => Assert.AreEqual(1f, GameInfo.TickRate * GameInfo.TickDelta, 1e-5f);
        [Test] public void ProjectUsesLinearColor() => Assert.AreEqual(ColorSpace.Linear, QualitySettings.activeColorSpace);
        [Test] public void ProjectUsesHdrp() => Assert.IsInstanceOf<HDRenderPipelineAsset>(GraphicsSettings.currentRenderPipeline);
    }
}
