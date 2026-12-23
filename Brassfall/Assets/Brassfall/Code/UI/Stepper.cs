using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>One setting. Left and right, a click on either half, or confirm change its value.</summary>
    public sealed class Stepper : Selectable, IPointerClickHandler, ISubmitHandler
    {
        public Func<string> Value; public Action<int> Change; public TextMeshProUGUI Shown;
        public void Refresh() { if (Value != null && Shown != null) Shown.text = Value(); }
        void By(int n) { Kit.Click(); Change(n); Refresh(); }
        public void OnPointerClick(PointerEventData e) { RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var p); var r = ((RectTransform)transform).rect; By((p.x - r.xMin) / r.width < 0.75f && (p.x - r.xMin) / r.width > 0.5f ? -1 : 1); }
        public void OnSubmit(BaseEventData _) => By(1);
        public override void OnMove(AxisEventData e) { if (e.moveDir == MoveDirection.Left) By(-1); else if (e.moveDir == MoveDirection.Right) By(1); else base.OnMove(e); }
    }
}
