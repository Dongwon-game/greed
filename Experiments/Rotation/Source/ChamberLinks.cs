using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        float linkAt=-10;
        int linkPayout;
        Expedition.Link linkStyle;
        static readonly Color[] notes={Gallery.Hex(0x63eed7),Gallery.Hex(0xffcc69),Gallery.Hex(0xff866a),
            Gallery.Hex(0x84d4ff),Gallery.Hex(0xe8acff)};

        void PreviewLink(int gift,float top)
        {
            int first=run.Gifts[0],second=forks==1?gift:run.Gifts[1],third=forks==2?gift:-1;
            var kind=Expedition.LinkOf(first,second,third);
            int path=Expedition.PathOf(first,second,third);
            Rect line=new Rect(Width/2-318,top-81,636,36);
            Plate(line,ink);
            string prefix=kind==run.Style?"유지":"합주";
            Text(line,$"{prefix}   {Expedition.LinkName(kind)}   /   {Expedition.Challenge(kind)}   ·   {Expedition.Payoff(path,false)}",
                16,notes[(int)kind],true);
        }

        void LinkMeter()
        {
            var kind=run.Style;
            float age=clock-linkAt;
            bool lit=age>=0 && age<1.08f && linkStyle==kind;
            Color tint=notes[(int)kind];
            float t=lit?Mathf.Clamp01(1-age/.55f):0;
            Rect panel=new Rect(21,219,230,97);
            Plate(panel,Color.Lerp(ink,tint,.18f*t));
            Box(new Rect(21,225,4,81),tint);
            string label=Expedition.LinkName(kind);
            string amount=lit?("+"+linkPayout):run.Charge+" / "+run.Need;
            Text(new Rect(36,223,142,32),label,18,tint);
            Text(new Rect(176,222,64,32),amount,lit?21:16,cream,true);
            int count=run.Need;
            float segment=204f/count;
            for(int i=0;i<count;i++)
            {
                bool active=kind==Expedition.Link.Prism ? (run.Directions&(1<<i))!=0:i<run.Charge;
                Rect cell=new Rect(36+segment*i,259,segment-4,kind==Expedition.Link.Prism?20:9);
                Box(cell,active?tint:Color.Lerp(plum,tint,t*.70f));
                if(kind==Expedition.Link.Prism)Text(cell,i==0?"←":i==1?"↑ ↓":"→",14,active?ink:cream,true);
            }
            string hint=run.Wager?"다음 정확 +64점":run.Repeat?"다음 회피 +44점":
                run.Guard?"Good 콤보 보호 중":lit?ChamberAudio.OfferSound(run.LeadGift)+" 독주":
                kind==Expedition.Link.Furnace && run.Charge==3?"지금 정확을 노리세요":Expedition.Challenge(kind);
            Text(new Rect(35,281,205,27),hint,15,cream);
        }

        void LinkPanel(float y)
        {
            bool prep=page==Page.Prep;
            if(prep && plan.Count==0)return;
            int Gift(int i)=>prep?plan.Gift(alternative,i):run.Gifts[i];
            int a=Gift(0), b=Gift(1), c=Gift(2);
            var kind=Expedition.LinkOf(a,b,c);
            if(kind==Expedition.Link.None)return;
            int path=Expedition.PathOf(a,b,c);
            float w=Mathf.Min(418,Width-554),x=Width-w-19,top=y-312;
            Plate(new Rect(x,top,w,114),ink);
            void Line(int row,string s,int size,Color col)=>
                Text(new Rect(x+18,top+6+row*33,w-36,34),s,size,col);
            bool score=!prep && !restored;
            string title=Expedition.LinkName(kind);
            if(score && page==Page.Result && run.Peak>0)title="최고 합주   "+Expedition.LinkName(run.PeakStyle)+"   +"+run.Peak+"점";
            Line(0,title,20,notes[(int)(score && page==Page.Result && run.Peak>0?run.PeakStyle:kind)]);
            if(score && (page==Page.Details || page==Page.Result))
            {
                string loot=run.LinkGold>0?$"   ·   황금 +{run.LinkGold:N0}":"";
                Line(1,$"합주 {run.Bursts}회   /   점수에 +{run.LinkPoints:N0}점 포함"+loot,17,cream);
                Line(2,Expedition.LinkName(kind)+"   ·   "+Expedition.Challenge(kind),15,dim);
            }
            else
            {
                Line(1,Expedition.Challenge(kind),17,cream);
                Line(2,"발동 후   /   "+Expedition.Payoff(path,prep||endless),16,gold);
            }
        }
    }
}
