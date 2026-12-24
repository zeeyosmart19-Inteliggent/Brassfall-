using UnityEngine;
using UnityEngine.EventSystems;

namespace Brassfall.UI
{
    /// <summary>Slides a rifle round of the home page forward while it is pointed at or selected.</summary>
    public sealed class Chamber : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public RectTransform Art; public float Way; bool over, chosen; float at;
        public void OnPointerEnter(PointerEventData _) => over = true; public void OnPointerExit(PointerEventData _) => over = false;
        public void OnSelect(BaseEventData _) => chosen = true; public void OnDeselect(BaseEventData _) => chosen = false;
        void OnDisable() { over = chosen = false; at = 0f; if (Art != null) Art.anchoredPosition = Vector2.zero; }
        void Update() { float to = over || chosen ? 1f : 0f; if (at == to) return; at = Mathf.MoveTowards(at, to, Time.unscaledDeltaTime * 8f); Art.anchoredPosition = new Vector2(Mathf.SmoothStep(0f, Way, at), 0f); }
    }
}
