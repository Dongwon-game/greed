using UnityEngine;
using Key=GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        static readonly string[] techniques={"길게 눌러 방패","한 박 뒤 같은 키","한 박 뒤 황금 낚기"};
        static string Arrow(Key key)=>key==Key.Left?"←":key==Key.Right?"→":"↑↓";
        string SkillOffer(int i)
        {
            int rank=run.Level(i)+1;
            return i==0?(rank==1?"꾹 2회 · 방패":"꾹 1회 · 방패"):
                i==1?"같은 키 · 메아리 "+rank:"옆 키 · 약탈 "+rank;
        }

        void ActionHud()
        {
            if(run.Gifts[0]<0)return;
            float m=Width/2;
            if(artOpen)
            {
                string hold=holdingArt && run.ShieldAvailable?"꾹  방패":"";
                string echo=run.Level(1)>0?Arrow(artKey)+"  메아리":"";
                string steal=run.Level(2)>0?Arrow(grabKey)+"  "+(run.EchoPoints>0?"약탈 ×2":"약탈"):"";
                if(hold!="" || echo!="" || steal!="")
                {
                    float left=artTarget-clock;
                    bool now=Mathf.Abs(left)<=ArtWindow;
                    Rect r=new Rect(m-192,165,384,47);
                    Plate(r,ink);
                    string join=echo!="" && steal!=""?"     ":"";
                    string reward=echo+join+steal;
                    string active=reward==""?"":(now?"지금    ":"한 박 뒤    ")+reward;
                    Text(r,hold+(hold!="" && active!=""?"    /    ":"")+active,19,now?gold:cream,true);
                    float width=Mathf.Clamp01(1-Mathf.Abs(left)/Trial.Beat)*171;
                    Box(new Rect(m-width,209,2*width,4),now?gold:mint);
                }
            }
            else if(clock-artAt<.90f)
            {
                Rect r=new Rect(m-165,H-100,330,42);
                if(!ApproachingFork){Plate(r,ink);Text(r,artText,20,colors[artFlashKind],true);}
            }
            if((run.Barrier || run.EchoArmed || run.Beads>0) && !Fork)
            {
                string guard=run.Barrier?"방패 준비":run.Beads>0?"방패 1/2":"";
                string echo=run.EchoArmed?"메아리 준비":"";
                Rect r=new Rect(21,122,230,39);
                int b=(int)(Local/12);
                if(b+1<chart.Faces.Length && chart.Faces[b]!=chart.Faces[b+1] && Local%12>=9.25f)return;
                Plate(r,ink);
                Text(r,guard+(echo!=""&&guard!=""?"   ·   ":"")+echo,17,mint,true);
            }
        }

        void ArtPanel(float y)
        {
            if(demo || page==Page.Prep && plan.Count==0)return;
            float w=Mathf.Min(418,Width-554),x=Width-w-19;
            float top=y-154;
            if(restored || run.Gifts[0]<0)return;
            Plate(new Rect(x,top,w,105),ink);
            Text(new Rect(x+17,top+5,w-34,32),"회피 뒤에 얻은 것",18,cream);
            Text(new Rect(x+17,top+37,w-34,29),$"방어 {run.Blocks}회    ·    메아리 +{run.EchoTotal:N0}점",16,mint);
            Text(new Rect(x+17,top+66,w-34,29),$"약탈 {run.Raids}회    {(endless?"점수":"황금")} +{run.RaidTotal:N0}    ·    연계 {run.Chains}회",16,gold);
        }

        void ArtTips(float y)
        {
            if(demo || endless || run.Gifts[0]<0)return;
            float w=Mathf.Min(418,Width-554),x=Width-w-19,top=y+98;
            Plate(new Rect(x,top,w,194),ink);
            void L(int i,string v,Color c)=>Text(new Rect(x+18,top+7+34*i,w-36,35),v,16,c);
            L(0,"회피 뒤 추가 동작   /   생략 가능",cream);
            L(1,"안정    회피 키를 꾹 눌러 방패 충전",run.Level(0)>0?mint:dim);
            L(2,"변주    한 박 뒤 같은 키로 다음 회피 강화",run.Level(1)>0?gold:dim);
            L(3,"탐욕    한 박 뒤 표시된 쪽으로 황금 낚기",run.Level(2)>0?coral:dim);
            L(4,"메아리 다음에 약탈하면 황금 두 배",cream);
        }
    }
}
