using UnityEngine;
using Key=GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        static string Arrow(Key key)=>key==Key.Left?"←":key==Key.Right?"→":"중앙";

        // Screen thirds are the actual touch targets. The thin lower edge is
        // only a direction cue, never a separate button or an extra prompt.
        void TouchGuide(Key active,bool readyToDodge)
        {
            float third=Width/3;
            for(int i=0;i<3;i++)
            {
                bool lit=active==(Key)(i+1);
                float height=lit && readyToDodge?8:4;
                Color tint=lit?(readyToDodge?mint:gold):new Color(.12f,.04f,.20f,.58f);
                Box(new Rect(i*third+3,H-height,third-6,height),tint);
            }
        }

        void ReadyGuide()
        {
            float third=Width/3;
            for(int i=0;i<3;i++)
            {
                Rect area=new Rect(i*third+8,H-76,third-16,54);
                Plate(area,ink);
                string action=i==0?"←   왼쪽 회피":i==1?"가운데   ·   점프 / 숙이기":"오른쪽 회피   →";
                Text(area,action,19,cream,true);
            }
            Rect tip=new Rect(Width/2-202,H-127,404,41);
            Plate(tip,ink);
            Text(tip,"한 번 터치해 회피    /    키보드  ←  ↓  →",17,gold,true);
        }

        void ActionHud(bool turning)
        {
            if(run.Gifts[0]<0)return;
            // Never preview a direction that will already be cleared for us.
            if(run.Vision>0 && next<chart.Gates.Length)
            {
                string glimpse="예지";
                for(int j=0;j<run.Vision && next+j<chart.Gates.Length;j++)
                {
                    Gate g=chart.Gates[next+j];
                    bool auto=j==0 && run.WillBreak(g,chart.Leads(next));
                    glimpse+="   "+(auto?"자동":(Expedition.Offbeat(g)?"엇":"")+Arrow(g.Answer));
                    if(auto)break;
                }
                Rect r=new Rect(Width-251,Heist?182:workshop?79:136,229,38);
                Plate(r,ink);Text(r,glimpse,16,mint,true);
            }
            if(!turning)
            {
                string meter=run.Barrier?"방패":run.Beads>0?"방패 충전":"";
                if(run.EchoArmed)meter+="  잔상";
                if(run.Amplified>0)meter+="  증폭";
                if(run.Marked)meter+=run.CounterReady?"  반격":"  돌파 준비";
                else if(run.Power>0)meter+="  돌파 "+run.Power+"/4";
                if(meter!="")
                {
                    Rect state=new Rect(21,121,230,36);
                    Plate(state,ink);Text(state,meter.Trim(),16,mint,true);
                }
            }
            if(run.Owns(17))
            {
                bool lost=run.LastLost>0;
                bool gained=run.LastBank>0;
                string label=lost?$"판돈 {run.LastLost} 잃음":gained?$"판돈 {run.LastBank} 회수":
                    Heist?$"판돈  {run.Stake}":$"판돈  {run.Stake}  /  96";
                Rect stake=new Rect(21,166,230,36);
                Plate(stake,lost?coral:gained?gold:ink);
                Text(stake,label,17,lost||gained?ink:gold,true);
            }
        }

        string StakeSummary()=>$"판돈 회수 {run.BankedStake:N0}   ·   잃음 {run.LostStake:N0}   ·   남음 {run.Stake:N0}";

        void ArtPanel(float y)
        {
            if(demo || restored || run.Gifts[0]<0)return;
            float w=Mathf.Min(418,Width-554),x=Width-w-19;
            float top=y-163;
            Plate(new Rect(x,top,w,run.Owns(17)?137:105),ink);
            Text(new Rect(x+17,top+5,w-34,32),$"기프트 발동 {run.Casts}회    ·    연계 {run.Chains}회",18,cream);
            Text(new Rect(x+17,top+37,w-34,29),$"방어 {run.Blocks}    회복 {run.HitsRecovered}    파괴 {run.Shatters}    연속 파괴 {run.FireChains}",16,mint);
            Text(new Rect(x+17,top+66,w-34,29),$"기술 보너스 +{run.RaidTotal:N0}점    ·    잔상 +{run.EchoTotal:N0}점",16,gold);
            if(run.Owns(17))Text(new Rect(x+17,top+96,w-34,29),StakeSummary(),16,gold);
        }

        void ArtTips(float y)
        {
            if(demo || endless || run.Gifts[0]<0)return;
            float w=Mathf.Min(418,Width-554),x=Width-w-19,top=y+98;
            Plate(new Rect(x,top,w,150),ink);
            Text(new Rect(x+18,top+7,w-36,35),"황금을 지킬까, 더 가져갈까?",19,gold);
            Text(new Rect(x+18,top+43,w-36,31),"안정에서 확보한 점수는 탈출에 실패해도 유지돼요.",16,cream);
            Text(new Rect(x+18,top+75,w-36,31),"들고 나온 황금은 탈출하면 두 배가 돼요.",16,cream);
            string option=run.Owns(17)?"판돈은 안정이나 탈출에서 회수해요. 실수하면 잃어요.":
                "기프트는 회피와 함께 자동으로 발동해요.";
            Text(new Rect(x+18,top+107,w-36,31),option,16,mint);
        }
    }
}
