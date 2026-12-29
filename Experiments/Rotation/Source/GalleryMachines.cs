using System.Collections.Generic;
using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        // Apparatus shares the authored take-off mark, contact time, reach and
        // response face. Only the silhouette and the approach motion differ.
        static float Reach(Face f)=>f==Face.Floor?.52f:f==Face.Ceiling?2*R-1.20f:R-.09f;
        Hall HallAt(Gate g)=>route.Halls[(int)(g.Center/Trial.Passage)];
        static bool Lateral(Face f)=>f==Face.Left || f==Face.Right;
        static float Hub(Face f)=>f==Face.Left?1.35f:f==Face.Right?-1.35f:0;
        static readonly Color Obsidian=Hex(0x150d25),Cinder=Hex(0xff5b2e),
            Flame=Hex(0xffab39),Ice=Hex(0xc6fff3),Indigo=Hex(0x3d205e);
        readonly List<Transform> wheels=new List<Transform>(),jaws=new List<Transform>();
        readonly List<int> pressing=new List<int>();
        int[] wheelIndex=System.Array.Empty<int>();
        Mesh ram,disc;

        Mesh Weapon(Hall hall,Face f)=>hall switch
        {
            Hall.Forge=>Crusher(f),
            Hall.Sun=>SolarStaff(f),
            Hall.Lotus=>Ripple(f),
            _=>Blade(f)
        };

        // The second stroke stays parked until the first window has closed.
        // In the forge the ram locks before a short hard drive. The river
        // rises in one fluid arc. Every tip reaches 1 at the same contact.
        static float Stroke(Hall hall,bool second,float advance,float to)
        {
            float u=Mathf.InverseLerp(ContactDelay,.015f,to+ContactDelay);
            if(hall==Hall.Forge)
            {
                float slide=second?Mathf.SmoothStep(.21f,.72f,Mathf.InverseLerp(.55f,.18f,to)):
                    Mathf.SmoothStep(.08f,.72f,Mathf.InverseLerp(1.08f,.54f,to));
                return Mathf.Lerp(slide,1,Mathf.SmoothStep(0,1,u*u));
            }
            if(hall==Hall.Lotus && !second)
                return Mathf.SmoothStep(.06f,1,Mathf.InverseLerp(1.42f,-.20f,to));
            return advance*Mathf.SmoothStep(.68f,1,u);
        }

        // A staggered bank of curved water jets with a bright foaming edge.
        Mesh Ripple(Face f)
        {
            bool side=Lateral(f);
            float span=side?.65f:f==Face.Ceiling?2.36f:3.10f;
            int count=side?3:7;
            float step=span/count;
            for(int j=0;j<count;j++)
            {
                int k=j-count/2;
                float x=Hub(f)+k*step;
                float tip=1-.085f*Mathf.Abs(k);
                Vector3 P(float a,float b,float d=0)=>new Vector3(x+step*a,b*tip,-.18f+d);
                var a=P(-.56f,0);var b=P(.56f,0);
                var c=P(.64f,.65f);var d=P(.14f,1);
                var e=P(-.42f,.71f);var ridge=P(.07f,.65f,-.09f);
                Quad(a,e,ridge,b,Jade);Tri(b,ridge,c,Mint);
                Tri(e,d,ridge,Nile);Tri(ridge,d,c,Mint);
                Tri(Vector3.Lerp(e,d,.48f),d,Vector3.Lerp(ridge,d,.60f),Ice);
                Tri(Vector3.Lerp(c,d,.51f),d,Vector3.Lerp(ridge,d,.60f),Light);
                Quad(c,b,b+Vector3.forward*.29f,c+Vector3.forward*.29f,Jade);
                Quad(e,a,a+Vector3.forward*.29f,e+Vector3.forward*.29f,Nile);
            }
            return Bake("Lotus cascade");
        }

        // An articulated shaft carrying a wheel on the working edge. The wheel
        // is independent of shaft scale so it stays round while extending.
        Mesh SolarStaff(Face f)
        {
            bool side=Lateral(f);
            float x=Hub(f),width=side?.46f:2.42f;
            Block(x,.38f,0,width,.76f,.29f,Indigo);
            Block(x,.41f,-.15f,width*.76f,.65f,.033f,Clay);
            for(int s=-1;s<=1;s+=2)
            {
                Block(x+s*width*.37f,.42f,-.19f,width*.075f,.63f,.03f,Gold);
                Vector3 E(float a,float h)=>new Vector3(x+s*width*a,h,-.19f);
                Quad(E(.06f,.54f),E(.52f,.54f),E(.5f,.93f),E(.18f,.84f),Indigo);
                Tri(E(.12f,.58f),E(.48f,.6f),E(.45f,.89f),Saffron);
                Tri(E(.45f,.89f),E(.31f,.70f),E(.48f,.60f),Light);
            }
            Block(x,.79f,-.02f,width*.32f,.36f,.24f,Saffron);
            return Bake("Sun axle");
        }

        Mesh SunWheel()
        {
            Vector3 P(float f,float size,float z)=>
                new Vector3(size*Mathf.Sin(f*Mathf.PI/6),size*Mathf.Cos(f*Mathf.PI/6),z);
            Disc(Vector3.zero,.82f,Indigo,36);
            for(int i=0;i<12;i++)
            {
                Tri(P(i,.71f,-.02f),P(i+.72f,1,-.02f),P(i+1,.71f,-.02f),i%3==0?Light:Saffron);
                Quad(P(i,.34f,-.04f),P(i,.73f,-.04f),P(i+.84f,.73f,-.04f),P(i+.58f,.34f,-.04f),
                    i%3==0?Light:Gold);
            }
            Disc(Vector3.back*.06f,.39f,Ember);
            Disc(Vector3.back*.08f,.26f,Gold);
            Diamond(Vector3.back*.10f,.15f,.21f,Light);
            return Bake("Clockwork solar saw");
        }

        // Tall iron counterweight above, triple anvils below, a brass-capped
        // horizontal battering ram at the side. Every hot nose stops at y=1.
        Mesh Crusher(Face f)
        {
            bool side=Lateral(f),floor=f==Face.Floor;
            float x=Hub(f),w=side?.80f:floor?3.1f:2.57f;
            Block(x,.31f,0,w*.65f,.62f,.39f,Steel);
            for(int j=-1;j<=1;j++)
                Block(x+w*j*.22f,.33f,-.209f,w*.055f,.56f,.03f,j==0?Gold:Cinder);
            Block(x,.65f,0,w,.36f,.52f,Obsidian);
            Block(x,.57f,-.27f,w,.052f,.032f,Flame);
            int count=side?1:3;
            float span=w/count;
            for(int j=0;j<count;j++)
            {
                float centre=x+span*(j-count/2);
                Vector3 P(float r,float t,float z=-.3f)=>new Vector3(centre+span*r,t,z);
                var a=P(-.49f,.65f);var b=P(-.33f,1);var c=P(.33f,1);var d=P(.49f,.65f);
                Quad(a,b,c,d,Cinder);
                Vector3 back=Vector3.forward*.59f;
                Quad(b,c,c+back,b+back,Light);
                Quad(a,b,b+back,a+back,Ember);
                Quad(c,d,d+back,c+back,Clay);
                Quad(P(-.36f,.93f,-.31f),P(-.33f,1,-.31f),P(.33f,1,-.31f),P(.36f,.93f,-.31f),Light);
                for(int s=-1;s<=1;s+=2)
                {
                    Quad(P(.38f*s,.65f,-.31f),P(.38f*s,.73f,-.31f),
                        P(0,.9f,-.31f),P(0,.82f,-.31f),Obsidian);
                    Tri(P(.26f*s,.65f,-.32f),P(0,.76f,-.32f),P(0,.65f,-.32f),Gold);
                }
            }
            return Bake(floor?"Popping anvils":side?"Foundry ram":"Smelting press");
        }

        Mesh Portcullis()
        {
            // Left and right halves slide independently outside the player's
            // corridor. The inner edge is x=0 and the headroom is at least 3.65m.
            Block(.64f,1.03f,0,1.16f,4.62f,.88f,Obsidian);
            Block(.36f,1.45f,-.49f,.28f,3.48f,.16f,Steel);
            Block(.21f,1.58f,-.58f,.062f,3.67f,.045f,Cinder);
            Block(.57f,.38f,-.50f,1.14f,.39f,.14f,Clay);
            Block(.55f,.59f,-.52f,1.06f,.043f,.18f,Flame);
            Vector3 P(float x,float y)=>new Vector3(x,y,-.62f);
            var a=P(.06f,2.28f);var b=P(-1.68f,3.75f);var c=P(-1.68f,4.37f);var d=P(1.22f,5.6f);
            Quad(a,b,c,d,Obsidian);
            Tri(a,d,P(1.22f,2.28f),Obsidian);
            var back=Vector3.forward*1.07f;
            Quad(a,b,b+back,a+back,Steel);
            Quad(c,d,d+back,c+back,Clay);
            var rim=Vector3.back*.024f;
            Quad(a+rim,b+rim,b+rim+Vector3.up*.085f,a+rim+Vector3.up*.29f,Flame);
            for(int i=0;i<3;i++)
                Diamond(P(.36f,1.02f+i*.45f),.09f,.15f,i==2?Light:Flame);
            return Bake("Forge sliding ribs");
        }

        void PrepareMachines()
        {
            if(!ram)ram=Portcullis();
            if(!disc)disc=SunWheel();
            pressing.Clear();
            if(wheelIndex.Length<chart.Length)wheelIndex=new int[chart.Length];
            int wheel=0;
            for(int i=0;i<chart.Length;i++)
            {
                Gate g=chart[i];
                Hall hall=HallAt(g);
                if(hall==Hall.Forge && !g.SecondStrike)
                {
                    int count=pressing.Count;
                    pressing.Add(i);
                    for(int s=0;s<2;s++)
                    {
                        int node=2*count+s;
                        if(node==jaws.Count)jaws.Add(Item(ram.name,ram));
                        jaws[node].gameObject.SetActive(false);
                    }
                }
                if(hall!=Hall.Sun)continue;
                wheelIndex[i]=wheel;
                if(wheel==wheels.Count)wheels.Add(Item(disc.name,disc));
                wheels[wheel++].gameObject.SetActive(false);
            }
            HideUnused(wheels,wheel);
            HideUnused(jaws,pressing.Count*2);
        }

        static float ClosingWidth(float to,float depth)
        {
            float close=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.68f,.33f,to));
            return Mathf.Lerp(3.60f,Mathf.Lerp(2.26f,1.87f,depth),close);
        }
        void DrawMachines(float time)
        {
            for(int j=0;j<pressing.Count;j++)
            {
                Gate g=chart[pressing[j]];
                float to=g.Center-time;
                float depth=Mathf.InverseLerp(4,15,route.Pressure[(int)(g.Center/Trial.Passage)]);
                float x=ClosingWidth(to,depth);
                if(broken[pressing[j]])x=Mathf.Lerp(x,3.6f,Mathf.SmoothStep(0,1,(powerNow-smashAt)/.29f));
                float grow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.75f,2.5f,to));
                bool active=to>=-1.36f && grow>0;
                for(int k=0;k<2;k++)
                {
                    var t=jaws[j*2+k];
                    if(t.gameObject.activeSelf!=active)t.gameObject.SetActive(active);
                    if(!active)continue;
                    int side=k*2-1;
                    t.localScale=new Vector3(side,grow,1);
                    t.localPosition=new Vector3(x*side,0,(g.Center+ContactDelay)*Trial.Speed+1.37f);
                }
            }
        }
        void RollSun(int i,Gate g,float to)
        {
            var t=wheels[wheelIndex[i]];
            var arm=hazards[i];
            float length=arm.localScale.y;
            float radius=Mathf.Min(g.Side==Face.Floor?.25f:.42f,length*.5f);
            if(!t.gameObject.activeSelf)t.gameObject.SetActive(true);
            t.localPosition=arm.localPosition+arm.up*(length-radius)+Vector3.back*.39f;
            float sweep=Expedition.Offbeat(g)?-1:1;
            float spin=90*(1-to/Trial.Beat)+28*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.5f,.24f,to));
            t.localRotation=Quaternion.Euler(0,0,sweep*spin);
            t.localScale=Vector3.one*radius;
        }
    }
}
