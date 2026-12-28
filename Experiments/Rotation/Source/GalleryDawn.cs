using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        // The normal course used to repeat the final room beyond the exit,
        // making a successful escape look like the start of another volley.
        // Keep the last playable room intact and put open water beyond it.
        Transform terrace;
        readonly Transform[] wings=new Transform[2];
        internal bool HasTerrace=>terrace && terrace.gameObject.activeSelf;
        internal float Daybreak { get; private set; }

        void PrepareTerrace()
        {
            bool normal=!route.Infinite && route.Halls.Length==5 && route.Halls[4]!=Hall.Entrance;
            Daybreak=0;
            if(!normal)
            {
                if(HasTerrace)terrace.gameObject.SetActive(false);
                TrimSeams(22);
                return;
            }
            int after=route.Halls.Length+1;
            sections[after].gameObject.SetActive(false);
            scenery[after].gameObject.SetActive(false);
            if(!terrace)
            {
                terrace=Item("Sunrise landing",Landing());
                terrace.localPosition=Vector3.forward*(Trial.Duration*Trial.Speed);
                var feather=Feathers();
                for(int i=0;i<2;i++)
                {
                    wings[i]=Item("Wings of dawn",feather);
                    wings[i].SetParent(terrace,false);
                    wings[i].localPosition=new Vector3((2*i-1)*1.64f,.305f,1.62f);
                }
            }
            terrace.gameObject.SetActive(true);
        }

        Mesh Landing()
        {
            // A short fan of pale steps ending at a broad, still river.
            // Keep these separate from the ground-level gold timing marks.
            var left=new Vector3(-1.9f,0,0);
            var end=new Vector3(-4.6f,0,5);
            var mirror=new Vector3(-1,1,1);
            Quad(left,end,Vector3.Scale(end,mirror),Vector3.Scale(left,mirror),Light);
            for(int step=0;step<4;step++)
            {
                float radius=4.6f+step*.46f;
                Block(0,-.12f*(step+1),5.65f+1.3f*step,radius*2,.12f,1.31f,step%2==0?Saffron:Gold);
            }
            var start=new Vector3(-42,-.65f,0);
            var across=Vector3.right*84;
            var deep=Vector3.forward*38;
            Quad(start,start+deep,start+deep+across,start+across,Hex(0x158396));
            // Glancing light breaks into irregular, still bands on the river.
            for(int k=0;k<40;k++)
            {
                float z=1f+k*.91f;
                float side=k%2==0?-1:1;
                float centre=side*(4f+(k*17%19)*.76f);
                Tile(centre,z,1.15f+(k%5)*.46f,.082f,k%3==0?Light:Mint,-.62f);
                if(z>10)Tile(1.1f*Mathf.Sin(k*3.4f),z,1+(k%5)*.76f,.24f,k%2==0?Gold:Light,-.59f);
            }
            for(int s=-1;s<=1;s+=2)
            {
                for(int k=0;k<3;k++)
                {
                    var a=left+Vector3.right*(k*.12f+.08f);
                    var b=end+Vector3.right*(k*.24f+.20f);
                    if(s==1){a=Vector3.Scale(a,mirror);b=Vector3.Scale(b,mirror);}
                    a.y=b.y=.018f;
                    var inward=Vector3.left*(.07f*s);
                    Quad(a,b,b+inward*2,a+inward,k==1?Gold:Jade);
                }
                // Far-bank silhouettes frame the sun without closing the view.
                for(int k=0;k<3;k++)
                {
                    float x=s*(11.5f+k*8.3f),z=27+k*3,h=5.25f+3.6f*(k%2);
                    var summit=new Vector3(x,h,z);
                    var corner=new Vector3(x+s*1.35f,-.68f,z-3.7f);
                    Tri(new Vector3(x-s*7.4f,-.68f,z),summit,corner,Saffron);
                    Tri(corner,summit,new Vector3(x+s*7.4f,-.68f,z),Plum);
                    Tri(summit,summit+new Vector3(-1,-.96f,-.08f),summit+new Vector3(1,-.96f,-.08f),Gold);
                }
            }
            // Preserve the teal/gold poster palette at long viewing distances.
            return Backdrop("Nile at sunrise");
        }

        Mesh Feathers()
        {
            // Two gilt fans at the edge of the landing unfold once, only after
            // the final input deadline. No spin, additive flash or camera change.
            for(int k=0;k<6;k++)
            {
                float angle=.13f+.23f*k;
                var axis=new Vector3(Mathf.Sin(angle),Mathf.Cos(angle),0);
                var cross=new Vector3(axis.y,-axis.x,0);
                var start=Vector3.forward*(.014f*k);
                var tip=start+axis*(2.19f+.47f*Mathf.Sin(k*.68f));
                var shoulder=Vector3.Lerp(start,tip,.75f);
                var l=shoulder-cross*.175f;
                var r=shoulder+cross*.175f;
                Tri(start,l,tip,k%2==0?Nile:Jade);
                Tri(start,tip,r,k%2==0?Gold:Mint);
                Tri(tip,Vector3.Lerp(tip,l,.52f),Vector3.Lerp(tip,r,.52f),Light);
            }
            Disc(Vector3.back*.015f,.30f,Ink);
            Disc(Vector3.back*.025f,.245f,Gold);
            Diamond(Vector3.back*.035f,.14f,.20f,Jade);
            return Bake("Sun feathers");
        }

        void TrimSeams(float remaining)
        {
            // The moving gold fillets cover -3..22 metres. Pin their near end
            // and cut the far end at the arch, never out on the river.
            float length=(3+Mathf.Clamp(remaining,0,22))/25;
            foreach(var seam in seams)
            {
                var scale=seam.localScale;
                scale.z=length;
                seam.localScale=scale;
                var p=seam.localPosition;
                p.z=3*(length-1);
                seam.localPosition=p;
            }
        }

        void DrawDawn(float time)
        {
            if(!HasTerrace)return;
            TrimSeams((Trial.Duration-time)*Trial.Speed);
            float after=chart[chart.Length-1].Deadline+.02f;
            Daybreak=escaping?Mathf.SmoothStep(0,1,Mathf.InverseLerp(after,Trial.Duration-.05f,time)):0;
            for(int i=0;i<2;i++)Reveal(wings[i],(i*2-1)*Daybreak,Daybreak);
            if(Daybreak<=0)return;
            View.backgroundColor=Color.Lerp(View.backgroundColor,Hex(0xff8172),Daybreak);
            // Compute from the run clock each draw, including a paused frame.
            // Repeated calls at one time cannot shrink the eclipse twice.
            float rim=(.46f+.54f*pressure/6f)*(1-Daybreak);
            if(rim<.04f)rim=0;
            Reveal(eclipse,rim,rim);
        }
    }
}
