using UnityEngine;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>A picture that runs from dark to clear, sideways or from the bottom up.</summary>
    public sealed class Shade : RawImage
    {
        public bool Up;
        protected override void OnPopulateMesh(VertexHelper v)
        {
            var r = GetPixelAdjustedRect(); Color32 c = color; v.Clear(); void Corner(float x, float y) => v.AddVert(new Vector3(Mathf.Lerp(r.xMin, r.xMax, x), Mathf.Lerp(r.yMin, r.yMax, y)), c, new Vector2(Up ? y : x, 0.5f)); Corner(0, 0); Corner(0, 1); Corner(1, 1); Corner(1, 0); v.AddTriangle(0, 1, 2); v.AddTriangle(2, 3, 0);
        }
    }
}
