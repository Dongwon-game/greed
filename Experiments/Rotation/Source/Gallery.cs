using System;
using System.Collections.Generic;
using UnityEngine;
using GreedLast;
using Move = GreedLast.GreedLastAvoidanceType;

namespace GreedChamber
{
    // Keep the sun and the camera level. The new face travels down the edge of the
    // track over eight metres, outside the player's silhouette and response lane.
    internal sealed class Gallery : IDisposable
    {
        const float R = 2.35f, LaneWidth = 1.26f;
        const float Length = Trial.Passage * Trial.Speed;
        static readonly Color Ink = Hex(0x291331), Plum = Hex(0x552357), Violet = Hex(0x803866),
            Gold = Hex(0xffc534), Light = Hex(0xffebb5), Hot = Hex(0xff4023), Ember = Hex(0xa31e44);
        public static readonly Color[] Colors = { Hex(0xffc56b), Hex(0x52d6c6), Hex(0xff7084), Hex(0xb59aff) };
        static readonly Color[] Routes = { Hex(0x50e2c0), Gold, Hex(0xff7764) };
        public static Color Hex(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        public readonly Camera View;
        public float DistanceOffset { get; set; }
        public float Distance { get; private set; }

        readonly Transform root, skyline, fork, highlight, core;
        readonly Material ink;
        readonly Texture2D shadow;
        readonly GreedLastCorridorRunner runner;
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> indices = new List<int>();
        readonly List<Transform> sections = new List<Transform>(), joins = new List<Transform>();
        readonly List<Transform> hazards = new List<Transform>(), sockets = new List<Transform>();
        readonly Mesh[] track = new Mesh[4], traps = new Mesh[4], bases = new Mesh[4];
        readonly Mesh[,] turns = new Mesh[4,4];
        Gate[] chart = Array.Empty<Gate>();

        public Gallery(Transform parent)
        {
            root = new GameObject("Sun road").transform;
            root.SetParent(parent,false);
            ink = new Material(Resources.Load<Shader>("ChamberInk"));
            View = new GameObject("Fixed horizon").AddComponent<Camera>();
            View.transform.SetParent(root,false);
            View.fieldOfView = 56;
            View.nearClipPlane = .08f;
            View.farClipPlane = 60;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Hex(0xdf3f6e);
            View.transform.localRotation = Quaternion.Euler(5.5f,0,0);
            View.gameObject.AddComponent<AudioListener>();
            shadow = new Texture2D(64,64,TextureFormat.RGBA32,false);
            for (int y=0;y<64;y++) for (int x=0;x<64;x++)
            {
                float a = Mathf.Clamp01(1f-new Vector2(x-31.5f,y-31.5f).sqrMagnitude/970f);
                shadow.SetPixel(x,y,new Color(.1f,.04f,.1f,a*a*.85f));
            }
            shadow.Apply();
            runner = GreedLastCorridorRunner.Create(root,shadow) ?? throw new Exception("Runner not loaded");
            skyline = Item("Split sun",Sky());
            fork = Item("Three paths",Fork());
            highlight = Item("Chosen seal",Selection());
            highlight.SetParent(fork,false);
            fork.gameObject.SetActive(false);
            core = Item("Winged resonance core",ResonanceCore());
            core.gameObject.SetActive(false);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int i=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            for(int j=0;j<4;j++) colors.Add(color);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);
            indices.Add(i);indices.Add(i+2);indices.Add(i+3);
        }
        void Tri(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            int i=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);
            colors.Add(color);colors.Add(color);colors.Add(color);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);
        }
        void Block(float x,float y,float z,float width,float height,float depth,Color tint)
        {
            var a = new Vector3(x-width/2,y-height/2,z-depth/2);
            var b = a + Vector3.up*height;
            var c = b + Vector3.right*width;
            var d = a + Vector3.right*width;
            var e = Vector3.forward*depth;
            Quad(a,b,c,d,tint);
            Quad(b,b+e,c+e,c,Color.Lerp(tint,Light,.12f));
            Quad(a,b,b+e,a+e,tint*.76f);
            Quad(d,c,c+e,d+e,tint*.66f);
            Quad(a,a+e,d+e,d,tint*.52f);
        }
        void Diamond(Vector3 origin,float w,float h,Color color)
        {
            Quad(origin-Vector3.right*w,origin+Vector3.up*h,origin+Vector3.right*w,origin-Vector3.up*h,color);
        }
        void Disc(Vector3 origin,float r,Color color,int count=20)
        {
            var previous = origin + Vector3.right*r;
            for (int i=1;i<=count;i++)
            {
                float angle=i*2*Mathf.PI/count;
                var p=origin+new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*r;
                Tri(origin,previous,p,color);
                previous=p;
            }
        }
        Mesh Bake(string name)
        {
            var mesh = new Mesh {name = name};
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
            meshes.Add(mesh);
            vertices.Clear(); colors.Clear(); indices.Clear();
            return mesh;
        }
        Transform Item(string name,Mesh mesh)
        {
            var item=new GameObject(name);
            item.transform.SetParent(root,false);
            item.AddComponent<MeshFilter>().sharedMesh=mesh;
            item.AddComponent<MeshRenderer>().sharedMaterial=ink;
            return item.transform;
        }

        Mesh ResonanceCore()
        {
            var turquoise=Hex(0x36efda);
            var teal=Hex(0x057a91);
            var rim=Hex(0xa75929);
            for(int d=-1;d<=1;d+=2)
            {
                // Splayed, stepped gold feathers, folded slightly away from the lens.
                Vector3 Wing(float x,float y) => new Vector3(x*d,y,x*.16f);
                for(int n=0;n<4;n++)
                {
                    float x=1.25f-n*.16f, y=.47f-n*.214f;
                    var p=Wing(.25f,.17f-n*.10f);
                    var q=Wing(x,y);
                    var edge=Wing(x-.12f,y-.17f);
                    var basePoint=p-Vector3.up*.095f;
                    Quad(p,q,edge,basePoint,Ink);
                    Tri(p,q,Vector3.Lerp(q,edge,.76f),n==0?Light:Gold);
                    Tri(p,Vector3.Lerp(q,edge,.76f),basePoint,n==0?Gold:rim);
                }
            }
            Disc(Vector3.zero,.48f,Ink,24);
            Disc(Vector3.back*.012f,.445f,Gold,24);
            Disc(Vector3.back*.024f,.377f,Ink,24);
            var crown=Vector3.up*.448f+Vector3.back*.06f;
            Disc(crown,.17f,Ink);
            Disc(crown+Vector3.back*.01f,.135f,Gold);
            Disc(crown+Vector3.back*.02f,.085f,Light);
            // Cut facets of the two scarab wing cases meet along a gold spine.
            for(int d=-1;d<=1;d+=2)
            {
                var top=new Vector3(.018f*d,.33f,-.06f);
                var upper=new Vector3(.244f*d,.206f,-.078f);
                var wide=new Vector3(.306f*d,-.07f,-.066f);
                var lower=new Vector3(.153f*d,-.246f,-.09f);
                var bottom=new Vector3(.018f*d,-.34f,-.055f);
                var peak=new Vector3(.10f*d,.08f,-.235f);
                Tri(top,upper,peak,Hex(0xc5ffec));
                Tri(upper,wide,peak,d<0?turquoise:teal);
                Tri(wide,lower,peak,teal);
                Tri(lower,bottom,peak,Hex(0x065a71));
                Tri(bottom,top,peak,d<0?teal:turquoise);
            }
            Diamond(Vector3.back*.10f,.027f,.34f,Gold);
            return Bake("Scarab of dawn");
        }

        public void CorePickup(float time)
        {
            const float collect=47.55f;
            bool visible=time>=43.5f && time<collect;
            if(core.gameObject.activeSelf!=visible)core.gameObject.SetActive(visible);
            if(!visible)return;
            // Stay above and beyond the final obstacle until its input window is clear.
            float pull=Mathf.SmoothStep(0,1,Mathf.InverseLerp(46.93f,collect,time));
            float hover=2.72f+.052f*Mathf.Sin(time*Mathf.PI*2);
            core.localPosition=new Vector3(0,Mathf.Lerp(hover,1.21f,pull),collect*Trial.Speed-.18f*pull);
            core.localRotation=Quaternion.Euler(0,10*Mathf.Sin((time-43.5f)*2),0);
            float appear=Mathf.SmoothStep(0,1,(time-43.5f)/.52f);
            core.localScale=Vector3.one*(appear*(1-pull));
        }

        Mesh Sky()
        {
            Disc(new Vector3(0,6.6f,53),8.4f,Gold,64);
            Quad(new Vector3(-2,-2,52),new Vector3(1.4f,16,52),
                new Vector3(2.05f,16,52),new Vector3(-1.35f,-2,52),View.backgroundColor);
            for (int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<8;i++)
                {
                    float x=side*(6f+i*8f);
                    var peak=new Vector3(x,2.3f+(i*7%5)*2f,46);
                    var a=new Vector3(x-8,-7,46);
                    var b=new Vector3(x+8,-7,46);
                    var center=new Vector3(x+2,-7,46);
                    Tri(a,peak,center,Violet);
                    Tri(center,peak,b,Plum);
                }
            }
            // Alpha zero tags the moving backdrop as exempt from corridor haze.
            for(int i=0;i<colors.Count;i++)
            {
                Color c=colors[i]; c.a=0; colors[i]=c;
            }
            return Bake("Dawn");
        }

        Mesh Road(Face face)
        {
            Color hue=Colors[(int)face];
            Color sand=Color.Lerp(hue,Light,.72f);
            Block(0,-.15f,Length/2,2*R,.30f,Length,sand);
            for(int side=-1;side<=1;side+=2)
            {
                Block(side*2.13f,.01f,Length/2,.44f,.05f,Length,Ink);
                Block(side*1.96f,.047f,Length/2,.05f,.03f,Length,hue);
                for(int i=0;i<24;i++)
                {
                    float z=(i+.5f)*Length/24f;
                    Block(side*1.66f,.005f,z,.06f,.01f,.56f,Color.Lerp(Violet,sand,.36f));
                    if(i%4!=1)continue;
                    int j=i/4;
                    float x=side*2.66f, h=2.5f+((j+side+1)%3)*.62f;
                    Color stone=side<0?Plum:Ink;
                    Block(x,.25f,z,1.02f,.5f,1.24f,stone);
                    Block(x,.55f,z,1.14f,.11f,1.36f,hue);
                    // Tapered obelisks alternate with three-petal capitals.
                    var p=new Vector3(x,h,z-.37f);
                    var left=Vector3.left; var up=Vector3.up;
                    Quad(p+.25f*left,p-.25f*left,p-.43f*left-up*h,p+.43f*left-up*h,stone);
                    var seam=p+side*.25f*left;
                    Quad(seam,seam+Vector3.forward*.74f,seam+Vector3.forward*.74f-up*h+side*.18f*left,
                        seam-up*h+side*.18f*left,side<0?Violet:Plum);
                    Block(x,h,z,.62f,.10f,.82f,Gold);
                    if ((j&1)==0)
                    {
                        Tri(p+.25f*left,p+up*.94f,p-.25f*left,stone);
                        Tri(p+.10f*left+up*.61f,p+up*.94f,p-.10f*left+up*.61f,Gold);
                        Diamond(p-up*.65f+Vector3.back*.01f,.12f,.39f,hue);
                    }
                    else
                    {
                        Diamond(p+up*.48f,.32f,.66f,hue);
                        for(int d=-1;d<=1;d+=2)
                            Tri(p,p+.57f*up,p+.76f*d*left+.78f*up,stone);
                    }
                    // Distant layered pylons behind the open sides.
                    Block(side*(4.7f+j%3),.6f,z+1.8f,1.2f,h+2,2.5f,side<0?Violet:Plum);
                    if(side<0)
                    {
                        Quad(new Vector3(-R,.012f,z-.4f),new Vector3(-R,.012f,z+.4f),
                             new Vector3(.9f,.012f,z+1.86f),new Vector3(.9f,.012f,z+1.67f),
                             Color.Lerp(sand,Plum,.34f));
                    }
                }
            }
            return Bake("Causeway");
        }

        Mesh Turn(int previous,int next)
        {
            // A 90 degree change takes a little over two seconds of forward travel.
            // Two illuminated rails trace quarter arcs outside the flat centre lane.
            int sign=(next-previous+4)%4==1?1:-1;
            for(int side=-1;side<=1;side+=2)
            {
                int index=side==sign?next:previous;
                for(int rail=0;rail<3;rail++)
                {
                    float radius=R-.05f-rail*.09f;
                    float halfWidth=rail==0?.28f:.042f;
                    Color dye=rail==0?Ink:rail==1?Colors[index]:Gold;
                    Vector3 a=default,b=default;
                    for(int i=0;i<=32;i++)
                    {
                        float t=i/32f;
                        float u=Mathf.SmoothStep(0,1,side==sign ? 1-t:t);
                        float theta=u*Mathf.PI*.5f;
                        var radial=new Vector3(side*Mathf.Sin(theta),-Mathf.Cos(theta),0);
                        var tangent=new Vector3(side*Mathf.Cos(theta),Mathf.Sin(theta),0);
                        var pivot=new Vector3(0,R,-6.3f+t*8.8f);
                        var centre=pivot+radial*radius;
                        var c=centre+tangent*halfWidth; var d=centre-tangent*halfWidth;
                        if(i>0)Quad(a,b,c,d,dye);
                        a=d; b=c;
                    }
                }
            }
            return Bake("Turning seams");
        }
        Mesh Fork()
        {
            for(int i=0;i<3;i++)
            {
                float x=(i-1)*LaneWidth;
                Color dye=Routes[i];
                // Three roads split from one shared inlay, well before crossing.
                Vector3 a=default,b=default;
                for (int k=0;k<=16;k++)
                {
                    float t=k/16f;
                    var centre=new Vector3(x*Mathf.SmoothStep(0,1,t),.031f+i*.002f,-10+10*t);
                    var w=Vector3.right*(.035f+.09f*t);
                    if(k>0)Quad(a,b,centre+w,centre-w,dye);
                    a=centre-w;b=centre+w;
                }
                Block(x,.023f,0,1.19f,.045f,.58f,Ink);
                Block(x,.053f,0,1.05f,.028f,.34f,dye);
                var o=new Vector3(x,2.28f,0);
                Diamond(o,.61f,.63f,Ink);
                Diamond(o+Vector3.back*.015f,.51f,.53f,dye);
                Diamond(o+Vector3.back*.03f,.445f,.465f,Ink);
                o+=Vector3.back*.05f;
                var r=Vector3.right; var u=Vector3.up;
                if(i==0)
                {
                    Quad(o-.21f*r+.18f*u,o+.21f*r+.18f*u,o+.16f*r-.09f*u,o-.16f*r-.09f*u,dye);
                    Tri(o-.16f*r-.09f*u,o+.16f*r-.09f*u,o-.265f*u,dye);
                    Tri(o-.18f*r+.17f*u,o+.02f*r+.17f*u,o-.14f*r-.07f*u,Light);
                }
                else if(i==1)
                {
                    Diamond(o,.315f,.315f,dye);
                    Disc(o+Vector3.back*.01f,.23f,dye);
                    Disc(o+Vector3.back*.02f,.16f,Ink);
                    Disc(o+Vector3.back*.03f,.11f,Light);
                }
                else
                {
                    Diamond(o,.24f,.31f,dye);
                    Tri(o-.24f*r,o+.31f*u,o,Light);
                    Tri(o+.24f*r,o-.31f*u,o,Hot);
                }
            }
            return Bake("Shield, sun, jewel");
        }
        Mesh Selection()
        {
            for(int side=-1;side<=1;side+=2)
            {
                var p=new Vector3(side*.63f,2.28f,-.025f);
                var wing=Vector3.right*(side*.34f);
                Tri(p,p+wing+Vector3.up*.12f,p+wing+Vector3.up*.34f,Light);
                Block(side*.47f,.04f,-2.2f,.065f,.025f,4.4f,Gold);
            }
            Diamond(new Vector3(0,3.05f,0),.105f,.13f,Light);
            return Bake("Guide");
        }
        public void ShowFork(float atTime,int selected)
        {
            bool visible=atTime>=0f;
            if (visible!=fork.gameObject.activeSelf)fork.gameObject.SetActive(visible);
            if(!visible)return;
            fork.localPosition=Vector3.forward*(atTime*Trial.Speed);
            bool chosen=selected>=0 && selected<3;
            if (chosen!=highlight.gameObject.activeSelf)highlight.gameObject.SetActive(chosen);
            if (chosen)highlight.localPosition=Vector3.right*((selected-1)*LaneWidth);
        }
        Mesh Socket(Face face)
        {
            bool side=face==Face.Left||face==Face.Right;
            float x=side?(face==Face.Left?1.35f:-1.35f):0;
            float w=side?.88f:3.15f;
            if(side)
            {
                Block(0,-R-.24f,0,2*R,.48f,.83f,Ink);
                Block(x,-R+.035f,0,w+.31f,.08f,.78f,Gold);
            }
            else if(face==Face.Ceiling)
            {
                for(int d=-1;d<=1;d+=2)
                {
                    Block(d*2.31f,0,0,.33f,2*R,.51f,Ink);
                    Block(d*2.31f,-R+.37f,0,.46f,.15f,.65f,Gold);
                }
                Block(0,-R-.09f,0,2*R+.55f,.42f,.57f,Ink);
                Block(0,-R+.07f,0,3.25f,.08f,.65f,Gold);
            }
            Block(x,-R+.07f,0,w,.14f,.49f,Ink);
            Block(x,-R+.145f,0,w*.9f,.02f,.33f,Ember);
            return Bake("Socket");
        }
        Mesh Blade(Face face)
        {
            bool side=face==Face.Left||face==Face.Right;
            if(side)
            {
                float x=face==Face.Left?1.35f:-1.35f;
                Block(x,.39f,0,.47f,.78f,.27f,Ember);
                Block(x,.43f,-.13f,.32f,.69f,.07f,Hot);
                var tip=new Vector3(x,1,-.17f);
                Tri(tip,tip+new Vector3(-.29f,-.26f,0),tip+new Vector3(.29f,-.26f,0),Hot);
                for(int i=0;i<3;i++)
                {
                    var p=new Vector3(x,.41f+.18f*i,-.185f);
                    Tri(p,p+new Vector3(-.11f,-.10f,0),p+new Vector3(.11f,-.10f,0),Light);
                }
            }
            else
            {
                bool floor=face==Face.Floor;
                float width=floor?3.12f:2.44f;
                Block(0,.25f,0,width,.48f,.36f,Ember);
                Block(0,.33f,-.155f,width,.27f,.08f,Hot);
                int count=floor?7:5;
                float span=width/count;
                for(int i=0;i<count;i++)
                {
                    var p=new Vector3((i-count/2)*span,1f,-.14f);
                    var a=p+new Vector3(-span*.44f,-.58f,0);
                    var b=p+new Vector3(span*.44f,-.58f,0);
                    var c=p+new Vector3(0,-.58f,-.12f);
                    Tri(a,c,p,Hot);Tri(c,b,p,Ember);
                    Tri(p,p+.29f*(a-p),p+.29f*(b-p),Light);
                }
            }
            return Bake("Seal");
        }

        // Keep objects and shared meshes alive across every route choice and endless chunk.
        void Place(List<Transform> pool,int index,Mesh mesh,Vector3 pos,float angle=0)
        {
            if(index==pool.Count)pool.Add(Item(mesh.name,mesh));
            Transform item=pool[index];
            if(!item.gameObject.activeSelf)item.gameObject.SetActive(true);
            item.GetComponent<MeshFilter>().sharedMesh=mesh;
            item.SetLocalPositionAndRotation(pos,Quaternion.Euler(0,0,angle));
        }
        static void HideUnused(List<Transform> pool,int used)
        {
            for(int i=used;i<pool.Count;i++)pool[i].gameObject.SetActive(false);
        }
        static Vector3 At(float z) => new Vector3(0,R,z);

        public void Reset(Face[] faces, Gate[] gates)
        {
            chart=gates;
            int seamCount=0;
            // One section of overlap in both directions keeps the view filled at the finish.
            for(int block=-1;block<=faces.Length;block++)
            {
                int face=(int)faces[Mathf.Clamp(block,0,faces.Length-1)];
                if(track[face]==null)track[face]=Road((Face)face);
                Vector3 start=Vector3.forward*(block*Length);
                Place(sections,block+1,track[face],start);
                if(block<=0 || face==(int)faces[block-1])continue;
                int previous=(int)faces[block-1];
                if(turns[previous,face]==null)turns[previous,face]=Turn(previous,face);
                Place(joins,seamCount++,turns[previous,face],start);
            }
            HideUnused(sections,faces.Length+2);
            HideUnused(joins,seamCount);
            for(int n=0;n<gates.Length;n++)
            {
                Gate g=gates[n];
                int i=(int)g.Side;
                if(traps[i]==null)
                {
                    bases[i]=Socket(g.Side);
                    traps[i]=Blade(g.Side);
                }
                float angle=90f*i;
                var p=At(g.Center*Trial.Speed);
                Place(sockets,n,bases[i],p,angle);
                Place(hazards,n,traps[i],p+Quaternion.Euler(0,0,angle)*Vector3.down*R,angle);
                hazards[n].gameObject.SetActive(false);
            }
            HideUnused(sockets,gates.Length);
            HideUnused(hazards,gates.Length);
        }
        public void Draw(float time,bool running,Move response,float phase,float direction,bool missed,float lane)
        {
            Distance=time*Trial.Speed;
            View.transform.localPosition=new Vector3(0,1.55f,Distance-3.02f);
            skyline.localPosition=Vector3.forward*Distance;
            for(int i=0;i<chart.Length;i++)
            {
                Gate g=chart[i];
                float to=g.Center-time;
                bool visible=to<=g.Pattern.CoreSeconds+.55f && to>=-.18f;
                var hazard=hazards[i];
                if (hazard.gameObject.activeSelf!=visible)hazard.gameObject.SetActive(visible);
                if(!visible)continue;
                float reach=g.Side==Face.Floor?.52f:g.Side==Face.Ceiling?2*R-1.20f:R-.09f;
                float extend=Mathf.SmoothStep(.11f,1,Mathf.InverseLerp(g.Pattern.CoreSeconds+.48f,.37f,to));
                float retract=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.18f,.016f,to));
                hazard.localScale=new Vector3(1,reach*extend*retract,1);
            }
            // Carry the feet and the shadow through the sidestep, including timing misses.
            float shift=response==Move.Twist && !missed
                ? direction*.54f*Mathf.SmoothStep(0,1,phase/.19f)*Mathf.SmoothStep(1,0,(phase-.43f)/.57f)
                : 0f;
            var foot=new Vector3(Mathf.Clamp(lane*LaneWidth+shift,-1.72f,1.72f),0,Distance);
            runner.Pose(foot,Quaternion.identity,Distance+DistanceOffset,running,response,phase,direction,missed);
        }
        public bool Aligned(int i,Gate gate)
        {
            Vector3 intended=Quaternion.Euler(0,0,90*(int)gate.Side)*Vector3.up;
            return Vector3.Dot(hazards[i].up,intended)>.999f && Vector3.Dot(sockets[i].up,intended)>.999f
                && Vector3.Distance(hazards[i].localPosition,At(gate.Center*Trial.Speed)-intended*R)<.001f;
        }
        public void Dispose()
        {
            runner.Dispose();
            foreach(var mesh in meshes)UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(shadow);
            UnityEngine.Object.Destroy(ink);
            UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
