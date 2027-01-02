using System.Collections.Generic;
using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        static readonly Color RoyalKohl=Hex(0x1c1310), RoyalUmber=Hex(0x493026), RoyalBronze=Hex(0xad5921),
            RoyalLeaf=Hex(0xffbf43), RoyalGlint=Hex(0xffec9d), RoyalJasper=Hex(0xce3420), RoyalFaience=Hex(0x22877b);

        sealed class Regalia
        {
            public Transform Collar, Crown, Left, Right;
            public void Show(int stage)
            {
                Collar.gameObject.SetActive(stage>=1);
                Left.gameObject.SetActive(stage>=2);
                Right.gameObject.SetActive(stage>=2);
                if(Crown)Crown.gameObject.SetActive(stage>=3);
            }
        }

        readonly Dictionary<Divinity,Regalia> ornaments=new Dictionary<Divinity,Regalia>();
        readonly Transform[] cuffs=new Transform[4];
        Regalia equipped;
        Divinity dressedAs;
        int robeStage=-1;
        Transform knot;

        // All meshes are owned by Gallery.Bake, including those parented to the
        // avatar. Switching a gift or replaying a run only toggles existing parts.
        internal void DressAvatar(Divinity god,int gifts,bool onRoad=true)
        {
            if(!knot)
            {
                runner.MarkCloth();
                Sew();
                HairKnot();
                knot=Pin("Bound locks",runner.CrownMount,new Vector3(0,.148f,-.034f));
                for(int i=0;i<4;i+=2)
                {
                    Armlet(i==2);
                    var band=Bake(i==2?"Gilded greave":"Gilded bracer");
                    for(int j=0;j<2;j++)
                    {
                        var cuff=cuffs[i+j]=Item(band.name,band);
                        runner.MountCuff(cuff,j==0,i==2);
                    }
                }
            }
            // Two unlike gifts have no patron yet. Keep the earned garment,
            // using the plain gold mantle until the third gift resolves it.
            int stage=Mathf.Clamp(gifts,0,god==Divinity.None?2:3);
            if(stage!=robeStage || dressedAs!=god)
            {
                equipped?.Show(0);
                equipped=null;
                dressedAs=god;
                robeStage=stage;
                runner.SetRobe(stage>=2);
                for(int i=0;i<cuffs.Length;i++)cuffs[i].gameObject.SetActive(stage>=(i>=2?2:1));
                if(stage>0)
                {
                    if(!ornaments.TryGetValue(god,out equipped))
                    {
                        equipped=FitRegalia(god);
                        ornaments.Add(god,equipped);
                    }
                    equipped.Show(stage);
                }
            }
            // The lobby uses the rig's standing pose and its own swept hair.
            bool runningKnot=onRoad && stage<3;
            if(knot.gameObject.activeSelf!=runningKnot)knot.gameObject.SetActive(runningKnot);
            // Distance freezes with the pose on pause and includes endless laps.
            float phase=(Distance+DistanceOffset+DashTravel)*2*Mathf.PI/GreedLast.GreedLastCorridorRunner.Cycle;
            Flow(phase,stage);
            knot.localRotation=Quaternion.Euler(6*Mathf.Sin(phase*2),9*Mathf.Cos(phase),0);
            if(stage<2)return;
            void Flutter(Transform wing,int sign)
            {
                float lift=Mathf.Sin(2*phase-.6f)+sign*.45f*Mathf.Sin(phase);
                wing.localRotation=Quaternion.Euler(2*lift,sign*3*lift,sign*(4*lift+(stage==3?8:-8)));
                wing.localScale=Vector3.one*(stage==3?1:.67f);
            }
            Flutter(equipped.Left,-1);
            Flutter(equipped.Right,1);
        }

        Transform Pin(string label,Transform bone,Vector3 at=default)
        {
            var part=Item(label,Bake(label));
            part.SetParent(bone,false);
            part.localPosition=at;
            return part;
        }

        Regalia FitRegalia(Divinity god)
        {
            Color jewel=god==Divinity.Khepri?RoyalFaience:god==Divinity.Anubis?RoyalKohl:
                god==Divinity.Horus?RoyalGlint:god==Divinity.Ra?RoyalJasper:RoyalLeaf;
            var suit=new Regalia();
            BroadCollar(jewel);
            suit.Collar=Pin(god+" · collar",runner.CollarMount);
            for(int side=-1;side<=1;side+=2)
            {
                Mantle(god,side);
                var part=Pin(god+" · mantle",runner.CollarMount,new Vector3(side*.118f,-.022f,-.066f));
                if(side<0)suit.Left=part;else suit.Right=part;
            }
            if(god!=Divinity.None)
            {
                Headdress(god,jewel);
                suit.Crown=Pin(god+" · crown",runner.CrownMount);
            }
            return suit;
        }

        // A bent, ridged quill. Both vanes taper away from their common shaft.
        void BentQuill(Vector3 rootPoint,Vector3 end,float radius,float bend,Color bright,Color dark)
        {
            var axis=end-rootPoint;
            var across=new Vector3(-axis.y,axis.x,0).normalized;
            Vector3 mid=rootPoint,lower=mid,upper=mid;
            for(int i=1;i<=6;i++)
            {
                float t=i/6f, arc=4*t*(1-t);
                float width=radius*(i==6?0:Mathf.Sqrt(arc)*(1.22f-.6f*t));
                var point=rootPoint+t*axis+across*(arc*bend);
                var peak=point+Vector3.back*width*.48f;
                var a=point+across*width;
                var b=point-across*width;
                Quad(lower,b,peak,mid,dark);
                Quad(mid,peak,a,upper,bright);
                mid=peak;lower=b;upper=a;
            }
        }

        void HairKnot()
        {
            for(int i=0;i<7;i++)
            {
                var tip=new Vector3(-.24f+i*.05f,.034f+.116f*Mathf.Sin(.46f*i),-.13f-i*.012f);
                BentQuill(Vector3.zero,tip,.021f+.006f*(i%2),i%2==0?-.032f:.019f,
                    i%3==0?RoyalUmber:RoyalKohl,RoyalKohl);
            }
            Disc(Vector3.back*.029f,.033f,RoyalKohl);
            Disc(Vector3.back*.035f,.022f,RoyalJasper);
            Disc(Vector3.back*.038f,.012f,RoyalLeaf);
        }

        // Bracelets use the actual bind direction of each lower limb. The
        // unequal radii follow the widening forearm and the back of the calf.
        void Armlet(bool leg)
        {
            float h=leg?.205f:.136f;
            Vector3 Ring(float u,int i)
            {
                float a=i*Mathf.PI/6;
                float r=leg?Mathf.Lerp(.046f,.078f,u):Mathf.Lerp(.039f,.061f,u);
                return new Vector3(r*Mathf.Cos(a),.014f+h*u,r*Mathf.Sin(a));
            }
            void Stripe(float t,float b,Color paint)
            {
                for(int i=0;i<12;i++)
                    Quad(Ring(t,i),Ring(t,i+1),Ring(b,i+1),Ring(b,i),
                        i%6==2?Color.Lerp(paint,RoyalGlint,.35f):i%6>=4?Color.Lerp(paint,RoyalKohl,.35f):paint);
            }
            Stripe(0,.075f,RoyalKohl);
            Stripe(.075f,.17f,RoyalGlint);
            Stripe(.17f,.64f,leg?RoyalUmber:RoyalLeaf);
            Stripe(.64f,.75f,RoyalKohl);
            Stripe(.75f,.93f,RoyalLeaf);
            Stripe(.93f,1,RoyalKohl);
        }

        void BroadCollar(Color jewel)
        {
            // A flared pectoral with a raised gold edge and articulated tabs.
            Vector3 Rim(float a,float t)
            {
                float s=Mathf.Sin(a),c=Mathf.Cos(a);
                return new Vector3(s*(.092f+.157f*t),.032f-t*(.066f+.117f*c*c),
                    -c*(.089f+.094f*t)+.016f*s*s);
            }
            const int count=28;
            for(int i=0;i<count;i++)
            {
                float a=(i-.5f)*2*Mathf.PI/count,b=(i+.5f)*2*Mathf.PI/count;
                void Inlay(float t,float u,Color pigment)
                    =>Quad(Rim(a,t),Rim(a,u),Rim(b,u),Rim(b,t),pigment);
                Inlay(0,.18f,RoyalKohl);
                Inlay(.18f,.33f,RoyalLeaf);
                Inlay(.33f,.47f,RoyalBronze);
                Inlay(.47f,.55f,RoyalKohl);
                var start=Rim((a+b)*.5f,.55f);
                var end=Rim((a+b)*.5f,1.08f-.07f*(i%2));
                var center=Vector3.Lerp(start,end,.63f)+Vector3.up*.008f;
                Quad(Rim(a,.55f),Rim(b,.55f),Rim(b,.9f),Rim(a,.9f),RoyalKohl);
                Tri(Rim(a+.014f,.55f),center,end,RoyalBronze);
                Tri(Rim(b-.014f,.55f),end,center,RoyalGlint);
                Tri(Rim(a+.014f,.55f),Rim(b-.014f,.55f),center,RoyalLeaf);
            }
            var boss=new Vector3(0,-.071f,-.173f);
            Disc(boss,.061f,RoyalKohl);
            Disc(boss+Vector3.back*.005f,.054f,RoyalLeaf);
            Disc(boss+Vector3.back*.009f,.041f,RoyalBronze);
            Disc(boss+Vector3.back*.012f,.032f,jewel);
            Disc(boss+new Vector3(-.009f,.012f,-.017f),.009f,RoyalGlint);
        }

        void Mantle(Divinity god,int side)
        {
            bool hawk=god==Divinity.Horus, jackal=god==Divinity.Anubis;
            bool beetle=god==Divinity.Khepri;
            Vector3 At(float x,float y,float z)=>new Vector3(side*x,y,z);
            for(int row=0;row<2;row++)
            {
                for(int i=0;i<8;i++)
                {
                    float f=i/7f;
                    float span=hawk?.485f:jackal?.235f:beetle?.354f:god==Divinity.None?.337f:.395f;
                    float x=Mathf.Lerp(span,.004f,f);
                    float y=hawk?.092f-.333f*f:jackal?-.065f-.32f*f:
                        beetle?.003f-.21f*f:god==Divinity.None?.012f-.301f*f:.135f-.443f*f;
                    float length=(row==0?1:.67f)*(1-.082f*(i%2));
                    var start=At(.032f-.063f*f,-.026f*f,-.062f*f-.023f*row);
                    var tip=At(length*x,length*y,-.105f-.092f*f-.04f*row);
                    var enamel=beetle?RoyalFaience:god==Divinity.Ra?RoyalJasper:RoyalUmber;
                    BentQuill(start,tip,row==0?.053f:.041f,side*(hawk?.05f:.026f),
                        row==0?(i%3==0?enamel:RoyalKohl):i%2==0?RoyalLeaf:enamel,row==0?RoyalKohl:RoyalBronze);
                }
            }
        }

        void Headdress(Divinity god,Color jewel)
        {
            // Circlet sits over the hair, with the insignia facing down the road
            // on the brow and a second seal over the knot facing the player.
            Vector3 Band(int i,float h)
            {
                float a=i*Mathf.PI/10;
                return new Vector3(.108f*Mathf.Sin(a),h+.015f*Mathf.Cos(a),.034f-.137f*Mathf.Cos(a));
            }
            for(int i=0;i<20;i++)
            {
                void Row(float a,float b,Color c)=>Quad(Band(i,a),Band(i+1,a),Band(i+1,b),Band(i,b),c);
                Row(.009f,.025f,RoyalKohl);Row(.025f,.048f,RoyalLeaf);
                Row(.048f,.072f,RoyalKohl);Row(.072f,.085f,RoyalGlint);
            }
            Disc(new Vector3(0,.067f,.173f),.045f,RoyalLeaf);
            Disc(new Vector3(0,.067f,.178f),.031f,jewel);
            for(int d=-1;d<=1;d+=2)
            {
                Vector3 P(float x,float y,float z)=>new Vector3(x*d,y,z);
                var temple=P(.087f,.065f,-.036f);
                if(god==Divinity.Anubis)
                {
                    var inner=P(.019f,.108f,-.041f);
                    var outer=P(.138f,.162f,-.046f);
                    var tip=P(.148f,.409f,.023f);
                    var ridge=P(.084f,.185f,-.11f);
                    Tri(inner,tip,ridge,RoyalKohl);Tri(ridge,tip,outer,RoyalUmber);
                    Tri(outer,temple,ridge,RoyalKohl);Tri(temple,inner,ridge,RoyalKohl);
                    Tri(P(.052f,.147f,-.095f),P(.132f,.36f,-.006f),ridge,RoyalLeaf);
                    BentQuill(temple,P(.176f,-.197f,-.112f),.057f,.021f*d,RoyalKohl,RoyalUmber);
                }
                else if(god==Divinity.Khepri)
                {
                    var fork=P(.161f,.243f,-.055f);
                    BentQuill(temple,fork,.043f,-d*.029f,RoyalLeaf,RoyalBronze);
                    BentQuill(fork,P(.053f,.313f,-.028f),.029f,-d*.022f,RoyalGlint,RoyalLeaf);
                    BentQuill(P(.012f,.211f,-.128f),P(.011f,.019f,-.166f),.052f,.048f*d,RoyalFaience,RoyalKohl);
                }
                else if(god==Divinity.Horus)
                {
                    for(int i=0;i<4;i++)
                    {
                        var end=P(.29f-.027f*i,.243f-.076f*i,-.113f);
                        BentQuill(temple,end,.045f,-d*.03f,i==0?RoyalLeaf:RoyalKohl,i==0?RoyalBronze:RoyalUmber);
                    }
                    BentQuill(P(.004f,.032f,-.127f),P(.208f,.122f,-.132f),.025f,.017f*d,RoyalGlint,RoyalLeaf);
                }
                else
                {
                    BentQuill(temple,P(.142f,.208f,-.042f),.041f,-d*.028f,RoyalLeaf,RoyalBronze);
                }
            }
            if(god==Divinity.Ra)
            {
                var sun=new Vector3(0,.256f,-.041f);
                for(int i=-5;i<=5;i++)
                {
                    float a=i*Mathf.PI/9;
                    BentQuill(sun,sun+new Vector3(Mathf.Sin(a),Mathf.Cos(a),0)*(i%2==0?.192f:.158f),
                        .014f,0,RoyalGlint,RoyalBronze);
                }
                Disc(sun+Vector3.back*.02f,.13f,RoyalKohl,32);
                Disc(sun+Vector3.back*.023f,.12f,RoyalLeaf,32);
                Disc(sun+Vector3.back*.026f,.099f,RoyalJasper,32);
                Disc(sun+Vector3.back*.029f,.034f,RoyalGlint);
            }
            var seal=new Vector3(0,god==Divinity.Khepri?.23f:.06f,-.141f);
            Disc(seal,.04f,RoyalKohl);
            Disc(seal+Vector3.back*.004f,.032f,RoyalLeaf);
            Disc(seal+Vector3.back*.009f,.020f,god==Divinity.Khepri?RoyalJasper:jewel);
        }
    }
}
