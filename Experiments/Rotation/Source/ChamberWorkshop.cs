using System;
using UnityEngine;
using Key=GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Expedition
    {
        // The showcase has no season, starter or relic. Retain the real gift
        // families, routes and skill triggers but lock environmental pressure.
        internal static Expedition Showcase(int seed,int[] gifts,int risk)
        {
            var build=Infinite(seed,Array.ConvertAll(gifts,GiftPath),gifts);
            build.Risk=risk;
            return build;
        }
    }

    internal sealed partial class Chamber
    {
        const int WorkshopSeed=4, WorkshopSeconds=36;
        // Course reads path history, including when constructing the first
        // endless room. Keep it independent of the player-owned skill slots.
        static readonly Expedition WorkshopRoad=Expedition.Infinite(WorkshopSeed,new[]{0,1,2},new[]{0,2,4});
        static readonly (string name,int a,int b,int c)[] Trials={
            ("폭발 돌진",14,5,23), ("방패 돌진",14,5,0),
            ("황금 돌진",14,5,17), ("엇박 돌진",14,5,22),
            ("회복 돌진",14,5,13), ("방패 반격",0,1,13),
            ("엇박 공명",22,19,21), ("황금 도박",17,11,20)
        };
        static readonly int[] TrialRows={0,1,2,3,10,11,12,13,14,15,16,17,9};
        static readonly int[] GridRows={10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,9};
        static readonly int[] GridGifts={0,2,4,1,3,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23};
        readonly int[] workshopGifts={14,5,23};
        int swapSlot;
        bool workshop;
        bool InWorkshopMenu=>page==Page.Workshop || page==Page.Swap;
        int[] WorkshopRows=>page==Page.Swap?GridRows:TrialRows;
        int SwapRow(int gift)=>10+Array.IndexOf(GridGifts,gift);
        bool MatchesTrial(int i)=>workshopGifts[0]==Trials[i].a && workshopGifts[1]==Trials[i].b && workshopGifts[2]==Trials[i].c;
        string WorkshopName
        {
            get
            {
                for(int i=0;i<Trials.Length;i++)if(MatchesTrial(i))return Trials[i].name;
                return "자유 조합";
            }
        }
        string WorkshopSummary=>$"{WorkshopName}    ·    태양 회랑 {clock:F1}초    /    위험 {run.Risk} 고정\n정확 {run.Exact}    Good {run.Good}    실수 {run.Miss}    합주 {run.Bursts}회";

        bool WorkshopEnabled(int row)
        {
            if(page==Page.Workshop)return (uint)row<=3 || (uint)(row-10)<Trials.Length;
            if((uint)(row-10)>=GridGifts.Length)return false;
            int id=GridGifts[row-10];
            return id==workshopGifts[swapSlot] || Array.IndexOf(workshopGifts,id)<0;
        }

        void WorkshopArrow(Key key)
        {
            bool up=Input.GetKeyDown(KeyCode.UpArrow)||Input.GetKeyDown(KeyCode.W);
            int dir=key==Key.Left || key==Key.Center && up?-1:1;
            int row=FocusedRow;
            if(page==Page.Swap && row>=10 && key==Key.Center)
            {
                do row+=3*dir;
                while(row>=10 && row<10+GridGifts.Length && !RowEnabled(row));
                rememberedRow=row>=10 && row<10+GridGifts.Length?row:9;
                rememberedPage=page;
                return;
            }
            if(page==Page.Workshop && key!=Key.Center)
            {
                // Arrows jump between preset and custom columns.
                rememberedPage=page;
                rememberedRow=key==Key.Left?10:1;
                return;
            }
            MoveFocus(dir);
        }

        void StartShowcase()
        {
            var sample=Expedition.Showcase(WorkshopSeed,workshopGifts,WorkshopRoad.Risk);
            Launch(sample,WorkshopSeed,true,0,false,true);
            Hint("함정을 피하면 기프트가 반응해요",1.05f);
        }

        void WorkshopChoice(int row)
        {
            if(workshop)
            {
                if(row==0){if(page==Page.Pause)Pause(false);else StartShowcase();}
                else if(row==1){Home();page=Page.Workshop;}
                else if(row==2 && page==Page.Pause)Application.Quit();
                return;
            }
            if(!WorkshopEnabled(row))return;
            if(page==Page.Swap)
            {
                workshopGifts[swapSlot]=GridGifts[row-10];
                page=Page.Workshop;
            }
            else if(row==0)StartShowcase();
            else if(row<=3){swapSlot=row-1;page=Page.Swap;}
            else
            {
                var t=Trials[row-10];
                workshopGifts[0]=t.a;
                workshopGifts[1]=t.b;
                workshopGifts[2]=t.c;
            }
        }

        float WorkshopWidth=>Mathf.Min(1090,Width-72);
        float WorkshopX=>(Width-WorkshopWidth)/2;
        float WorkshopY=>H/2-325;
        float LeftSpan=>WorkshopWidth*.53f;
        float RightSpan=>WorkshopWidth-LeftSpan-27;
        Rect WorkshopButton(int index)
        {
            float x=WorkshopX,y=WorkshopY;
            if(index==9)return new Rect(x,y+562,LeftSpan,55);
            if(index>=10)
            {
                int n=index-10;
                if(page==Page.Swap)
                {
                    float span=(LeftSpan+7)/3;
                    return new Rect(x+(n%3)*span,y+147+(n/3)*50,span-7,44);
                }
                return new Rect(x,y+147+n*50,LeftSpan,44);
            }
            x+=LeftSpan+27;
            return index==0 ? new Rect(x,y+562,RightSpan,55) :
                new Rect(x,y+147+(index-1)*109,RightSpan,99);
        }

        Color WorkshopPlate(Rect r,bool active,bool chosen,bool enabled,Color accent)
        {
            bool hover=enabled && r.Contains(CursorPoint);
            Color face=active?accent:chosen?Color.Lerp(plum,accent,.22f):hover?Color.Lerp(plum,accent,.11f):plum;
            Plate(r,face);
            if(active || chosen)Box(new Rect(r.x,r.y+3,5,r.height-8),accent);
            if(active)Box(new Rect(r.x-6,r.y+8,3,r.height-16),cream);
            return active?ink:enabled?accent:dim;
        }

        void WorkshopGift(Rect r,int slotIndex,int gift,bool active,bool preview,bool display)
        {
            Color accent=colors[Expedition.GiftPath(gift)];
            Color title=WorkshopPlate(r,active,preview,!display,accent);
            Color body=active?ink:cream;
            Text(new Rect(r.x+15,r.y+5,r.width-114,33),$"0{slotIndex+1}    "+Expedition.GiftName(gift),20,active?ink:accent);
            Text(new Rect(r.xMax-106,r.y+7,96,30),preview?"미리 보기":display?"":"교체",15,title,true);
            Text(new Rect(r.x+15,r.y+38,r.width-27,29),Expedition.SkillHint(gift),17,body);
            Text(new Rect(r.x+15,r.y+66,r.width-27,25),Expedition.GodName(Expedition.Affinity(gift))+"   ·   "+ChamberAudio.OfferSound(gift),15,active?ink:dim);
        }

        void WorkshopMenu()
        {
            bool swap=page==Page.Swap;
            float x=WorkshopX,y=WorkshopY,w=WorkshopWidth,split=x+LeftSpan+27;
            Box(new Rect(0,0,Width,H),new Color(.055f,.02f,.10f,.77f));
            Plate(new Rect(x-20,y-10,w+40,670),ink);
            Text(new Rect(x,y+3,LeftSpan,29),"G R E E D     /     태양 회랑     ·     36초",16,gold);
            Text(new Rect(x,y+28,LeftSpan,60),swap?$"0{swapSlot+1}    기프트 교체":"기프트 비교",34,cream);
            Text(new Rect(split,y+15,RightSpan,34),"위험 3 고정    /    기록 · 도전권에 영향 없음",16,mint);
            Text(new Rect(split,y+49,RightSpan,33),"길과 함정은 매번 같고 점수는 가려집니다",16,dim);
            Box(new Rect(x,y+93,w,2),plum);
            Text(new Rect(x,y+99,LeftSpan,40),swap?"원하는 기프트 선택    ·    장착 중인 두 개 제외":"추천 조합    /    01–05는 세 번째 기프트만 달라요",17,gold);

            int preview=-1;
            for(int i=0;i<(swap?GridGifts.Length:Trials.Length);i++)
            {
                int row=i+10;
                bool active=focused==row;
                Rect r=WorkshopButton(row);
                if(swap)
                {
                    int gift=GridGifts[i];
                    bool enabled=WorkshopEnabled(row);
                    bool selected=gift==workshopGifts[swapSlot];
                    Color tint=WorkshopPlate(r,active,selected,enabled,colors[Expedition.GiftPath(gift)]);
                    if(enabled && r.Contains(CursorPoint))preview=gift;
                    string label=Expedition.GiftName(gift);
                    Text(r,enabled?label:"장착  "+label,enabled?17:14,enabled?tint:Color.Lerp(dim,plum,.36f),true);
                }
                else
                {
                    bool chosen=MatchesTrial(i);
                    Color tint=WorkshopPlate(r,active,chosen,true,chosen?mint:gold);
                    var t=Trials[i];
                    Text(new Rect(x+13,r.y,128,r.height),$"0{i+1}   "+t.name,17,tint);
                    Text(new Rect(x+143,r.y,r.width-158,r.height),Expedition.GiftName(t.a)+"  ·  "+Expedition.GiftName(t.b)+"  ·  "+Expedition.GiftName(t.c),15,active?ink:cream);
                }
            }

            if(preview<0 && swap && focused>=10)preview=GridGifts[focused-10];
            int Peek(int i)=>swap && preview>=0 && i==swapSlot?preview:workshopGifts[i];
            var awakened=Expedition.PatronOf(Peek(0),Peek(1),Peek(2));
            string caption=swap && preview>=0 && preview!=workshopGifts[swapSlot]?"교체하면":WorkshopName;
            Text(new Rect(split,y+99,RightSpan,40),caption+"    /    "+Expedition.GodName(awakened)+" 각성",17,gold);
            for(int i=0;i<3;i++)
            {
                bool peek=swap && i==swapSlot && preview>=0;
                WorkshopGift(WorkshopButton(i+1),i,peek?preview:workshopGifts[i],!swap && focused==i+1,peek,swap);
            }
            Text(new Rect(split,y+469,RightSpan,25),"왼쪽  ·  가운데  ·  오른쪽     한 번 터치로 회피",17,cream);
            Text(new Rect(split,y+496,RightSpan,25),"같은 문장 둘이면 그 신, 셋이 다르면 남은 신으로 각성",16,dim);
            Text(new Rect(split,y+523,RightSpan,25),"키보드  ←  ↓  →     /     기프트는 자동 발동",16,gold);
            Rect back=WorkshopButton(9);
            Text(back,swap?"교체 취소   ·   ESC":"입구로 돌아가기   ·   ESC",18,WorkshopPlate(back,focused==9,false,true,dim),true);
            Rect play=WorkshopButton(0);
            if(!swap)Text(play,"비교 주행 시작   ·   36초",20,WorkshopPlate(play,focused==0,false,true,gold),true);
            else Text(play,"기프트를 고르면 조합에 반영돼요",16,mint,true);
            Text(new Rect(x,y+619,w,35),"방향키 또는 Tab  이동       /       Enter  선택       /       ESC  뒤로",15,dim,true);
        }

        void WorkshopRecap()
        {
            float w=Mathf.Min(425,Width-554),x=Width-w-20,y=H/2-180;
            Plate(new Rect(x-10,y-52,w+20,454),ink);
            Text(new Rect(x+12,y-45,w-24,35),"자동으로 발동하는 기프트",19,mint);
            for(int i=0;i<3;i++)WorkshopGift(new Rect(x,y+109*i,w,99),i,run.Gifts[i],false,false,true);
            Text(new Rect(x+12,y+325,w-24,31),$"연계 {run.Chains}회    파괴 {run.Shatters}회    방어 {run.Blocks}회    회복 {run.HitsRecovered}회",17,gold);
            Text(new Rect(x+12,y+356,w-24,31),run.Owns(17)?StakeSummary():
                $"자동 발동 {run.Casts}회    ·    연속 파괴 {run.FireChains}회",17,mint);
        }
    }
}
