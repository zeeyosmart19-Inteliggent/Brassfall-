using System;
using UnityEngine;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>The photo card of one map. The picked one is bright and has a brass edge.</summary>
    public sealed class MapCard : MonoBehaviour
    {
        public int Map; public Func<int> Picked; public RawImage Photo; public Image Mark;
        void OnEnable() => Refresh();
        public void Refresh() { if (Picked == null) return; bool on = Picked() == Map; Photo.color = on ? Color.white : new Color(0.70f, 0.71f, 0.73f); Mark.enabled = on; }
    }
}
