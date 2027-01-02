using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        static readonly Color Etching=Hex(0x211612), Bronze=Hex(0x98552c),
            Brass=Hex(0xeaa351), Tarnish=Hex(0x553120), Glint=Hex(0xffdf98);

        // The jamb is stationary. Its brass face is on the inside wall, so the
        // recess, rivets and raised lip are visible from down the corridor.
        Mesh WallBearing(Face face)
        {
            float x=Hub(face);
            Block(0,-R-.31f,0,2*R,.62f,1.12f,Ink);
            Block(x,-R+.024f,0,1.39f,.06f,1.07f,Etching);
            Block(x,-R+.051f,0,1.33f,.055f,1.01f,Bronze);
            Block(x,-R+.082f,0,1.26f,.016f,.96f,Brass);
            Block(x,-R+.093f,0,.98f,.018f,.72f,Tarnish);
            Block(x,-R+.107f,0,.90f,.016f,.65f,Etching);
            for(int s=-1;s<=1;s+=2)
            {
                Block(x+s*.64f,-R+.084f,0,.017f,.021f,.98f,Glint);
                Block(x+s*.46f,-R+.112f,0,.026f,.025f,.69f,Hot);
                Block(x+s*.64f,-R-.30f,-.57f,.016f,.59f,.017f,Bronze);
                for(int j=-1;j<=1;j++)
                {
                    var p=new Vector3(x+s*.559f,-R+.094f,j*.408f);
                    var h=Vector3.right*.046f;
                    var v=Vector3.forward*.047f;
                    var head=p+Vector3.up*.032f;
                    Tri(p-h,p-v,head,Glint);
                    Tri(p+h,p-v,head,Bronze);
                    Tri(p+h,p+v,head,Tarnish);
                    Tri(p-h,p+v,head,Etching);
                }
            }
            return Bake("Recessed bronze bearing");
        }

        // A turned spindle. Keep the reflected strip above the axis on both
        // walls, including the rolled edges of the two retaining collars.
        void Spindle(Face face,float from,float to,float radius,Color metal)
        {
            float sign=face==Face.Left?-1:1;
            Vector3 Rim(int i,float y,float r)
            {
                float a=i*Mathf.PI/10;
                return new Vector3(Hub(face)+sign*r*Mathf.Cos(a),y,-r*Mathf.Sin(a));
            }
            float bevel=(to-from)*.19f;
            float lip=Mathf.Min(.097f,radius*.72f);
            for(int n=0;n<20;n++)
            {
                var a=Rim(n,from+bevel,radius);
                var b=Rim(n+1,from+bevel,radius);
                var c=Rim(n+1,to-bevel,radius);
                var d=Rim(n,to-bevel,radius);
                Color tint=n==2?Glint:n==3?Brass:n==7?Bronze:
                    n==0 || n>=8?Etching:Color.Lerp(metal,Etching,n*.075f);
                Quad(Rim(n,from,lip),Rim(n+1,from,lip),b,a,Etching);
                Quad(a,b,c,d,tint);
                Quad(d,c,Rim(n+1,to,lip),Rim(n,to,lip),n<5?Brass:Tarnish);
            }
        }

        // Each pair describes the back and cutting edge of one cross section.
        // Travel is in fractions of the stroke, height in metres. The heel
        // curls back towards the haft. The outer curve touches the contact
        // plane at 1 before bending back to the upturned point.
        static readonly Vector4[] Sickle =
        {
            new Vector4(.265f,.107f,.265f,-.106f),
            new Vector4(.418f,.108f,.379f,-.106f),
            new Vector4(.497f,.109f,.414f,-.114f),
            new Vector4(.550f,.109f,.436f,-.132f),
            new Vector4(.582f,.109f,.450f,-.158f),
            new Vector4(.593f,.082f,.456f,-.187f),
            new Vector4(.609f,.059f,.457f,-.214f),
            new Vector4(.630f,.041f,.453f,-.241f),
            new Vector4(.656f,.030f,.441f,-.269f),
            new Vector4(.687f,.024f,.512f,-.286f),
            new Vector4(.725f,.024f,.589f,-.294f),
            new Vector4(.762f,.029f,.661f,-.294f),
            new Vector4(.799f,.040f,.735f,-.281f),
            new Vector4(.836f,.058f,.802f,-.255f),
            new Vector4(.867f,.080f,.858f,-.218f),
            new Vector4(.895f,.106f,.907f,-.167f),
            new Vector4(.918f,.133f,.947f,-.105f),
            new Vector4(.938f,.163f,.975f,-.035f),
            new Vector4(.952f,.194f,.991f, .033f),
            new Vector4(.962f,.224f,.999f, .105f),
            new Vector4(.969f,.252f,1.00f, .162f),
            new Vector4(.972f,.282f,.996f, .221f),
            new Vector4(.973f,.310f,.988f, .276f),
            new Vector4(.971f,.343f,.971f, .343f)
        };

        Mesh Khopesh(Face face)
        {
            float sign=face==Face.Left?-1:1;
            Vector3 Point(float along,float height,float depth)=>
                new Vector3(Hub(face)+sign*height,along,depth);
            Spindle(face,0,.30f,.102f,Bronze);
            Spindle(face,.047f,.102f,.182f,Brass);
            Spindle(face,.216f,.248f,.143f,Brass);
            Spindle(face,.248f,.289f,.159f,Brass);

            // A dark keyline around the entire blade, a hairline of light on
            // the spine and a much broader, honed bevel on the cutting side.
            Vector3 AtSection(int i,float across,float z=-.108f)
            {
                var v=Sickle[i];
                return Point(Mathf.Lerp(v.x,v.z,across),Mathf.Lerp(v.y,v.w,across),z);
            }
            var back=Vector3.forward*.163f;
            for(int i=1;i<Sickle.Length;i++)
            {
                var a=AtSection(i-1,0);
                var b=AtSection(i,0);
                var c=AtSection(i,1);
                var d=AtSection(i-1,1);
                Quad(a,b,b+back,a+back,i<5?Brass:Tarnish);
                Quad(d,c,c+back,d+back,Etching);
                void Strip(float u,float v,Color color,Color? lower=null)
                {
                    if(i==Sickle.Length-1)
                        Tri(AtSection(i-1,u),b,AtSection(i-1,v),color);
                    else
                        Quad(AtSection(i-1,u),AtSection(i,u),AtSection(i,v),AtSection(i-1,v),color);
                    if(lower.HasValue)
                    {
                        colors[colors.Count-1]=lower.Value;
                        if(i<Sickle.Length-1)colors[colors.Count-2]=lower.Value;
                    }
                }
                Strip(0,.069f,Etching);
                Strip(.069f,.13f,i<5 || i>13?Glint:Brass);
                Strip(.13f,.71f,Tarnish,Bronze);
                Strip(.71f,.87f,i<8?Bronze:Brass);
                Strip(.87f,.944f,i<9?Brass:Glint);
                Strip(.944f,1,Etching);
                if(i<3 || i>19)continue;
                // Shallow chase and interrupted glints follow the hooked edge.
                Tri(AtSection(i-1,.61f,-.111f),AtSection(i,.63f,-.111f),
                    AtSection(i-1,.65f,-.111f),i%4==0?Brass:Etching);
                Tri(AtSection(i-1,.82f,-.112f),AtSection(i,.93f,-.112f),
                    AtSection(i-1,.90f,-.112f),i%3==0?Light:Bronze);
            }
            // Sun disc between two narrow, incised feathers on the shoulder.
            for(int s=-1;s<=1;s+=2)
            {
                Tri(Point(.387f,.047f*s,-.113f),Point(.481f,.002f,-.113f),
                    Point(.394f,.021f*s,-.113f),Brass);
            }
            Disc(Point(.368f,0,-.114f),.067f,Etching);
            Disc(Point(.368f,0,-.118f),.053f,Brass);
            Disc(Point(.368f,0,-.122f),.034f,Ember);
            Disc(Point(.361f,.013f,-.126f),.012f,Glint,8);
            return Bake("Bronze khopesh");
        }

        Mesh BronzeTeeth(Face face)
        {
            bool floor=face==Face.Floor;
            float width=floor?3.12f:2.44f;
            int count=floor?7:5;
            float span=width/count;
            Block(0,.22f,0,width,.44f,.36f,Etching);
            Block(0,.32f,-.183f,width,.13f,.018f,Ember);
            Block(0,.38f,-.193f,width,.025f,.016f,Brass);
            for(int i=0;i<count;i++)
            {
                float x=(i-count/2)*span;
                var apex=new Vector3(x,1,-.14f);
                var heel=new Vector3(x,.40f,-.211f);
                var keel=new Vector3(x,.55f,-.253f);
                for(int s=-1;s<=1;s+=2)
                {
                    var corner=new Vector3(x+s*span*.46f,.40f,-.196f);
                    var bevel=Vector3.Lerp(corner,keel,.23f);
                    Tri(corner,heel,keel,s<0?Tarnish:Bronze);
                    Tri(corner,keel,apex,Etching);
                    Tri(Vector3.Lerp(corner,bevel,.34f)+Vector3.back*.003f,
                        keel+Vector3.back*.003f,apex,s<0?Bronze:Brass);
                    Tri(bevel+Vector3.back*.006f,keel+Vector3.back*.006f,apex,s<0?Tarnish:Glint);
                    Tri(corner,apex,corner+Vector3.forward*.31f,Etching);
                }
                Diamond(new Vector3(x,.32f,-.212f),.046f,.059f,Glint);
            }
            return Bake("Bronze teeth");
        }
    }
}
