using UnityEngine;
using UnityEngine.UI;

namespace Leidian.UI
{
    public sealed class HudShade : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            Color clear = color; clear.a = 0f;
            vh.AddVert(new Vector2(r.xMin,r.yMin),color,Vector2.zero);
            vh.AddVert(new Vector2(r.xMax,r.yMin),color,Vector2.zero);
            vh.AddVert(new Vector2(r.xMax,r.yMax),clear,Vector2.zero);
            vh.AddVert(new Vector2(r.xMin,r.yMax),clear,Vector2.zero);
            vh.AddTriangle(0,1,2); vh.AddTriangle(0,2,3);
        }
    }
}
