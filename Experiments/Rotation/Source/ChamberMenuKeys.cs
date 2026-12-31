using System;
using System.IO;
using UnityEngine;
using Key = GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        static readonly int[] OrdinaryRows={0,1,2,3,4,9};
        int[] MenuRows=>InWorkshopMenu?WorkshopRows:OrdinaryRows;
        int rememberedRow=-1, focused;
        Page rememberedPage;
        bool DirectChoices=>page==Page.Gift || page==Page.Slots || page==Page.Save || page==Page.Prep;
        bool FirstSteps=>!HasSlot && save.Best==0;
        bool ApproachingFork=>Heist && forks<3 && clock>=forks*Trial.Passage+Trial.ForkSight &&
            clock<forks*Trial.Passage+Trial.ForkOpen;
        bool SteeringReady=>ApproachingFork &&
            (next>=chart.Gates.Length || chart.Origin+chart.Gates[next].Center>Crossing);

        // Only actual buttons can be focused. Many pages also use button-sized
        // areas for static information; they must not react to a mouse click.
        bool RowEnabled(int i)
        {
            if(i==9)return true;
            if(InWorkshopMenu)return WorkshopEnabled(i);
            if(workshop && page==Page.Result)return i==0 || i==1;
            if(i==4)return page==Page.Home;
            if((uint)i>=4)return false;
            switch(page)
            {
                case Page.Home:return i!=1 || HasSlot;
                case Page.Save:return true;
                case Page.Slots:return i<3 && save.Uses(i)>0;
                case Page.Prep:return i==0 ? plan.Count>0 || plan.Rules!=save.Rules : i<3 || plan.Count>1;
                case Page.Gift:case Page.Pause:return i<3;
                case Page.Result:
                    if(writeFailed)return i==0;
                    return i==0 ? !endless || CanRetry : i==2 || (i==1 && endless);
                case Page.Replace:case Page.Discard:return i==0;
                default:return false;
            }
        }

        int FocusedRow
        {
            get
            {
                if(page==rememberedPage && RowEnabled(rememberedRow))return rememberedRow;
                if(page==Page.Swap)return SwapRow(workshopGifts[swapSlot]);
                // A repeated Enter must never replace or throw away a combination.
                if(page==Page.Replace || page==Page.Discard)return 9;
                if(page==Page.Save)
                    for(int i=0;i<3;i++)if(save.Uses(i)==0)return i;
                foreach(int i in MenuRows)if(RowEnabled(i))return i;
                return 9;
            }
        }
        void MoveFocus(int direction)
        {
            int at=Array.IndexOf(MenuRows,FocusedRow);
            do at=(at+direction+MenuRows.Length)%MenuRows.Length;
            while(!RowEnabled(MenuRows[at]));
            rememberedPage=page;
            rememberedRow=MenuRows[at];
        }
        void SelectRow(int i)
        {
            if(!RowEnabled(i))return;
            Page previous=page;
            Choose(i);
            rememberedPage=page;
            rememberedRow=previous==page?i:-1;
            if(previous==Page.Workshop && page==Page.Workshop)rememberedRow=0;
            if(previous==Page.Swap && page==Page.Workshop && i==9)rememberedRow=1+swapSlot;
        }
        void ShortCut(Key key)
        {
            int row=page==Page.Prep?(key==Key.Right?2:key==Key.Left?1:3):(int)key-1;
            SelectRow(row);
            // Arrow shortcuts on Prep still leave Enter available for departure.
            if(page==Page.Prep)rememberedRow=-1;
        }

        void FirstStepsPanel(float y)
        {
            float w=Mathf.Min(418,Width-554), x=Width-w-19, top=y+101;
            Plate(new Rect(x,top,w,204),ink);
            void Line(int i,string value,Color color,int size=17)=>
                Text(new Rect(x+20,top+9+i*36,w-40,39),value,size,color);
            Line(0,"한 번 터치해 회피",gold,21);
            Line(1,"옆 함정은 반대쪽, 바닥과 천장은 가운데",cream);
            Line(2,"갈림길에서 원하는 쪽을 터치하세요",cream);
            Line(3,"키보드는  ←  ↓  →    ·    기프트는 자동 발동",mint,16);
            Box(new Rect(x+20,top+156,w-40,1),plum);
            Line(4,"탈출한 조합을 저장하면 무한 도전 2회",gold,16);
        }
        void SteeringHint(float mid)
        {
            Rect line=new Rect(mid-206,H-97,412,40);
            Plate(line,ink);
            if(!SteeringReady)
                Text(line,"앞에 갈림길   ·   마지막 함정을 먼저 피하세요",17,cream,true);
            else
                Text(line,"갈 길을 터치하세요    /    현재   "+routes[chosen],18,colors[chosen],true);
        }

        // Exercise the same navigation and steering code as Update without
        // injecting operating-system input or sharing the main test save.
        void MenuReview()
        {
            var original=save;
            try
            {
                var rules=new SeasonRules(0);
                save=new ChamberSave(Path.Combine(check,"menu-keys"),()=>rules);
                Home();
                Require(FirstSteps && FocusedRow==0,"first run menu");
                MoveFocus(1);
                Require(FocusedRow==2,"skip locked endless");
                MoveFocus(-1);MoveFocus(-1);
                Require(FocusedRow==9,"reverse menu wrap");
                MoveFocus(1);SelectRow(FocusedRow);
                Require(page==Page.Gift && FocusedRow==0,"Enter to gift");
                MoveFocus(1);SelectRow(FocusedRow);
                Require(Playing && run.Starter==1,"keyboard starter");
                Pause(true);MoveFocus(1);
                Require(FocusedRow==1,"pause menu");
                SelectRow(9);
                Require(Playing,"pause back");
                Auto(5.65f,0);
                Require(!SteeringReady && ApproachingFork,"last trap first");
                Capture("fork-ahead");
                Auto(7.05f,0);
                Require(SteeringReady && chosen==0 && run.Exact==3,"dodge not steering");
                Tick(clock+.05f,Key.Right);
                Require(chosen==2 && !Fork && lane==0 && run.Miss==0,"early intent");
                DrawWorld();
                Capture("fork-queued");
                for(int f=0;f<71;f++)Tick(clock+.05f,Key.None);
                Require(Fork && LaneChoice==2 && run.Gifts[0]<0,"held intent");
                Tick(clock+.05f,Key.Center);
                while(Fork)Tick(clock+.05f,Key.None);
                Require(run.Paths[0]==1 && run.Miss==0,"change intent before crossing");
                Begin(false,1,false,72);
                Auto(6.80f,0);
                float deadline=chart.Gates[next].Deadline;
                Tick(deadline-.01f,Key.None);
                Tick(deadline+.01f,Key.Right);
                Require(SteeringReady && run.Miss==1 && chosen==0,"late dodge is not a greedy turn");
                Home();
                var pack=Expedition.Infinite(7,new[]{2,2,2},new[]{4,5,20});
                pack.StartGift(1);
                Require(save.Offer(pack) && save.Store(2) && !FirstSteps,"one populated slot");
                MoveFocus(1);SelectRow(FocusedRow);
                Require(page==Page.Slots && FocusedRow==2,"skip empty slots");
                ShortCut(Key.Left);
                Require(page==Page.Slots,"disabled shortcut");
                ShortCut(Key.Right);
                Require(page==Page.Prep && !RowEnabled(3) && slot==2,"prep from shortcut");
                int was=extra;
                ShortCut(Key.Left);
                Require(extra!=was && FocusedRow==0 && save.Uses(2)==2,"prep shortcut");
                MoveFocus(1);SelectRow(FocusedRow);
                Require(FocusedRow==1 && save.Uses(2)==2,"prep browse");
                SelectRow(9);SelectRow(9);
                Require(page==Page.Home && save.Offer(pack),"pending menu");
                SelectRow(0);ShortCut(Key.Right);
                Require(page==Page.Replace && FocusedRow==9,"safe replacement");
                SelectRow(FocusedRow);SelectRow(3);
                Require(page==Page.Discard && FocusedRow==9,"safe discard");
                SelectRow(FocusedRow);
                Require(page==Page.Save && save.Pending && save.Uses(2)==2,"back preserves pending");
                SelectRow(3);MoveFocus(1);SelectRow(FocusedRow);
                Require(page==Page.Home && !save.Pending && save.Uses(2)==2,"deliberate discard");
                SelectRow(1);SelectRow(FocusedRow);SelectRow(FocusedRow);
                Require(Playing && endless && save.Uses(2)==1,"menu departure");
                Auto(3,2);Pause(true);MoveFocus(1);SelectRow(FocusedRow);
                Require(page==Page.Result && CanRetry && FocusedRow==0,"keyboard settlement");
                MoveFocus(-1);MoveFocus(-1);SelectRow(FocusedRow);
                Require(page==Page.Details && FocusedRow==9,"keyboard details");
                SelectRow(FocusedRow);SelectRow(FocusedRow);
                Require(Playing && endless && save.Uses(2)==0,"keyboard retry");
                Auto(3,2);Finish(false);
                Require(page==Page.Result && !writeFailed && !CanRetry && FocusedRow==1,"exhausted result");
                SelectRow(FocusedRow);
                Require(page==Page.Home && !save.HasResult && !HasSlot,"return to entrance");
                File.WriteAllText(Path.Combine(check,"menu-keys.txt"),
                    "PASS focus traversal, shortcuts, pause, safe confirmations, preview steering, reversal, results and retry");
            }
            finally
            {
                rememberedRow=-1;
                save=original;
                Home();
            }
        }
    }
}
