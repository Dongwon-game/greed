using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        Transform[] tokens;
        void PrepareArts()
        {
            // A split turquoise shield that stays with the runner. The centre
            // remains open so that the next floor warning is always visible.
            var a=Hex(0x62ffe1);
            Quad(new Vector3(-.11f,.24f,0),new Vector3(.19f,.14f,0),
                new Vector3(.11f,-.18f,0),new Vector3(-.04f,-.30f,0),Ink);
            Tri(new Vector3(-.09f,.21f,-.01f),new Vector3(.16f,.12f,-.01f),
                new Vector3(-.03f,-.25f,-.01f),a);
            Diamond(Vector3.back*.018f,.047f,.105f,Light);
            var ward=Bake("Lotus guard");
            Diamond(Vector3.zero,.09f,.16f,Ink);
            Diamond(Vector3.back*.01f,.062f,.125f,Gold);
            Diamond(Vector3.back*.02f,.029f,.075f,Light);
            var echo=Bake("Echo sparks");
            var money=Coin();
            tokens=new Transform[16];
            for(int i=0;i<tokens.Length;i++)
                tokens[i]=Item("Gift motion",i<2?ward:i<8?echo:money);
            HideArts();
        }

        public void HideArts()
        {
            if(tokens==null)return;
            foreach(var token in tokens)token.gameObject.SetActive(false);
        }

        public void DrawArts(float time,float lane,bool shield,bool echo,int kind,float age,float side)
        {
            if(tokens==null)PrepareArts();
            float t=Mathf.Clamp01(age/.54f),arc=Mathf.Sin(Mathf.PI*t);
            for(int i=0;i<tokens.Length;i++)
            {
                var token=tokens[i];
                int group=i<2?0:i<8?1:2;
                bool burst=kind==group && age>=0 && age<.54f;
                bool show=burst || group==0 && shield || group==1 && echo;
                if(token.gameObject.activeSelf!=show)token.gameObject.SetActive(show);
                if(!show)continue;
                float sign=i%2==0?1:-1;
                var pos=new Vector3(LaneWidth*lane,0,Distance);
                if(group==0)
                {
                    pos+=new Vector3(sign*(.61f+(burst?.33f*arc:0)),.94f+.04f*Mathf.Sin(time*5),-.08f);
                    token.localScale=new Vector3(sign,1,1)*(shield?1:arc);
                }
                else if(group==1)
                {
                    float phase=time*4+(i-2)*Mathf.PI/3;
                    pos+=new Vector3(Mathf.Cos(phase)*(.58f+(burst?.5f*arc:0)),.57f+.13f*Mathf.Sin(phase),Mathf.Sin(phase)*.45f);
                    token.localScale=Vector3.one*(echo?.83f:arc);
                }
                else
                {
                    float u=Mathf.Clamp01(t*1.58f-(i-8)*.08f);
                    pos+=new Vector3(side*(1.65f-1.35f*u),.53f+.76f*Mathf.Sin(u*Mathf.PI),1.3f-u*1.46f);
                    token.localRotation=Quaternion.Euler(0,65*Mathf.Sin(u*8),0);
                    token.localScale=Vector3.one*(Mathf.Sin(u*Mathf.PI)*1.35f);
                }
                token.localPosition=pos;
            }
        }
    }
}
