using System.Collections.Generic;
using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        // A fork changes the next stretch of running surface. All three cross-sections
        // clear the same dodge envelope; the artwork never deals contact damage.
        Course route;
        readonly List<Transform> scenery = new List<Transform>();
        readonly Mesh[] decks = new Mesh[4];
        readonly Mesh[,] temples = new Mesh[4,4];
        static readonly Color Jade = Hex(0x126374), Nile = Hex(0x093750), Mint = Hex(0x54e7cb),
            Clay = Hex(0xb04c38), Saffron = Hex(0xf89c39), Ash = Hex(0x281932), Steel = Hex(0x48305a);
        static readonly Color[] Skies = { Hex(0xdf3f6e),Hex(0x79cdda),Hex(0xe97642),Hex(0x74284e) };

        int proposed=-1, previewRoom=-1;
        Hall shown;
        float dwellStart, raisedAt;

        public void Preview(int room,int path,float now)
        {
            // Passing through the centre on the way across is not a choice.
            // Only raise a view of the next room after the feet settle in the lane.
            if(proposed!=path){proposed=path;dwellStart=now;return;}
            Hall style=Course.RouteHall(path);
            if(now-dwellStart<.22f || (previewRoom==room && shown==style))return;
            previewRoom=room;shown=style;raisedAt=now;
            PlaceRoad(room,room,0,Vector3.forward*(room*Length),style);
        }

        void PlaceRoad(int block,int room,int face,Vector3 start,Hall? preview=null)
        {
            int style=(int)(preview??route.Halls[room]);
            int section=route.First+room;
            int depth=route.Infinite ? (section<10?section/5:2+section/2%2) : Mathf.Clamp(room-1,0,3);
            int slot=block+1;
            if(style==0)
            {
                if(track[face]==null)track[face]=Road((Face)face);
                Place(sections,slot,track[face],start);
                // Reserve the same index range even for the uncommitted rooms.
                if(slot==scenery.Count)scenery.Add(Item("Temple",track[face]));
                scenery[slot].gameObject.SetActive(false);
                return;
            }
            Hall hall=(Hall)style;
            if(!decks[style])decks[style]=Causeway(hall);
            if(!temples[style,depth])temples[style,depth]=BuildTemple(hall,depth);
            Place(sections,slot,decks[style],start);
            Place(scenery,slot,temples[style,depth],start);
        }

        void DrawRoad(float time)
        {
            int current=Mathf.Clamp((int)(time/Trial.Passage),0,route.Halls.Length-1);
            bool normal=!route.Infinite && route.Halls.Length==5;
            float opening=Trial.Passage-Trial.Commit;
            if(normal)current=Mathf.Clamp((int)((time+opening)/Trial.Passage),0,4);
            Color sky=Skies[(int)route.Halls[current]];
            if(normal && current>0)
            {
                float elapsed=time+opening-current*Trial.Passage;
                sky=Color.Lerp(Skies[(int)route.Halls[current-1]],sky,Mathf.SmoothStep(0,1,elapsed/1.2f));
            }
            View.backgroundColor=Color.Lerp(sky,Hex(0x241946),alarm*.78f);
            for(int i=0;i<route.Halls.Length;i++)
            {
                bool preview=i==previewRoom;
                if(!preview && route.Halls[i]==Hall.Entrance)continue;
                // The temple opens up from the ground beyond the fork. No camera
                // zoom, roll or horizontal input is needed to land on the bridge.
                float start=preview ? raisedAt : i*Trial.Passage-opening;
                float grow=normal && i<4 ? Mathf.SmoothStep(0,1,(time-start)/.62f) : 1;
                scenery[i+1].localPosition=Vector3.forward*(i*Length)-Vector3.up*(1-grow)*7.8f;
            }
        }

        public bool ShowsPreview(int room,int path)=>previewRoom==room && shown==Course.RouteHall(path) &&
            sections[room+1].GetComponent<MeshFilter>().sharedMesh==decks[(int)shown] &&
            scenery[room+1].localPosition.y>-.01f;

        public bool ShowsHall(int room,Hall expected)
        {
            if(route.Halls[room]!=expected || expected==Hall.Entrance)return false;
            return sections[room+1].GetComponent<MeshFilter>().sharedMesh==decks[(int)expected] &&
                scenery[room+1].gameObject.activeSelf && scenery[room+1].localPosition.y>-.01f &&
                scenery[room+1].GetComponent<MeshFilter>().sharedMesh.name.StartsWith(expected.ToString());
        }

        // Inlay just above the deck. A strip is always wound in world space so it
        // can follow a sawtooth break, a water reflection or a string of gold tiles.
        void Tile(float x,float z,float radius,float length,Color tint,float height=.018f)
        {
            var p=new Vector3(x,height,z);
            var a=Vector3.right*radius;
            var b=Vector3.forward*length;
            Quad(p-a,p+b,p+a,p-b,tint);
        }

        Mesh Causeway(Hall hall)
        {
            bool oasis=hall==Hall.Lotus, forge=hall==Hall.Forge;
            float half=oasis?2.95f:forge?1.89f:2.33f;
            Color sand=oasis?Hex(0xffe8b3):forge?Hex(0x6a4863):Hex(0xffbd66);
            Color edge=oasis?Jade:forge?Ash:Plum;
            Color line=oasis?Mint:forge?Saffron:Gold;
            float step=Length/12;
            Block(0,-.38f,Length/2,half*2,.66f,Length,edge);
            for(int i=0;i<12;i++)
            {
                float z=(i+.5f)*step;
                Block(0,-.06f,z,2*half,.12f,step-.033f,i%2==0?sand:Color.Lerp(sand,edge,.09f));
                if(forge)
                {
                    // Basalt slabs over a continuous channel of molten gold.
                    Block(0,-.029f,z,2*half,.016f,step,Saffron);
                    for(int side=-1;side<=1;side+=2)
                    {
                        float x=side*(half-.14f);
                        Vector3 P(float across,float along)=>new Vector3(x-side*across,.01f,z+along);
                        Tri(P(0,-1.22f),P(.57f,-.46f),P(0,.94f),Ash);
                        Tri(P(0,-.96f),P(.41f,-.44f),P(0,-.28f),line);
                        Tri(P(.39f,-.46f),P(.94f,.31f),P(.48f,-.52f),Ash);
                    }
                }
                else
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        float x=side*(half-.40f);
                        Tile(x,z,.21f,.78f,edge);
                        Tile(x,z,.128f,.57f,line,.023f);
                        Tile(x,z+1.3f,.066f,.23f,edge);
                    }
                }
            }
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*(half-.095f);
                Block(x,.011f,Length/2,.19f,.054f,Length,edge);
                Block(x,.043f,Length/2,.068f,.015f,Length,line);
                if(!forge)Block(x-side*.61f,.008f,Length/2,.036f,.014f,Length,edge);
            }
            return Bake(hall+" bridge");
        }

        Mesh BuildTemple(Hall hall,int depth)
        {
            bool water=hall==Hall.Lotus, kiln=hall==Hall.Forge;
            float floor=water?-.54f:kiln?-2.45f:-1.60f;
            Color surface=water?Hex(0x117f93):kiln?Hex(0xe3502c):Hex(0xbd5261);
            // A lower plane moving in true perspective supplies depth between pylons.
            for(int j=0;j<6;j++)
            {
                float z=Length*j/6;
                Vector3 p=new Vector3(-28,floor,z), f=Vector3.forward*(Length/6), w=Vector3.right*56;
                Quad(p,p+f,p+f+w,p+w,surface);
            }
            for(int s=-1;s<=1;s+=2)
            {
                for(int i=0;i<34;i++)
                {
                    float x=s*(2.65f+(i*17%31)*.4f),z=(.5f+i)*Length/34;
                    Tile(x,z,water?.97f:.27f,water?.08f:.66f,
                        water?(i%3==0?Mint:Jade):kiln?(i%3==0?Gold:Clay):Violet,floor+.02f);
                }
                int count=water?4:kiln?5+depth:5;
                for(int i=0;i<count;i++)
                {
                    float z=(i+.5f)*Length/count;
                    if(depth==3 && kiln)JudgmentHall(s,z,i);
                    else if(water)Garden(s,z,i,depth);
                    else if(kiln)Foundry(s,z,i,depth);
                    else Orrery(s,z,i,depth);
                }
                if(depth==3 && !kiln)
                    for(int j=0;j<3;j++)Guardian(s,s*(water?4.0f:3.45f),Length*(j+.51f)/3,water?Jade:Plum);
            }
            return Bake(hall+" "+depth);
        }

        void Garden(int side,float z,int n,int depth)
        {
            float x=side*(4.05f+((n+depth)%2)*1.6f);
            // Open pools, alabaster plinths and oversized enamel lotus flowers.
            float h=.96f+((n+depth)%3)*.42f;
            Block(x,-.11f,z,1.72f,.77f,1.7f,Nile);
            Block(x,.28f,z,1.48f,.13f,1.48f,Mint);
            Block(x,h*.5f,z,.5f,h,.5f,Jade);
            Block(x,h-.14f,z,.62f,.12f,.62f,Gold);
            var basePoint=new Vector3(x,h,z-.18f);
            for(int k=-3;k<=3;k++)
            {
                float a=k*.39f;
                var stem=new Vector3(Mathf.Sin(a),Mathf.Cos(a),0);
                var normal=new Vector3(-stem.y,stem.x,0);
                var p=basePoint+Vector3.forward*(.05f*Mathf.Abs(k));
                var tip=p+stem*(1.95f-.13f*Mathf.Abs(k));
                var mid=Vector3.Lerp(p,tip,.61f);
                var b=mid+normal*.36f;var c=mid-normal*.36f;
                Color light=k==0?Light:k%2==0?Mint:Hex(0x31b7ac);
                Tri(p,b,tip,k==0?Gold:Jade);Tri(p,tip,c,light);
                Tri(tip,Vector3.Lerp(tip,b,.19f),Vector3.Lerp(tip,c,.19f),Light);
            }
            // Low stone islands and clusters of papyrus along the far bank.
            x=side*(10+n%2*2);
            Block(x,-.22f,z,6,.83f,7,Jade);
            Block(x,.2f,z,6,.16f,7,Mint);
            for(int j=-1;j<=1;j++)
            {
                float b=x+j*1.25f;
                float tall=4.5f+j*1.05f+(n+depth)%3;
                Block(b,tall/2,z,.41f,tall,.58f,Nile);
                Block(b,tall-.2f,z,.55f,.16f,.69f,Gold);
                var o=new Vector3(b,tall,z);
                for(int k=-2;k<=2;k++)
                {
                    Vector3 tip=o+new Vector3(k*.96f,1.22f-.24f*Mathf.Abs(k),-.1f);
                    Tri(o,tip,tip+Vector3.down*.57f,k<0?Nile:Jade);
                }
            }
        }

        void Orrery(int s,float z,int n,int depth)
        {
            // Alternating full and broken solar rings echo the staggered rhythm.
            float h=2.68f+(n%2)*.69f;
            float x=s*(4.9f+(n+depth)%2*.72f);
            var o=new Vector3(x,h,z);
            Block(x,.08f,z,1.13f,4.3f,1.22f,Plum);
            Block(x,.52f,z,2.1f,.18f,1.39f,Gold);
            Block(x,1.1f,z,1.7f,.6f,1.22f,Ink);
            Disc(o,.84f,Ink,32);
            Disc(o+Vector3.back*.02f,.70f,Saffron,32);
            Disc(o+Vector3.back*.04f,.53f,Gold,32);
            Disc(o+Vector3.back*.06f,.28f,Light,24);
            for(int j=0;j<32;j++)
            {
                Vector3 Ray(int k)
                {
                    float theta=k*Mathf.PI/16;
                    return new Vector3(Mathf.Cos(theta),Mathf.Sin(theta),0);
                }
                var a=Ray(j);var b=Ray(j+1);
                Quad(o+a*1.73f,o+b*1.73f,o+b*1.96f,o+a*1.96f,Ink);
                if((j+depth+n)%8<6)
                    Quad(o+a*1.49f,o+b*1.49f,o+b*1.68f,o+a*1.68f,Gold);
                if(j%2==0)Tri(o+a*.9f,o+b*.90f,o+(a+b)*(j%4==0?.71f:.58f),j%4==0?Ink:Gold);
            }
            Block(s*8f,1.7f,z+1,2,10+n%3,2.2f,Clay);
            Block(s*8f,4.7f,z+1,2.27f,.31f,2.48f,Gold);
        }

        // The vault opens into a procession of black stone sentinels over the
        // furnace. Heads and gold collars stay clear of every live blade.
        void JudgmentHall(int s,float z,int n)
        {
            Color stone=Hex(0x171329),lapis=Hex(0x323665);
            float x=3.86f*s;
            Block(6.40f*s,3.5f,z,1.87f,15,6.38f,lapis);
            Block(5.42f*s,3.9f,z,.12f,13,1.6f,stone);
            Block(5.32f*s,3.9f,z,.16f,13,.22f,Gold);
            Block(5.17f*s,-.5f,z,.22f,.22f,6.36f,Gold);
            if(n%2==0)Guardian(s,x,z,stone);
            else
            {
                Block(x,2.05f,z,1.77f,10,1.86f,stone);
                Block(x,1.18f,z,1.96f,.18f,2.02f,Gold);
                Block(x,1.51f,z,1.92f,.38f,2.0f,Jade);
                Block(x,3.92f,z,2.35f,.24f,2.50f,Gold);
                Vector3 o=new Vector3(x,2.79f,z-.97f);
                Diamond(o,.45f,.96f,Gold);
                Diamond(o+Vector3.back*.025f,.33f,.80f,Plum);
                Diamond(o+Vector3.back*.05f,.20f,.56f,Mint);
                Block(s*2.4f,5.22f,z,4.8f,1.46f,1.74f,stone);
                Block(s*2.4f,4.56f,z,4.8f,.094f,1.82f,Gold);
                // Fan of bronze feathers above the lintel.
                for(int j=0;j<8;j++)
                {
                    Vector3 p=new Vector3(s*(.32f+j*.39f),4.73f,z-.90f);
                    var wing=new Vector3(s*.76f,.95f-j*.043f,0);
                    var w=Vector3.right*(s*.29f);
                    Quad(p,p+wing,p+wing+w,p+w,j%2==0?Saffron:Gold);
                }
                if(s==1)
                {
                    var seal=new Vector3(0,5.04f,z-1.02f);
                    Disc(seal,.61f,Gold);
                    Disc(seal+Vector3.back*.03f,.50f,Jade);
                    Diamond(seal+Vector3.back*.05f,.22f,.41f,Mint);
                }
            }
        }

        void Guardian(int s,float x,float z,Color stone)
        {
            // Profile facing the central path, with an inlaid turquoise eye and
            // a fan collar. The muzzle points inward, above the response channel.
            Vector3 P(float inward,float y,float d=0)=>new Vector3(x-inward*s,y,z+d);
            Block(x,.06f,z,2.29f,5.11f,2.5f,stone);
            Block(x,.13f,z,2.47f,.22f,2.74f,Gold);
            Block(x,1.55f,z,2.18f,2.7f,2.62f,stone);
            Block(x,2.20f,z,2.46f,.18f,2.74f,Saffron);
            for(int j=0;j<3;j++)
            {
                var p=P(0,2.02f-j*.24f,-1.36f);
                var left=p+new Vector3(-.94f,-.25f,0);
                var right=p+new Vector3(.94f,-.25f,0);
                var low=Vector3.down*.105f;
                Quad(left,p,right,p+low,j==1?Mint:Gold);
            }
            Vector3 A(float a,float y)=>P(a,y,-1.18f);
            var nose=A(1.53f,3.00f);var brow=A(.35f,4.12f);var jaw=A(.90f,2.51f);
            var back=A(-.89f,3.79f);var neck=A(-1.18f,2.46f);
            Quad(nose,brow,back,jaw,stone);
            Tri(jaw,back,neck,stone);
            Tri(nose,A(.44f,3.71f),jaw,Hex(0x313253));
            for(int i=0;i<2;i++)
            {
                float e=-.04f-.67f*i;
                var tip=A(e-.33f,5.79f-i*.42f);
                Tri(A(e+.36f,3.8f),tip,A(e-.34f,3.65f),stone);
                Tri(A(e+.15f,3.97f),tip,A(e-.18f,3.92f),Gold);
            }
            Vector3 v=Vector3.back*.04f;
            Tri(brow+v,nose+v,A(.43f,3.81f)+v,Gold);
            var eye=A(.31f,3.49f)+v;
            Diamond(eye,.37f,.145f,Mint);
            Diamond(eye+v,.08f,.14f,Light);
            Quad(jaw+v,neck+v,neck+v+Vector3.down*.13f,jaw+v+Vector3.down*.13f,Gold);
        }

        void Foundry(int s,float z,int n,int depth)
        {
            // Black inclined buttresses over an open ravine. Leave a clear aperture
            // around every red weapon and the central overhead pickup.
            float x=s*(3.84f+.32f*(n%2));
            float h=4.58f+depth*.45f+(n%2)*.47f;
            Block(x,h*.5f-1.6f,z,1.55f,h+3.4f,2.10f,Ash);
            Block(x,.39f,z,1.92f,.28f,2.41f,Clay);
            Block(x,.62f,z,1.82f,.12f,2.28f,Saffron);
            Vector3 P(float a,float y,float d=0)=>new Vector3(s*a,y,z+d);
            // Each arch has two bevels. Its inner point stays above the weapon rail.
            var a=P(3.07f,1.45f);var b=P(3.07f,h+.52f);
            var c=P(1.20f-depth*.19f,h-.28f);var d=P(2.68f,2.87f);
            Quad(a,b,c,d,Ash);
            var back=Vector3.forward*.92f;
            Quad(c,c+back,d+back,d,Steel);
            Quad(d,d+back,a+back,a,Clay);
            var inlay=Vector3.back*.025f;
            Tri(a+inlay,c+inlay,Vector3.Lerp(b,c,.78f)+inlay,Saffron);
            Tri(a+inlay,Vector3.Lerp(a,c,.49f)+inlay,d+inlay,Clay);
            var jewel=P(3.46f,1.92f,-1.07f);
            Diamond(jewel,.45f,1.02f,Plum);
            Diamond(jewel+Vector3.back*.02f,.27f,.79f,Saffron);
            Diamond(jewel+Vector3.back*.04f,.11f,.42f,Light);
            // Distant broken spillways stand behind the ribs.
            Block(s*8.4f,2.23f,z,2.81f,11.5f,3.82f,Ink);
            Block(s*8.4f,4.6f,z,3.13f,.24f,4.08f,Clay);
            Block(s*8.38f,.72f,z-1.98f,.88f,7.95f,.12f,Saffron);
            Block(s*8.40f,1.12f,z-2.06f,.43f,7.21f,.07f,Gold);
            if((n+depth)%2==0)
            {
                var p=P(6,-2.40f,-1.7f);
                for(int j=-2;j<=2;j++)
                {
                    var mid=p+Vector3.right*(j*.34f);
                    Tri(mid-Vector3.right*.24f,mid+Vector3.right*.24f,
                        mid+Vector3.up*(1.92f-.32f*Mathf.Abs(j))+(s*.52f)*Vector3.right,j%2==0?Gold:Saffron);
                }
            }
        }
    }
}
