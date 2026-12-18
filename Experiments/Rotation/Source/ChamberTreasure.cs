using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        float burstAt,burstLane;
        bool largeBurst;
        int burstKind;

        void ResetTreasure()
        {
            burstAt=-5;
            hall.HideTreasure();
        }

        void TreasureBurst(int kind,bool large)
        {
            burstKind=kind;
            burstAt=clock;
            burstLane=lane;
            largeBurst=large;
        }

        void DrawTreasure(float mark)
        {
            if(!Heist)return;
            hall.Treasure(clock,mark,clock-burstAt,burstLane,lane,burstKind,largeBurst);
        }
    }

    internal sealed partial class Gallery
    {
        Transform[] coins;
        Transform exitArch, offerings;

        Mesh Coin()
        {
            Disc(Vector3.zero,.105f,Ink,12);
            Disc(Vector3.back*.005f,.093f,Gold,12);
            Disc(Vector3.back*.010f,.063f,Hex(0xd76824),12);
            Diamond(Vector3.back*.015f,.037f,.064f,Light);
            return Bake("Sun coin");
        }

        Mesh Offerings()
        {
            // The three lane markers keep the same silhouettes even at oblique angles.
            // Shield deposits; one pair of coins or a hoard makes the stakes visible.
            for(int column=0;column<3;column++)
            {
                int count=column==0?1:column==1?2:5;
                for(int k=0;k<count;k++)
                {
                    var p=new Vector3((column-1)*LaneWidth+(k-(count-1)*.5f)*.187f,
                        .48f+.095f*Mathf.Sin((k+1)*Mathf.PI/(count+1)),0);
                    if(column==0)
                    {
                        Diamond(p,.17f,.17f,Ink);
                        Diamond(p+Vector3.back*.008f,.115f,.115f,Routes[0]);
                        Diamond(p+Vector3.back*.015f,.06f,.06f,Light);
                        continue;
                    }
                    Disc(p,.092f,Ink,12);
                    Disc(p+Vector3.back*.009f,.078f,Gold,12);
                    Diamond(p+Vector3.back*.017f,.033f,.057f,Light);
                }
            }
            return Bake("Bank or take");
        }

        Mesh Exit()
        {
            // An open threshold. No wall or flash to hide the final dodge.
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*2.48f;
                Block(x,2.2f,0,1.00f,4.4f,1.12f,Ink);
                Block(x,.36f,0,1.32f,.72f,1.24f,Plum);
                Block(x,.77f,0,1.26f,.084f,1.3f,Gold);
                Block(x,4.39f,0,1.26f,.18f,1.3f,Gold);
                Block(x-side*.41f,2.55f,-.59f,.062f,3.51f,.04f,Light);
                for(int k=0;k<4;k++)
                {
                    var p=new Vector3(x,1.32f+.75f*k,-.6f);
                    Diamond(p,.243f,.34f,Routes[0]);
                    Diamond(p+Vector3.back*.01f,.16f,.24f,Ink);
                    Diamond(p+Vector3.back*.02f,.09f,.14f,Gold);
                }
                for(int j=0;j<5;j++)
                {
                    float dx=2.15f-j*.27f;
                    var a=new Vector3(.38f*side,3.85f-j*.10f,-.68f);
                    var b=new Vector3(dx*side,4.26f-j*.19f,-.68f);
                    var down=Vector3.down*.135f;
                    Quad(a,b,b+down,a+down*.45f,j%2==0?Gold:Routes[0]);
                }
            }
            Block(0,4.07f,0,4.35f,.77f,.95f,Ink);
            var disk=new Vector3(0,3.77f,-.7f);
            Disc(disk,.64f,Ink,36);
            Disc(disk+Vector3.back*.015f,.57f,Gold,36);
            Disc(disk+Vector3.back*.03f,.48f,Ink,36);
            Diamond(disk+Vector3.back*.05f,.27f,.40f,Routes[0]);
            Diamond(disk+Vector3.back*.06f,.155f,.28f,Light);
            for(int i=0;i<3;i++)
                Block(0,.026f,-.28f*i,3.8f,.028f,.105f,i==0?Gold:Routes[0]);
            return Bake("Gate of dawn");
        }

        public void HideTreasure()
        {
            if(coins==null)return;
            foreach(var coin in coins)coin.gameObject.SetActive(false);
            exitArch.gameObject.SetActive(false);
            offerings.gameObject.SetActive(false);
        }

        public void Treasure(float now,float crossing,float age,float origin,float lane,int kind,bool large)
        {
            if(coins==null)
            {
                coins=new Transform[8];
                Mesh one=Coin();
                for(int i=0;i<coins.Length;i++)coins[i]=Item("Stolen gold",one);
                offerings=Item("Offerings",Offerings());
                exitArch=Item("Horizon",Exit());
                exitArch.localPosition=Vector3.forward*(Trial.Duration*Trial.Speed);
            }
            bool leaving=now>=Trial.Duration-10;
            if(leaving!=exitArch.gameObject.activeSelf)exitArch.gameObject.SetActive(leaving);
            if(leaving)exitArch.localScale=Vector3.one*Mathf.SmoothStep(0,1,(now-Trial.Duration+10)/1.5f);
            bool atFork=crossing>=0;
            if(atFork!=offerings.gameObject.activeSelf)offerings.gameObject.SetActive(atFork);
            if(atFork)
            {
                offerings.localPosition=new Vector3(0,.048f*Mathf.Sin(now*5),crossing*Trial.Speed-.08f);
                offerings.localScale=fork.localScale;
            }

            int count=large?coins.Length:4;
            for(int i=0;i<coins.Length;i++)
            {
                float t=(age-.018f*i)/(large?.66f:.46f);
                var coin=coins[i];
                bool show=i<count && t>=0 && t<1;
                if(coin.gameObject.activeSelf!=show)coin.gameObject.SetActive(show);
                if(!show)continue;
                float arc=Mathf.Sin(t*Mathf.PI);
                float side=i%2==0?1:-1;
                float spread=.48f+.10f*(i/2);
                float x=Mathf.Lerp(origin,lane,t)*LaneWidth+side*spread*(kind==0?t:1-t+arc*.45f);
                float y=.74f+arc*(.45f+.085f*(i/2))+(kind==0?t*.98f:0);
                coin.localPosition=new Vector3(x,y,Distance+.28f-.48f*arc);
                coin.localRotation=Quaternion.Euler(0,Mathf.Sin(t*7+i)*58,side*56*t);
                coin.localScale=Vector3.one*arc;
            }
        }
    }
}
