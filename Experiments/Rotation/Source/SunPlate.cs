using UnityEngine;
using UnityEngine.UI;

namespace GreedChamber
{
    // A single flat silhouette per plate. Clip only two opposite corners, echoing the
    // cut through the sun. No textures or masks and no separate input targets.
    internal sealed class SunPlate : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r=GetPixelAdjustedRect();
            float cut=Mathf.Min(r.height*.26f,r.width*.0625f);
            Color32 c=color;
            void V(float x,float y) => vh.AddVert(new Vector3(x,y,0),c,Vector2.zero);
            V(r.xMin,r.yMin+cut);
            V(r.xMin,r.yMax);
            V(r.xMax-cut,r.yMax);
            V(r.xMax,r.yMax-cut);
            V(r.xMax,r.yMin);
            V(r.xMin+cut,r.yMin);
            for(int i=1;i<5;i++)vh.AddTriangle(0,i,i+1);
        }
    }
}
