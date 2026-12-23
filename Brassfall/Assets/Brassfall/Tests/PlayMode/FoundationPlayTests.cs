using System.Collections; using NUnit.Framework; using UnityEngine; using UnityEngine.TestTools;
namespace Brassfall.Tests
{
    public class FoundationPlayTests
    {
        [UnityTest] public IEnumerator CameraRendersInPlayMode()
        {
            var cam = new GameObject("Cam").AddComponent<Camera>(); var rt = new RenderTexture(320, 180, 24); cam.targetTexture = rt;
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(Application.isPlaying); Assert.IsTrue(rt.IsCreated()); Object.Destroy(cam.gameObject);
        }
    }
}
