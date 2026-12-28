using UnityEngine;
using Link = GreedChamber.Expedition.Link;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        // Five silhouettes, two mirrored instances. Bake once alongside the road,
        // never allocate geometry or spawn particles from the judgement loop.
        readonly Mesh[] seals=new Mesh[(int)Link.Prism+1];
        readonly MeshFilter[] duet=new MeshFilter[2];
        internal bool SongVisible=>duet[0].gameObject.activeSelf;

        void PrepareSongs()
        {
            for(int i=0;i<seals.Length;i++)seals[i]=SongSeal((Link)i);
            for(int i=0;i<2;i++)
            {
                var piece=Item("Resonance",seals[0]);
                piece.gameObject.SetActive(false);
                duet[i]=piece.GetComponent<MeshFilter>();
            }
        }

        internal void Song(Link style,float age)
        {
            bool visible=age>.06f && age<.62f && (uint)style<(uint)seals.Length;
            if(visible!=SongVisible)
                foreach(var item in duet)item.gameObject.SetActive(visible);
            if(!visible)return;
            float t=(age-.06f)/.56f;
            float lift=1-(1-t)*(1-t);
            float size=Mathf.SmoothStep(0,1,t/.32f)*Mathf.SmoothStep(0,1,(1-t)/.52f);
            // Outside the runner and below the warning lane even on a cut.
            // The same run clock stops both the rise and the spread on pause.
            for(int i=0;i<2;i++)
            {
                float side=i*2-1;
                var item=duet[i];
                if(item.sharedMesh!=seals[(int)style])item.sharedMesh=seals[(int)style];
                var p=item.transform;
                p.localPosition=new Vector3(side*(1.08f+.54f*t),.12f+.56f*lift,Distance+.26f-.49f*t);
                p.localScale=new Vector3(side*size,size,1);
            }
        }

        Mesh SongSeal(Link style)
        {
            // Split each enamel facet around a bright spine. An ink edging keeps
            // the engraved shape readable against both water and glowing gold.
            void Facet(Vector3 root,Vector3 tip,float width,Color left,Color right)
            {
                Vector3 axis=tip-root;
                Vector3 cross=new Vector3(axis.y,-axis.x,0).normalized*width;
                Vector3 middle=root+axis*.48f;
                Quad(root-.05f*axis,middle-cross*1.18f,tip+.06f*axis,middle+cross*1.18f,Ink);
                Vector3 near=Vector3.back*.007f;
                Tri(root+near,middle-cross+near,tip+near,left);
                Tri(root+near,tip+near,middle+cross+near,right);
            }
            switch(style)
            {
                case Link.Lotus:
                    for(int i=-2;i<=2;i++)
                    {
                        float d=Mathf.Abs(i);
                        var origin=new Vector3(0,-.10f,.021f*d);
                        Facet(origin,origin+new Vector3(.209f*i,.57f-.087f*d*d,0),
                            .094f, d==0?Light:Mint,d==0?Mint:Jade);
                    }
                    Diamond(new Vector3(0,-.13f,-.03f),.36f,.042f,Gold);
                    break;
                case Link.Falcon:
                    for(int i=0;i<4;i++)
                    {
                        var start=new Vector3(-.23f+.043f*i,.10f-.065f*i,.02f*i);
                        Facet(start,new Vector3(.48f-.066f*i,.50f-.176f*i,start.z),.060f,
                            i==0?Light:Gold,i==0?Gold:Clay);
                    }
                    Diamond(new Vector3(-.21f,.01f,-.04f),.102f,.129f,Ink);
                    Diamond(new Vector3(-.21f,.01f,-.05f),.06f,.091f,Light);
                    break;
                case Link.Furnace:
                    for(int i=-1;i<=1;i++)
                    {
                        var start=new Vector3(.109f*i,-.12f,.021f*Mathf.Abs(i));
                        Facet(start,start+new Vector3(i*.19f+.056f,i==0?.65f:.40f,0),.107f,Hot,Ember);
                    }
                    Facet(new Vector3(0,-.147f,-.035f),new Vector3(-.012f,.24f,-.035f),.088f,Light,Gold);
                    break;
                case Link.Echo:
                    var blue=Hex(0x84d4ff);
                    for(int ring=0;ring<3;ring++)
                    {
                        float radius=.182f+.140f*ring;
                        Vector3 Rim(int j,float r)=>new Vector3(-.18f+r*Mathf.Cos(j*.20f),.12f+r*Mathf.Sin(j*.20f),0);
                        for(int j=-4;j<4;j++)
                        {
                            Quad(Rim(j,radius),Rim(j+1,radius),Rim(j+1,radius+.096f),Rim(j,radius+.096f),Ink);
                            var near=Vector3.back*.009f;
                            Quad(Rim(j,radius+.018f)+near,Rim(j+1,radius+.018f)+near,
                                Rim(j+1,radius+.078f)+near,Rim(j,radius+.078f)+near,ring==1?Light:blue);
                        }
                    }
                    Diamond(new Vector3(-.18f,.12f,0),.077f,.126f,Light);
                    break;
                case Link.Prism:
                    var violet=Hex(0xe8acff);
                    for(int i=-1;i<=1;i++)
                    {
                        var start=new Vector3(.167f*i,-.138f,.022f*Mathf.Abs(i));
                        Facet(start,start+new Vector3(i*.20f,i==0?.62f:.44f,0),.082f,
                            i==0?Light:violet,i<0?Mint:i>0?Gold:Violet);
                    }
                    Diamond(new Vector3(0,.13f,-.034f),.083f,.148f,violet);
                    break;
            }
            return Bake(style+" solo");
        }
    }
}
