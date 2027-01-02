using UnityEngine;

namespace GreedChamber
{
    // The fibre and irregular keyline stay still in screen space. The relief
    // and erosion are attached to the 3D temple, not its projected image.
    [RequireComponent(typeof(Camera))]
    internal sealed class PapyrusPress : MonoBehaviour
    {
        Material plate;
        void Awake()
        {
            var shader=Resources.Load<Shader>("PapyrusPress");
            if(shader!=null && shader.isSupported)
                plate=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
        }
        // The timing strip and Korean text are drawn by the transparent UI
        // pass. Never outline the letters or scatter flecks over the glyphs.
        [ImageEffectOpaque]
        void OnRenderImage(RenderTexture source,RenderTexture dest)
        {
            if(plate!=null)Graphics.Blit(source,dest,plate);
            else Graphics.Blit(source,dest);
        }
        void OnDestroy(){if(plate!=null)Destroy(plate);}
    }
}
