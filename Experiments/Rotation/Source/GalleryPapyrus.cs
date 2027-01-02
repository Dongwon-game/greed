using System.Collections.Generic;
using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        readonly Dictionary<int,Vector3> etchings=new Dictionary<int,Vector3>();
        void PreparePress()
        {
            var sky=Resources.Load<Texture2D>("PapyrusHorizon");
            var relief=Resources.Load<Texture2D>("TemplePrint");
            sky.wrapMode=relief.wrapMode=TextureWrapMode.Clamp;
            relief.anisoLevel=4;
            ink.SetTexture("_Horizon",sky);
            ink.SetTexture("_Relief",relief);
            View.gameObject.AddComponent<PapyrusPress>();
        }
        void Etch(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int sign,bool mirror=false)
        {
            int first=vertices.Count;
            Quad(a,b,c,d,Color.white);
            float left=sign<0?0:sign*.25f+.006f,right=sign<0?1:left+.238f;
            if(mirror){float tmp=left;left=right;right=tmp;}
            float layer=sign<0?1:2;
            etchings[first]=new Vector3(left,0,layer);
            etchings[first+1]=new Vector3(left,1,layer);
            etchings[first+2]=new Vector3(right,1,layer);
            etchings[first+3]=new Vector3(right,0,layer);
        }
        void ApplyEtching(Mesh mesh)
        {
            if(etchings.Count==0)return;
            var uv=new Vector3[vertices.Count];
            foreach(var pair in etchings)uv[pair.Key]=pair.Value;
            mesh.SetUVs(0,uv);
            etchings.Clear();
        }
        static float RoadHalf(Hall hall)=>hall==Hall.Lotus?2.95f:hall==Hall.Forge?1.89f:R;
        void StoneRoad(Hall hall)
        {
            float width=RoadHalf(hall);
            bool forge=hall==Hall.Forge;
            Color edge=hall==Hall.Lotus?Jade:forge?Ember:Plum;
            Color sand=hall==Hall.Lotus?Hex(0xf4e7c9):forge?Hex(0xdb9f72):Hex(0xffdfb4);
            Block(0,-.30f,Length/2,width*2,.59f,Length,Color.Lerp(sand,Plum,.63f));
            float span=Length/32;
            for(int row=0;row<32;row++)
            {
                float z=(row+.5f)*span;
                float x=-width;
                for(int col=0;col<5;col++)
                {
                    float end=Mathf.Min(width,x+(col==0 && row%2==0?.63f:1.23f));
                    var a=new Vector3(x+.007f,0,z-span*.5f+.006f);
                    var b=a+Vector3.forward*(span-.012f);
                    var w=Vector3.right*(end-x-.014f);
                    Color tint=Color.Lerp(sand,Plum,.014f*((row*5+col*3)%7));
                    Quad(a,b,b+w,a+w,tint);
                    // Broken dry-brush edges on the sandstone slabs.
                    for(int j=0;j<3;j++)
                    {
                        float t=((col*7+row*17+j*29)%63)*.01f;
                        Vector3 p=a+w*t+Vector3.up*.002f;
                        Tri(p,p+Vector3.forward*(.009f+j*.011f),p+w*(.16f+j*.09f),Color.Lerp(tint,Ink,.27f));
                    }
                    if(end>=width)break;
                    x=end;
                }
            }
            for(int side=-1;side<=1;side+=2)
            {
                Block(side*(width-.09f),.002f,Length/2,.18f,.019f,Length,edge);
                Block(side*(width-.095f),.015f,Length/2,.045f,.01f,Length,Gold);
                Block(side*(width-.28f),.005f,Length/2,.022f,.008f,Length,edge);
                for(int k=0;k<10;k++)
                {
                    float z=(k+.5f)*Length/10;
                    float x=side*(width-.04f);
                    Vector3 a=new Vector3(x,.009f,z), b=a+new Vector3(-side*(k%2==0?.76f:1.31f),0,.48f);
                    var f=Vector3.forward*.49f;
                    Quad(a,b,b+f*.72f,a+f,Color.Lerp(sand,Ink,.30f));
                }
            }
        }

        void Colonnade(Hall hall,int depth)
        {
            bool water=hall==Hall.Lotus,forge=hall==Hall.Forge;
            Color ground=water?Hex(0x527579):forge?Hex(0xad3723):Hex(0xd9a570);
            int count=water?5:forge?7+depth:6;
            float w=RoadHalf(hall);
            Block(0,-.74f,Length*.5f,58,.18f,Length,ground);
            for(int side=-1;side<=1;side+=2)
            {
                for(int k=0;k<26;k++)
                {
                    float x=side*(w+1+(k*13%17)*.46f);
                    Tile(x,(k+.5f)*Length/26,.28f+(k%7)*.12f,.062f,
                        water?Light:forge?Gold:Saffron,-.63f);
                }
                for(int i=0;i<count;i++)
                {
                    float z=(i+.5f)*Length/count;
                    float x=side*(w+1.03f+(water?.47f:0));
                    int sign=hall==Hall.Entrance?0:water?2:forge?1:3;
                    if((i+depth)%3==0)PrintedPylon(x,z,side,sign);
                    else LotusColumn(x,z,side,water?Jade:forge?Ink:Hex(0x39251f),i);
                    if(water && i%2==0)Garden(side,z+1.83f,i,depth);
                    if(forge && i%3==0)
                    {
                        if(depth==3)JudgmentHall(side,z+2,i);
                        else Foundry(side,z+2,i,depth);
                    }
                    // The second gallery frames the sky through the gaps.
                    float outerX=side*(w+5.6f);
                    if(i%2==0)PrintedPylon(outerX,z+1.9f,side,(sign+1)%4);
                    else LotusColumn(outerX,z,side,Plum,i);
                }
                if(depth==3&&!forge)Guardian(side,side*(w+3.3f),Length*.54f,water?Jade:Plum);
            }
        }

        void PrintedPylon(float x,float z,int side,int sign)
        {
            float h=6.25f;
            Block(x,.02f,z,2.03f,1.48f,1.92f,Ink);
            Block(x,.69f,z,2.09f,.14f,2.04f,Gold);
            Block(x,h*.5f+.7f,z,1.74f,h,1.72f,Plum);
            Vector3 o=new Vector3(x,.79f,z);
            Vector3 up=Vector3.up*(h-.13f);
            Vector3 start=o+new Vector3(-.866f,0,-.87f);
            var span=Vector3.right*1.732f;
            Etch(start,start+up,start+up+span,start+span,sign,side>0);
            start=o+new Vector3(-side*.88f,0,-.86f);
            span=Vector3.forward*1.72f;
            Etch(start,start+up,start+up+span,start+span,sign);
            Block(x,h+.81f,z,2,.23f,1.99f,Gold);
            Block(x,h+1,z,2.18f,.28f,2.14f,Ink);
        }

        void LotusColumn(float x,float z,int side,Color dye,int index)
        {
            float h=5.1f+(index%3)*.55f;
            Block(x,-.04f,z,1.76f,1.36f,1.76f,Ink);
            Block(x,.63f,z,1.65f,.13f,1.65f,Gold);
            const int n=18;
            for(int i=0;i<n;i++)
            {
                Vector3 At(int j,float y,float r)
                {
                    float t=j*Mathf.PI*2/n;
                    return new Vector3(x+r*Mathf.Sin(t),y,z-r*Mathf.Cos(t));
                }
                Color stone=Color.Lerp(dye,Light,.19f*Mathf.Max(0,Mathf.Sin(i*.35f))+(i%2)*.022f);
                void Ring(float low,float high,float a,float b,Color c)=>
                    Quad(At(i,low,a),At(i,high,b),At(i+1,high,b),At(i+1,low,a),c);
                Ring(.69f,.93f,.75f,.63f,stone);
                Ring(.93f,1,.65f,.65f,Gold);
                Ring(1,h,.62f,.53f,stone);
                Ring(h-.14f,h-.07f,.55f,.55f,Gold);
                Ring(h,h+.88f,.53f,.99f,stone);
                Ring(h+.88f,h+.96f,1,1,Gold);
                Tri(At(i,h,.54f),At(i+1,h,.54f),Vector3.Lerp(At(i,h+.72f,.94f),At(i+1,h+.72f,.94f),.5f),Gold);
            }
            if(index%2==0)return;
            // Notched vermilion streamers hang in the aisle, above the traps.
            Vector3 L(float t)=>new Vector3(x-side*(.5f+.42f*t),h+.6f-3.6f*t,z-.93f-.28f*Mathf.Sin(t*6));
            for(int j=0;j<12;j++)
            {
                var p=L(j/12f);var q=L((j+1)/12f);
                var width=Vector3.right*side*.28f;
                Quad(p,p+width,q+width,q,j%4==0?Ember:Hot);
                if(j==11)Tri(q,q+width,q+Vector3.down*.48f,Hot);
            }
        }
    }
}
