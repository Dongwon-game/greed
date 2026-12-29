using UnityEngine;
using Key=GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        static string Arrow(Key key)=>key==Key.Left?"←":key==Key.Right?"→":"↑↓";
        string Hands(Key key,Key other,bool hold)
        {
            string list="";
            for(int hand=0;hand<3;hand++)
            {
                if(!run.Offers(hand) || hand==0&&!hold)continue;
                string input=hand==0?"꾹":Arrow(hand==1?key:other);
                list+=(list==""?"":"   /   ")+input+" "+run.ActionLabel(hand);
            }
            return list;
        }

        void ActionHud()
        {
            if(run.Gifts[0]<0)return;
            float m=Width/2;
            if(artOpen)
            {
                string list=Hands(artKey,grabKey,holdingArt);
                if(list!="")
                {
                    float left=artTarget-clock;
                    bool now=Mathf.Abs(left)<=ArtWindow;
                    Rect r=new Rect(m-192,165,384,47);
                    Plate(r,ink);
                    string lead=run.Offers(1)||run.Offers(2)?(now?"지금   ":"한 박 뒤   "):"유지   ";
                    Text(r,lead+list,18,now?gold:cream,true);
                    float width=Mathf.Clamp01(1-Mathf.Abs(left)/Trial.Beat)*171;
                    Box(new Rect(m-width,209,2*width,4),now?gold:mint);
                }
            }
            else if(clock-artAt<.90f)
            {
                Rect r=new Rect(m-165,H-100,330,42);
                if(!ApproachingFork){Plate(r,ink);Text(r,artText,20,colors[artFlashKind],true);}
            }
            if(run.Vision>0 && next<chart.Gates.Length && !Fork)
            {
                string glimpse="예지";
                for(int j=0;j<run.Vision && next+j<chart.Gates.Length;j++)
                {
                    Gate g=chart.Gates[next+j];
                    glimpse+="    "+(Expedition.Offbeat(g)?"엇":"")+Arrow(g.Answer);
                }
                Rect r=new Rect(Width-252,Heist?236:141,230,39);
                Plate(r,ink);Text(r,glimpse,17,mint,true);
            }
            string meter=run.Barrier?"방패":run.Beads>0?"방패 ½":"";
            if(run.EchoArmed)meter+="  잔상";
            if(run.Amplified>0)meter+="  증폭";
            if(run.Marked)meter+=run.CounterReady?"  반격":"  장전";
            else if(run.Power>0)meter+="  탄 "+run.Power+"/4";
            if(run.Stake>0)meter+="  판돈 "+run.Stake;
            if(meter!="" && !Fork)
            {
                Rect r=new Rect(21,122,230,39);
                int b=(int)(Local/12);
                if(b+1<chart.Faces.Length && chart.Faces[b]!=chart.Faces[b+1] && Local%12>=9.25f)return;
                Plate(r,ink);
                Text(r,meter,16,mint,true);
            }
        }

        void ArtPanel(float y)
        {
            if(demo || page==Page.Prep && plan.Count==0)return;
            float w=Mathf.Min(418,Width-554),x=Width-w-19;
            float top=y-154;
            if(restored || run.Gifts[0]<0)return;
            Plate(new Rect(x,top,w,105),ink);
            Text(new Rect(x+17,top+5,w-34,32),$"기술 {run.Casts}회    ·    연계 {run.Chains}회",18,cream);
            Text(new Rect(x+17,top+37,w-34,29),$"방어 {run.Blocks}    회복 {run.HitsRecovered}    파괴 {run.Shatters}    직접 사격 {run.BrokenByHand}",16,mint);
            Text(new Rect(x+17,top+66,w-34,29),$"기술 {(endless?"점수":"황금")} +{run.RaidTotal:N0}    ·    잔상 +{run.EchoTotal:N0}점",16,gold);
        }

        void ArtTips(float y)
        {
            if(demo || endless || run.Gifts[0]<0)return;
            float w=Mathf.Min(418,Width-554),x=Width-w-19,top=y+98;
            Plate(new Rect(x,top,w,194),ink);
            void L(int i,string v,Color c)=>Text(new Rect(x+18,top+7+34*i,w-36,35),v,16,c);
            L(0,"회피 키 0.3초 유지   /   표시된 키는 한 박 뒤",cream);
            for(int i=0;i<3;i++)
            {
                int id=run.Gifts[i];
                if(id>=0)L(i+1,Expedition.GiftName(id)+"    "+Expedition.SkillHint(id),colors[Expedition.Gesture(id)]);
            }
            L(4,"장전 시 한 박 먼저 사격하거나 그대로 회피",dim);
        }
    }
}
