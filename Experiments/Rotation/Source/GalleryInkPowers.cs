using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        static readonly Color Sumi=Hex(0x211514),Vermilion=Hex(0xb82719),Gilt=Hex(0xffb536),
            Foil=Hex(0xffeda8),Verdigris=Hex(0x20766d),Celadon=Hex(0x8ed4b0),Rust=Hex(0x72251a);

        static Vector3 InkPath(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t)
        {
            float u=1-t;
            return u*u*u*a+3*t*u*u*b+3*t*t*u*c+t*t*t*d;
        }

        // Pressure, the split tip and the dry bristles follow the curve, not the
        // frame count. Trim either end on the original path as a stroke is drawn.
        void Sweep(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float width,Color pigment,Color inlay,
                   int steps=9,float begin=0,float end=1)
        {
            if(width<.001f || end<=begin)return;
            Vector3 last=default,rim=default;
            for(int i=0;i<=steps;i++)
            {
                float f=i/(float)steps,t=Mathf.Lerp(begin,end,f),u=1-t;
                var point=InkPath(a,b,c,d,t);
                var tangent=(b-a)*(u*u)+(c-b)*(2*u*t)+(d-c)*(t*t);
                var normal=new Vector3(-tangent.y,tangent.x,0).normalized;
                float pressure=4*f*(1-f)*(1.34f-.76f*f);
                var edge=normal*(width*pressure*(.94f+.012f*((7*i)%11)));
                if(i>0)
                {
                    Quad(last-rim,point-edge,point+edge,last+rim,Sumi);
                    var lift=Vector3.back*.006f;
                    Quad(last+lift-rim*.70f,point+lift-edge*.70f,point+lift+edge*.53f,last+lift+rim*.53f,pigment);
                    if(i<steps-1)
                    {
                        lift*=2;
                        Quad(last+lift+rim*.17f,point+lift+edge*.17f,point+lift+edge*.39f,last+lift+rim*.39f,inlay);
                    }
                    if(steps>10)
                    {
                        if(i%7!=4)Quad(last-rim*1.13f,point-edge*1.13f,point-edge*1.20f,last-rim*1.20f,Sumi);
                        if(i%5!=0)Quad(last+rim*1.06f,point+edge*1.06f,point+edge*1.16f,last+rim*1.16f,pigment);
                    }
                }
                last=point;rim=edge;
            }
        }

        // A curved flake with one gilt face, shared by sparks and flying leaf.
        void Flake(Vector3 p,Vector3 axis,float width,Color dye)
        {
            var n=new Vector3(-axis.y,axis.x,0).normalized*width;
            var joint=p+.37f*axis;
            Quad(p,joint+n*1.14f,p+axis,joint-n*.60f,Rust);
            var lift=Vector3.back*.005f;
            Tri(p+lift,joint+lift+n*.81f,p+lift+axis,dye);
            Tri(p+lift,p+lift+axis,joint+lift-n*.41f,Foil);
        }

        void Invocation(Vector3 floor,Vector3 body,float age,Divinity patron,int giftStage,float side)
        {
            float t=age/.65f;
            float grow=Mathf.SmoothStep(0,1,t/.29f);
            float fade=Mathf.SmoothStep(0,1,(1-t)/.40f);
            float weight=(.46f+.18f*giftStage)*grow*fade;
            if(weight<.003f)return;
            float begin=Mathf.SmoothStep(0,1,(t-.40f)/.60f);
            float end=Mathf.SmoothStep(0,1,t/.37f);
            Color dye=patron==Divinity.Khepri?Verdigris:patron==Divinity.Anubis?Rust:Vermilion;
            // The low cut curls up opposite the apparition. Leave the actual
            // trap, centre of the back and the next take-off line in view.
            Vector3 Cut(float x,float y,float z)=>floor+new Vector3(-side*x,y,z);
            var a=Cut(.08f,.01f,-.12f);
            var b=Cut(.91f,.12f,-.61f);
            var c=Cut(1.17f,.55f,-.33f);
            var d=Cut(.57f+.34f*t,.97f+.37f*t,.23f);
            Sweep(a,b,c,d,.106f*weight,dye,Sumi,24,begin,end);
            Sweep(Cut(.22f,.016f,-.17f),Cut(.74f,.11f,-.71f),Cut(1.25f,.68f,-.31f),d,
                .031f*weight,dye,Gilt,17,begin,end);
            for(int i=0;i<3+giftStage*2;i++)
            {
                float v=(i*13%17)/17f;
                var p=InkPath(a,b,c,d,.26f+.65f*v)+new Vector3(side*((i%3)-1)*(.09f+t*.45f),
                    .46f*t+.08f*Mathf.Sin(7*i)-.53f*t*t,-.12f);
                Flake(p,Radial(i*3.9f+t*3)*((.047f+.095f*v)*weight),.020f*weight,i%3==0?Vermilion:Gilt);
            }

            // A first gift traces its crest. The second opens the portrait
            // and a complete set adds a broad calligraphic mane and gold leaf.
            var hub=new Vector3(body.x+side*(.46f+.32f*grow+.19f*t),
                Mathf.Clamp(body.y+.44f,1.13f,1.71f)+.19f*grow+.10f*t,body.z-.16f);
            float size=weight*(.92f+.16f*t);
            Vector3 P(float x,float y,float z=0)=>hub+new Vector3(side*x*size,y*size,z);
            int locks=giftStage+1;
            for(int i=0;i<locks;i++)
            {
                float r=i*.078f;
                Sweep(P(-.66f+.089f*i,-.19f-r),P(-.42f,-.02f-r+.11f*grow),
                    P(-.26f,.28f-r),P(.09f,.10f-r),(.068f-.007f*i)*size,
                    i%2==0?Sumi:dye,i==1?Gilt:dye,13);
            }
            if(giftStage==1)return;
            switch(patron)
            {
                case Divinity.Horus: FalconPortrait(hub,side,size);break;
                case Divinity.Anubis: JackalPortrait(hub,side,size);break;
                case Divinity.Khepri: ScarabPortrait(hub,side,size,grow);break;
                case Divinity.Ra: SolarPortrait(hub,size,t);break;
            }
        }

        // Two cubic contours meet at the beak or muzzle. The fill stays
        // continuous through the hook, where a single brush normal would turn.
        void Contour(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 e,Vector3 f,Color dye)
        {
            var top=a;var low=a;
            for(int i=1;i<=14;i++)
            {
                float t=i/14f;
                var p=InkPath(a,b,c,d,t);
                var q=InkPath(a,e,f,d,t);
                Quad(top,p,q,low,dye);
                top=p;low=q;
            }
        }

        void FalconPortrait(Vector3 hub,float side,float size)
        {
            Vector3 P(float x,float y,float z=0)=>hub+new Vector3(side*x*size,y*size,-.03f-z);
            // Nape, hooked bill, gold brow sweeping back across the eye.
            Sweep(P(-.27f,-.57f),P(-.06f,-.39f),P(-.07f,.13f),P(.25f,.09f),.122f*size,
                Vermilion,Sumi,17);
            Contour(P(-.54f,-.23f,.02f),P(-.30f,.28f,.02f),P(.33f,.35f,.02f),P(.35f,-.09f,.02f),
                P(-.10f,-.16f,.02f),P(.18f,.11f,.02f),Sumi);
            Contour(P(.08f,-.14f,.04f),P(.19f,.20f,.04f),P(.33f,.12f,.04f),P(.34f,-.066f,.04f),
                P(.26f,.025f,.04f),P(.27f,.016f,.04f),Gilt);
            Sweep(P(-.44f,-.14f,.04f),P(-.22f,.077f,.04f),P(.034f,.19f,.04f),P(.245f,.09f,.04f),
                .036f*size,Gilt,Foil,13);
            Disc(P(.105f,.065f,.06f),.062f*size,Gilt,16);
            Disc(P(.11f,.078f,.07f),.045f*size,Sumi,16);
            Disc(P(.128f,.089f,.08f),.013f*size,Foil,9);
            Sweep(P(.023f,.067f,.07f),P(.061f,-.015f,.07f),P(.008f,-.045f,.07f),P(-.21f,-.27f,.07f),
                .038f*size,Gilt,Foil);
        }

        void JackalPortrait(Vector3 hub,float side,float size)
        {
            Vector3 P(float x,float y,float z=0)=>hub+new Vector3(side*x*size,y*size,-.03f-z);
            Sweep(P(-.35f,-.48f),P(-.16f,-.33f),P(-.15f,.04f),P(.09f,.13f),.14f*size,Sumi,Gilt,14);
            for(int i=0;i<2;i++)
            {
                float x=-.15f+.17f*i;
                Sweep(P(x-.02f,-.04f,.02f),P(x+.03f,.20f,.02f),P(x-.06f,.32f,.02f),
                    P(x-.095f,.51f+.06f*i,.02f),.067f*size,Sumi,i==0?Vermilion:Gilt,12);
            }
            Contour(P(-.23f,-.18f,.05f),P(-.16f,.35f,.05f),P(.065f,.14f,.05f),P(.21f,.027f,.05f),
                P(-.08f,-.20f,.05f),P(.16f,-.17f,.05f),Sumi);
            Contour(P(-.07f,.093f,.07f),P(.19f,.007f,.07f),P(.35f,.022f,.07f),P(.49f,.035f,.07f),
                P(.047f,-.18f,.07f),P(.39f,-.18f,.07f),Sumi);
            Disc(P(.453f,.004f,.08f),.043f*size,Sumi,11);
            Sweep(P(-.05f,.112f,.09f),P(.009f,.056f,.09f),P(.05f,.027f,.09f),P(.114f,.074f,.09f),
                .033f*size,Gilt,Foil);
            Sweep(P(-.092f,-.011f,.10f),P(.015f,-.093f,.10f),P(.27f,-.11f,.10f),P(.42f,-.04f,.10f),
                .019f*size,Gilt,Foil);
            for(int i=0;i<2;i++)
                Sweep(P(-.29f,-.08f-i*.066f,.10f),P(-.19f,-.20f-i*.066f,.10f),
                    P(-.09f,-.235f-i*.066f,.10f),P(.04f,-.23f-i*.066f,.10f),.025f*size,Gilt,Foil);
        }

        void ScarabPortrait(Vector3 hub,float side,float size,float open)
        {
            Vector3 P(float x,float y,float z=0)=>hub+new Vector3(side*x*size,y*size,-.03f-z);
            Disc(P(0,.24f),.145f*size,Sumi);
            Disc(P(0,.24f,.01f),.126f*size,Gilt);
            Disc(P(0,.24f,.02f),.096f*size,Vermilion);
            for(int s=-1;s<=1;s+=2)
            {
                for(int i=0;i<4;i++)
                    Sweep(P(s*.09f,-.12f,.03f),P(s*.25f,-.06f,.03f),P(s*.45f,.04f-.10f*i,.03f),
                        P(s*(.57f-.045f*i),.26f*open-.144f*i,.03f),.048f*size,i%2==0?Gilt:Verdigris,Foil);
                Sweep(P(0,.09f,.05f),P(s*.23f,.13f,.05f),P(s*.23f,-.26f,.05f),
                    P(0,-.33f,.05f),.094f*size,Verdigris,Gilt,12);
                Sweep(P(0,.043f,.08f),P(s*.26f,.09f,.08f),P(s*.26f,.26f,.08f),
                    P(s*.14f,.35f,.08f),.027f*size,Gilt,Foil);
            }
            Disc(P(0,.03f,.09f),.084f*size,Sumi,16);
            Sweep(P(0,.08f,.10f),P(.014f,-.05f,.10f),P(.01f,-.25f,.10f),P(0,-.34f,.10f),.034f*size,Gilt,Foil);
        }

        void SolarPortrait(Vector3 hub,float size,float t)
        {
            for(int i=0;i<13;i++)
            {
                float a=i*2*Mathf.PI/13+t*.87f;
                Vector3 Ray(float r,float offset)=>hub+Radial(a+offset)*(size*r)+Vector3.back*.035f;
                Sweep(Ray(.19f,0),Ray(.32f,0),Ray(.36f,.15f),Ray(i%2==0?.50f:.41f,.27f),
                    .044f*size,i%2==0?Vermilion:Gilt,Foil,7);
            }
            Disc(hub+Vector3.back*.06f,.279f*size,Sumi,32);
            Disc(hub+Vector3.back*.07f,.252f*size,Gilt,32);
            Disc(hub+Vector3.back*.08f,.226f*size,Vermilion,32);
            Disc(hub+Vector3.back*.09f,.084f*size,Gilt,18);
            Disc(hub+Vector3.back*.10f,.055f*size,Foil,16);
        }
    }
}
