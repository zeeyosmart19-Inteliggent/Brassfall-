using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Brassfall.UI
{
    /// <summary>Dark text on the bright highlighted button, light text otherwise.</summary>
    public sealed class Tint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public TextMeshProUGUI Text; public Color Normal = Kit.Paper; bool over, chosen; static readonly Color dark = new(0.05f, 0.05f, 0.05f);
        public void OnPointerEnter(PointerEventData _) { over = true; Show(); } public void OnPointerExit(PointerEventData _) { over = false; Show(); }
        public void OnSelect(BaseEventData _) { chosen = true; Show(); } public void OnDeselect(BaseEventData _) { chosen = false; Show(); }
        void OnDisable() { over = chosen = false; Show(); }
        void Show() { if (Text != null) Text.color = over || chosen ? dark : Normal; }
    }
}
