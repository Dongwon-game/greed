using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        static readonly Color Lapis=Hex(0x386acb),Iris=Hex(0xbba1ff),Azure=Hex(0x80ecff),
            Pearl=Hex(0xfffae3),Rose=Hex(0xff437c),Leaf=Hex(0x8dff87);
        static Vector3 Radial(float angle)=>new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);

        // Tapered, ink-backed facets retain their edge on the bright road
        // and the dark walls. No screen-space flash, camera kick or tint.
        void Quill(Vector3 a,Vector3 b,float width,Color fill,Color bevel)
        {
            var axis=b-a;
            var edge=new Vector3(axis.y,-axis.x,0).normalized*width;
            var joint=a+axis*.31f;
            Quad(a-axis*.05f,joint-edge,b+axis*.05f,joint+edge,Ink);
            var z=Vector3.back*.008f;
            Tri(a+z,joint+z-edge*.76f,b+z,fill);
            Tri(a+z,b+z,joint+z+edge*.76f,bevel);
        }

        // Horizontal expanding ellipses, split into dashes to keep the real
        // straight take-off mark legible between every pair of pulses.
        void Ripples(Vector3 origin,float radius,float width,float turn,Color dye)
        {
            Vector3 P(int i,float size,float h=0)
            {
                float a=turn+i*(Mathf.PI/24);
                return origin+new Vector3(Mathf.Cos(a)*size,h,Mathf.Sin(a)*size*.50f);
            }
            for(int i=0;i<48;i++)
            {
                if(i%6==0)continue;
                Quad(P(i,radius),P(i+1,radius),P(i+1,radius+width),P(i,radius+width),Indigo);
                float inner=radius+width*.18f,outer=radius+width*.83f;
                Quad(P(i,inner,.007f),P(i+1,inner,.007f),P(i+1,outer,.007f),P(i,outer,.007f),dye);
            }
        }

        void FalconRush(Vector3 body,float pulse)
        {
            // The wings form a different silhouette around each companion.
            // Leave the shield faces, hanging gold and life signs uncovered.
            bool fire=(dashStyle&PowerFX.Flame)!=0;
            bool heal=(dashStyle&PowerFX.Heal)!=0;
            bool shield=(dashStyle&PowerFX.Ward)!=0;
            bool rhythm=(dashStyle&PowerFX.Pulse)!=0;
            bool coins=(dashStyle&PowerFX.Gold)!=0;
            Color edge=heal?Leaf:shield?Mint:fire?Flame:rhythm?Azure:coins?Gold:Light;
            Color shade=heal?Jade:shield?Nile:fire?Hot:rhythm?Lapis:coins?Ember:Flame;
            int plumes=shield?2:fire?4:3;
            for(int s=-1;s<=1;s+=2)
            for(int i=0;i<plumes;i++)
            {
                var start=body+new Vector3(s*(.21f+.028f*i),.35f-i*.071f,.12f);
                float length=shield?.32f:heal?.42f:coins?.48f:.68f;
                float lift=heal?.47f:shield?.34f:rhythm?.24f:.13f;
                if(rhythm && i==1)length*=.62f;
                var tail=new Vector3(s*(length-.053f*i),lift-.135f*i,-.50f-.07f*i);
                var tip=start+tail*pulse;
                Quill(start,tip,(shield?.109f:.072f)*pulse,i==0?Pearl:edge,i==0?edge:shade);
                if(coins || rhythm)Diamond(tip+Vector3.back*.025f,.034f*pulse,.066f*pulse,edge);
                if(i==0 || shield || heal)continue;
                var trace=start+new Vector3(s*(.24f+.09f*i),-.44f,-.13f);
                Quill(trace,trace+new Vector3(s*.11f,-.14f,-.82f)*pulse,.020f*pulse,edge,Pearl);
            }
        }

        void Sunburst(Vector3 foot,float age)
        {
            float u=age/.58f,k=Envelope(age,.11f,.58f);
            var sun=foot+new Vector3(0,.68f,.67f+.78f*u);
            // A split corona opens to either side, not over the next cue.
            for(int s=-1;s<=1;s+=2)
            for(int i=-4;i<=4;i++)
            {
                var ray=Radial(i*.217f);
                ray.x*=s;
                float r=.45f+.97f*u;
                float length=(i%2==0?.64f:.38f)*k;
                Quill(sun+ray*r,sun+ray*(r+length),.093f*k,Gold,i%2==0?Pearl:Flame);
                var flash=sun+ray*(r+length+.18f*u);
                Diamond(flash,.042f*k,.071f*k,Pearl);
            }
        }

        void FireWake(Vector3 foot,float age)
        {
            // A line of coals winds up first. The flame itself erupts on
            // the delayed downstroke, a beat after the attack gesture.
            if(age<0)
            {
                float charge=Mathf.SmoothStep(0,1,1+age/Trial.Beat);
                for(int s=-1;s<=1;s+=2)
                for(int i=0;i<5;i++)
                {
                    var p=foot+new Vector3(s*(.70f+.08f*i),.014f,i*.32f);
                    var coal=p+new Vector3(s*.069f,.072f+.22f*charge,-.085f);
                    Quill(p,coal,.094f,Hot,Flame);
                    Diamond(coal+Vector3.up*(.06f+.16f*charge),.027f,.055f,Ember);
                }
                return;
            }
            // Kindle the near jets first. The wave moves up the avenue even
            // when the player continues running past the cast position.
            for(int s=-1;s<=1;s+=2)
            for(int i=0;i<6;i++)
            {
                float t=age-.047f*i;
                float k=Envelope(t,.13f,.39f);
                if(k<=0)continue;
                var basePoint=foot+new Vector3(s*(.62f+.11f*i),0,.40f*i-t);
                float h=k*(i%2==0?.82f:1.15f);
                var tip=basePoint+new Vector3(s*.19f,h,-.23f);
                Quill(basePoint,tip,.164f*k,Ember,Hot);
                var near=basePoint+Vector3.back*.068f;
                Quill(near,near+new Vector3(-s*.026f,h*.73f,-.24f),.094f*k,Flame,Light);
                Diamond(tip+Vector3.up*.15f,.035f*k,.069f*k,Gold);
            }
        }

        void LotusWard(Vector3 body,float age)
        {
            float pulse=Envelope(age,.12f,.46f);
            float size=ward?.74f+.20f*pulse:pulse;
            for(int s=-1;s<=1;s+=2)
            {
                var anchor=body+new Vector3(s*(.51f+.24f*pulse),.05f*Mathf.Sin(powerNow*4),.044f);
                Vector3 P(float x,float y,float z=0)=>anchor+new Vector3(s*x,y,z)*size;
                var a=P(-.16f,.26f);var b=P(.02f,.44f);var c=P(.24f,.32f);
                var d=P(.18f,-.20f);var e=P(-.06f,-.46f);
                Quad(a,b,c,d,Ink);
                Tri(a,d,e,Ink);
                var seam=P(.008f,.09f,-.026f);
                Tri(P(-.13f,.23f,-.014f),P(.02f,.385f,-.014f),seam,Ice);
                Quad(P(.02f,.385f,-.014f),P(.20f,.29f,-.014f),P(.14f,-.17f,-.014f),seam,Mint);
                Tri(seam,P(.14f,-.17f,-.014f),P(-.05f,-.39f,-.014f),Jade);
                Tri(seam,P(-.05f,-.39f,-.014f),P(-.13f,.23f,-.014f),Nile);
                Diamond(P(.018f,.04f,-.041f),.07f*size,.144f*size,Gold);
                Diamond(P(.018f,.04f,-.052f),.036f*size,.099f*size,Pearl);
            }
        }

        void Riposte(Vector3 foot,float age)
        {
            float u=age/.57f,k=Envelope(age,.12f,.57f);
            float r=.36f+2.05f*(1-(1-u)*(1-u));
            Ripples(foot,r,.17f*k,u,Mint);
            for(int i=0;i<12;i++)
            {
                var ray=Radial(i*(Mathf.PI/6));
                var p=foot+new Vector3(ray.x*r,0,ray.y*r*.5f);
                Quill(p,p+new Vector3(ray.x*.34f,k*(i%3==0?.71f:.43f),ray.y*.25f),k*.10f,Mint,Ice);
            }
        }

        void EchoTrace(Vector3 body,float age)
        {
            float k=Envelope(age,.17f,.56f);
            float size=primed?.77f+.23f*k:k;
            for(int i=0;i<6;i++)
            {
                var d=Radial(powerNow*4+i*Mathf.PI/3);
                var p=body+new Vector3(d.x*(.55f+.40f*k),-.34f+.11f*d.y,.40f*d.y);
                Diamond(p,.061f*size,.128f*size,Ink);
                Diamond(p+Vector3.back*.006f,.047f*size,.091f*size,Azure);
                Diamond(p+Vector3.back*.012f,.021f*size,.056f*size,Pearl);
            }
        }

        void WagerTrail(Vector3 body,float age)
        {
            if(stake>0)
            {
                // A hanging, double-edged stake. The pendant stays in sight
                // between the hand that stakes the gold and the one that banks it.
                var p=body+new Vector3(-.61f,-.16f+.035f*Mathf.Sin(powerNow*6),-.1f);
                Diamond(p,.141f,.24f,Ink);
                Diamond(p+Vector3.back*.008f,.116f,.197f,Gold);
                Diamond(p+Vector3.back*.014f,.083f,.15f,Ember);
                Diamond(p+Vector3.back*.020f,.051f,.098f,Rose);
                Diamond(p+new Vector3(.027f,.044f,-.026f),.019f,.041f,Pearl);
            }
            if(age>=.66f)return;
            for(int i=0;i<8;i++)
            {
                float t=(age-i*.034f)/.42f;
                if(t<=0 || t>=1)continue;
                float k=Mathf.Sin(Mathf.PI*t);
                var p=body+new Vector3(gestureSide*(1.80f-1.55f*t),-.56f+1.02f*k,1.44f-1.55f*t);
                Disc(p,.136f*k,Ink,8);
                Disc(p+Vector3.back*.007f,.115f*k,Gold,8);
                Disc(p+Vector3.back*.014f,.080f*k,Flame,8);
                Diamond(p+Vector3.back*.021f,.054f*k,.104f*k,Pearl);
            }
        }

        void BeatWaves(Vector3 foot,float age)
        {
            for(int i=0;i<2;i++)
            {
                float t=age-.18f*i;
                float k=Envelope(t,.08f,.51f);
                if(k<=0)continue;
                float r=.36f+t*3.19f;
                Ripples(foot+Vector3.up*.02f*i,r,.19f*k,-t*2,i==0?Iris:Azure);
                for(int j=0;j<12;j++)
                {
                    var ray=Radial(j*(Mathf.PI/6)-t*2);
                    var p=foot+new Vector3(ray.x*r,0,ray.y*r*.5f);
                    float h=k*(j%3==0?.44f:.18f);
                    Block(p.x,p.y+h*.5f,p.z,.055f*k,h,.043f,j%3==0?Azure:Lapis);
                }
            }
        }

        void LifeSigns(Vector3 body,float age)
        {
            for(int i=0;i<4;i++)
            {
                float t=age-.065f*i;
                float k=Envelope(t,.15f,.54f);
                if(k<=0)continue;
                var p=body+new Vector3((i%2==0?-1:1)*(.44f+.083f*i),-.54f+1.88f*t,.10f-.072f*i);
                // Emerald ankhs rise up and peel away from the shoulders.
                var loop=p+Vector3.up*(.11f*k);
                Disc(loop,.104f*k,Nile,12);
                Disc(loop+Vector3.back*.008f,.083f*k,Leaf,12);
                Disc(loop+Vector3.back*.014f,.048f*k,Jade,12);
                Block(p.x,p.y-.097f*k,p.z,.075f*k,.261f*k,.036f,Nile);
                Block(p.x,p.y-.097f*k,p.z-.024f,.039f*k,.237f*k,.025f,Leaf);
                Block(p.x,p.y,p.z-.044f,.26f*k,.079f*k,.022f,Nile);
                Block(p.x,p.y,p.z-.063f,.23f*k,.040f*k,.012f,Leaf);
            }
        }

        void Sight(float local,Vector3 body,float age)
        {
            float k=Envelope(age,.11f,.46f);
            if(k>0)
            {
                for(int s=-1;s<=1;s+=2)
                {
                    var p=body+new Vector3(s*(.62f+k*.29f),.27f,.29f);
                    Diamond(p,k*.29f,k*.16f,Indigo);
                    Diamond(p+Vector3.back*.009f,k*.225f,k*.106f,Ice);
                    Disc(p+Vector3.back*.018f,k*.083f,Lapis,12);
                    Diamond(p+Vector3.back*.027f,k*.038f,k*.063f,Pearl);
                }
            }
            // Open brackets hug the actual face of the next device. The target
            // is never drawn as a direction arrow or over the middle of a blade.
            int left=vision;
            for(int i=focusGate;i<chart.Length && (left>0 || i==MarkedGate);i++)
            {
                Gate g=chart[i];
                if(broken[i] || g.Center<local)continue;
                bool target=i==MarkedGate;
                if(!target && left<=0)continue;
                float z=(g.Center+ContactDelay)*Trial.Speed;
                if(z-Distance>25f)break;
                var normal=hazards[i].up;
                var pivot=new Vector3(0,R,z-.44f)-normal*(Lateral(g.Side)?1.34f:g.Side==Face.Floor?1.89f:.76f);
                if(Lateral(g.Side))pivot.y=1.35f;
                float turn=powerNow*2f;
                for(int j=0;j<4;j++)
                {
                    int sign=j%2==0?1:-1;
                    var d=Radial(turn+Mathf.PI*.5f*j);
                    var tip=pivot+.44f*d;
                    Quill(pivot+.23f*d,tip,.070f,target?Flame:Lapis,target?Light:Azure);
                    var edge=new Vector3(-d.y,d.x,0)*(.11f*sign);
                    Diamond(tip+edge,.029f,.029f,Pearl);
                }
                left--;
            }
        }

        // Cracks start in the socket of the destroyed device. Broken metal
        // fans into two showers, leaving the centre clear for the second hit.
        void BrokenTeeth(float age)
        {
            float u=age/.51f,k=1-u*u;
            float z=(smashBeat-route.Origin+ContactDelay)*Trial.Speed;
            float y=smashFace==Face.Floor?.41f:smashFace==Face.Ceiling?1.98f:1.28f;
            float x=smashFace==Face.Left?-1f:smashFace==Face.Right?1f:0;
            var origin=new Vector3(x,y,z-.26f);
            for(int i=0;i<22;i++)
            {
                float s=i%2==0?-1:1;
                float travel=1-(1-u)*(1-u);
                var p=origin+new Vector3(s*(.09f+travel*(.74f+.18f*(i%7))),
                    Mathf.Sin(i*1.71f)*travel+.57f*Mathf.Sin(Mathf.PI*u)-.64f*u*u,
                    -.052f*(i%5)-u*.20f*(i%6));
                var dir=Radial(i*2.5f+u*8f*s);
                float reach=k*(i%3==0?.47f:.244f);
                Quill(p,p+dir*reach,k*(i%3==0?.106f:.06f),i%3==0?Ember:Light,i%3==0?Cinder:Gold);
            }
        }
    }
}
