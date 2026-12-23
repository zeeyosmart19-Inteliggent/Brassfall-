using System.Collections;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Sim;
using Brassfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Brassfall.Tests
{
    public class RangeTests
    {
        [UnityTest] public IEnumerator ShotgunKnocksDownNearTargetAndUsesOneShell()
        {
            var pivot = new GameObject("T").AddComponent<SteelTarget>(); pivot.transform.position = new Vector3(0, 0, 8);
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube); plate.transform.SetParent(pivot.transform, false); plate.transform.localPosition = Vector3.up; plate.transform.localScale = new Vector3(1, 2, 0.05f); plate.AddComponent<Surface>().Kind = SurfaceKind.Metal; plate.AddComponent<Hitbox>();
            var shooter = new GameObject("S").AddComponent<Shooter>(); Physics.SyncTransforms(); yield return null;
            var input = new PlayerInput { Buttons = Buttons.Fire };
            for (int i = 0; i < 10; i++) shooter.Tick(input, new Vector3(0, 1.2f, 0), GameInfo.TickDelta);
            Assert.AreEqual(1, pivot.Knockdowns); Assert.AreEqual(6, shooter.State.Ammo);
            Object.Destroy(pivot.gameObject); Object.Destroy(shooter.gameObject);
        }
    }
}
