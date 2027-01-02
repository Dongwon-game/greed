using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        static Vector3 Radial(float angle)=>new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);

        // Two dry, open strokes running along the ground. The gap follows
        // the beat, leaving the take-off mark visible under both pulses.
        void Ripples(Vector3 origin,float radius,float width,float turn,Color dye)
        {
            for(int half=0;half<2;half++)
            {
                Vector3 p=default,rim=default;
                for(int i=0;i<=22;i++)
                {
                    float t=i/22f;
                    var ray=Radial(turn+half*Mathf.PI+t*2.93f);
                    var dir=new Vector3(ray.x,0,ray.y*.5f);
                    var q=origin+dir*(radius+.075f*t);
                    var edge=dir*(width*4*t*(1-t)*(1.32f-.71f*t));
                    if(i>0)
                    {
                        Quad(p-rim,q-edge,q+edge,p+rim,Sumi);
                        var h=Vector3.up*.007f;
                        Quad(p+h-rim*.81f,q+h-edge*.81f,q+h+edge*.32f,p+h+rim*.32f,dye);
                        if(i%7!=4)Quad(p+rim*1.15f,q+edge*1.15f,q+edge*1.42f,p+rim*1.42f,Gilt);
                    }
                    p=q;rim=edge;
                }
            }
        }

        void FalconRush(Vector3 body,float pulse)
        {
            bool fire=(dashStyle&PowerFX.Flame)!=0;
            bool heal=(dashStyle&PowerFX.Heal)!=0;
            bool shield=(dashStyle&PowerFX.Ward)!=0;
            bool rhythm=(dashStyle&PowerFX.Pulse)!=0;
            bool coins=(dashStyle&PowerFX.Gold)!=0;
            int plumes=shield?2:fire?4:3;
            for(int s=-1;s<=1;s+=2)
            for(int i=0;i<plumes;i++)
            {
                var start=body+new Vector3(s*(.21f+.028f*i),.35f-i*.071f,.12f);
                float length=shield?.32f:heal?.42f:coins?.48f:.68f;
                float lift=heal?.47f:shield?.34f:rhythm?.24f:.13f;
                if(rhythm && i==1)length*=.62f;
                Vector3 P(float x,float y,float z)=>start+new Vector3(s*x,y,z)*pulse;
                var tip=P(length-.053f*i,lift-.135f*i,-.50f-.07f*i);
                var dye=shield||heal?Verdigris:fire?Vermilion:coins?Gilt:Sumi;
                Sweep(start,P(.22f,.16f,-.09f),P(.32f,.05f-.083f*i,-.27f),tip,
                    (shield?.096f:.060f)*pulse,i==0?Gilt:dye,heal?Celadon:Foil,12);
                if(coins || rhythm)Flake(tip,Radial(1.55f-s*.65f)*(.12f*pulse),.022f*pulse,Gilt);
            }
        }

        void Sunburst(Vector3 foot,float age)
        {
            float u=age/.58f,k=Envelope(age,.11f,.58f);
            var sun=foot+new Vector3(0,.68f,.67f+.78f*u);
            for(int s=-1;s<=1;s+=2)
            for(int i=-3;i<=3;i++)
            {
                Vector3 Ray(float r,float offset)
                {
                    var d=Radial(i*.25f+offset);
                    return sun+new Vector3(d.x*s,d.y,0)*(.43f+.94f*u+r*k);
                }
                float len=i%2==0?.69f:.39f;
                Sweep(Ray(0,0),Ray(.16f,-.04f),Ray(len*.82f,.04f),Ray(len,.16f),
                    .064f*k,i%2==0?Vermilion:Gilt,Foil);
                Flake(Ray(len+.12f,.18f),Radial(1.2f*i+u)*(.13f*k),.02f*k,Gilt);
            }
        }

        void FireWake(Vector3 foot,float age)
        {
            // Wind up the coals; the flame still lands one full beat later.
            if(age<0)
            {
                float charge=Mathf.SmoothStep(0,1,1+age/Trial.Beat);
                for(int s=-1;s<=1;s+=2)
                for(int i=0;i<5;i++)
                {
                    var p=foot+new Vector3(s*(.70f+.08f*i),.014f,i*.32f);
                    Flake(p,new Vector3(s*.069f,.072f+.22f*charge,-.085f),.049f,Vermilion);
                    Flake(p+Vector3.up*(.16f+.23f*charge),new Vector3(-s*.03f,.09f,0),.018f,Gilt);
                }
                return;
            }
            for(int s=-1;s<=1;s+=2)
            for(int i=0;i<6;i++)
            {
                float t=age-.047f*i;
                float k=Envelope(t,.13f,.39f);
                if(k<=0)continue;
                var origin=foot+new Vector3(s*(.62f+.11f*i),0,.40f*i-t);
                float h=k*(i%2==0?.82f:1.15f);
                Vector3 P(float x,float y,float z)=>origin+new Vector3(s*x*k,h*y,z);
                var tip=P(.18f+.13f*Mathf.Sin(t*15+i),1,-.23f);
                Sweep(origin,P(.44f,.21f,-.06f),P(-.11f,.58f,-.16f),tip,.13f*k,Vermilion,Gilt,15);
                Sweep(P(.02f,0,-.08f),P(-.19f,.27f,-.14f),P(.22f,.52f,-.21f),P(-.08f,.68f,-.26f),
                    .062f*k,Gilt,Foil);
                Flake(tip+Vector3.up*.05f,new Vector3(.06f*s,.15f,0)*k,.021f*k,Gilt);
            }
        }

        void LotusWard(Vector3 body,float age)
        {
            float pulse=Envelope(age,.12f,.46f);
            float size=ward?.74f+.20f*pulse:pulse;
            for(int s=-1;s<=1;s+=2)
            {
                var anchor=body+new Vector3(s*(.49f+.23f*pulse),.05f*Mathf.Sin(powerNow*4),.044f);
                Vector3 P(float x,float y,float z=0)=>anchor+new Vector3(s*x,y,z)*size;
                Sweep(P(-.13f,-.49f),P(.20f,-.31f),P(.39f,.31f),P(-.12f,.51f),
                    .091f*size,Verdigris,Gilt,17);
                for(int i=-1;i<2;i++)
                    Sweep(P(-.016f,-.23f,-.02f),P(.013f,-.15f,-.02f),P(.105f*i,.10f,-.03f),
                        P(.16f*i,i==0?.29f:.165f,-.04f),.052f*size,i==0?Gilt:Celadon,Foil);
            }
        }

        void Riposte(Vector3 foot,float age)
        {
            float u=age/.57f,k=Envelope(age,.12f,.57f);
            float r=.36f+2.05f*(1-(1-u)*(1-u));
            Ripples(foot,r,.14f*k,u,Verdigris);
            for(int i=0;i<10;i++)
            {
                var ray=Radial(i*(Mathf.PI/5));
                var p=foot+new Vector3(ray.x*r,0,ray.y*r*.5f);
                var tip=p+new Vector3(ray.x*.34f,k*(i%3==0?.71f:.43f),ray.y*.25f);
                Sweep(p,p+Vector3.up*.21f*k,tip-Vector3.right*.22f*k,tip,.069f*k,Verdigris,Gilt);
            }
        }

        void EchoTrace(Vector3 body,float age)
        {
            float k=Envelope(age,.17f,.56f);
            float size=primed?.77f+.23f*k:k;
            for(int i=0;i<3;i++)
            {
                Vector3 Orbit(float u)
                {
                    var d=Radial(powerNow*4+i*Mathf.PI*2/3+u);
                    return body+new Vector3(d.x*(.52f+.39f*k),-.35f+.12f*d.y,.40f*d.y);
                }
                Sweep(Orbit(0),Orbit(.45f),Orbit(.92f),Orbit(1.29f),.035f*size,Verdigris,Foil);
            }
        }

        void WagerTrail(Vector3 body,float age)
        {
            if(stake>0)
            {
                var p=body+new Vector3(-.62f,-.16f+.035f*Mathf.Sin(powerNow*6),-.1f);
                var top=p+Vector3.up*.21f;
                var bottom=p-Vector3.up*.18f;
                Contour(top,p-Vector3.right*.16f,p-Vector3.right*.15f,bottom,
                    p+Vector3.right*.16f,p+Vector3.right*.15f,Sumi);
                for(int s=-1;s<=1;s+=2)
                {
                    var q=p+Vector3.right*.10f*s;
                    Sweep(top,q,q,bottom,.036f,Gilt,Foil);
                }
                Flake(bottom+new Vector3(0,.062f,-.02f),Vector3.up*.20f,.05f,Vermilion);
            }
            if(age>=.66f)return;
            for(int i=0;i<8;i++)
            {
                float t=(age-i*.034f)/.42f;
                if(t<=0 || t>=1)continue;
                float k=Mathf.Sin(Mathf.PI*t);
                var p=body+new Vector3(gestureSide*(1.80f-1.55f*t),-.56f+1.02f*k,1.44f-1.55f*t);
                var dir=Radial(i*1.29f+t*7f)*(.19f*k);
                Flake(p-dir*.5f,dir,.069f*k,Gilt);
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
                Ripples(foot+Vector3.up*.02f*i,r,.092f*k,-t*2,i==0?Gilt:Vermilion);
                for(int j=0;j<12;j++)
                {
                    var ray=Radial(j*(Mathf.PI/6)-t*2);
                    var p=foot+new Vector3(ray.x*r,0,ray.y*r*.5f);
                    float h=k*(j%3==0?.36f:.14f);
                    Flake(p,new Vector3(ray.x*.16f*k,h,0),.029f*k,j%3==0?Vermilion:Gilt);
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
                Vector3 P(float x,float y)=>p+new Vector3(x*k,y*k,0);
                for(int s=-1;s<=1;s+=2)
                    Sweep(P(0,-.02f),P(.13f*s,.07f),P(.10f*s,.23f),P(0,.21f),.038f*k,Verdigris,Celadon);
                Sweep(P(0,-.26f),P(-.02f,-.17f),P(0,-.06f),P(0,.04f),.055f*k,Verdigris,Gilt);
                Sweep(P(-.17f,.02f),P(-.03f,-.015f),P(.11f,.037f),P(.17f,.02f),.041f*k,Gilt,Foil);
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
                    Vector3 P(float x,float y)=>p+new Vector3(s*x*k,y*k,0);
                    for(int j=-1;j<=1;j+=2)
                        Sweep(P(-.29f,-.05f),P(-.09f,.18f*j),P(.15f,.12f*j),P(.28f,.045f),.041f*k,Gilt,Foil);
                    Disc(p,.086f*k,Sumi,14);
                    Disc(p+Vector3.back*.01f,.047f*k,Gilt,14);
                    Sweep(P(0,-.09f),P(-.11f,-.27f),P(-.23f,-.17f),P(-.16f,-.14f),.025f*k,Sumi,Gilt);
                }
            }
            // Broken rings mark the selected mechanism, never the input lane.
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
                for(int j=0;j<4;j++)
                {
                    float angle=powerNow*2+Mathf.PI*.5f*j;
                    Vector3 Rim(float t)=>pivot+.39f*Radial(angle+t);
                    Sweep(Rim(0),Rim(.35f),Rim(.76f),Rim(1.12f),.070f,
                        target?Vermilion:Verdigris,target?Gilt:Celadon);
                }
                left--;
            }
        }

        void BrokenTeeth(float age)
        {
            float u=age/.51f,k=1-u*u;
            float z=(smashBeat-route.Origin+ContactDelay)*Trial.Speed;
            float y=smashFace==Face.Floor?.41f:smashFace==Face.Ceiling?1.98f:1.28f;
            float x=smashFace==Face.Left?-1f:smashFace==Face.Right?1f:0;
            var origin=new Vector3(x,y,z-.26f);
            // Split from the destroyed socket, clearing the next hit.
            for(int i=0;i<22;i++)
            {
                float s=i%2==0?-1:1;
                float travel=1-(1-u)*(1-u);
                var p=origin+new Vector3(s*(.09f+travel*(.74f+.18f*(i%7))),
                    Mathf.Sin(i*1.71f)*travel+.57f*Mathf.Sin(Mathf.PI*u)-.64f*u*u,
                    -.052f*(i%5)-u*.20f*(i%6));
                var dir=Radial(i*2.5f+u*8f*s);
                float reach=k*(i%3==0?.47f:.244f);
                if(i%3==0)
                    Sweep(p,p+Vector3.up*.32f*k,p+dir*.27f*k,p+dir*reach,.065f*k,Vermilion,Gilt);
                else Flake(p,dir*reach,.041f*k,Gilt);
            }
        }
    }
}
