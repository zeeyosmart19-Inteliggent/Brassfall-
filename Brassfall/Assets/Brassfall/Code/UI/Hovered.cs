using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Brassfall.UI
{
    /// <summary>Tells when the pointer or the gamepad comes to a button.</summary>
    public sealed class Hovered : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        public Action Seen; public void OnPointerEnter(PointerEventData e) => Seen?.Invoke(); public void OnSelect(BaseEventData e) => Seen?.Invoke();
    }
}
