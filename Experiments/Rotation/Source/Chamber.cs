using System;
using System.IO;
using UnityEngine;
using Key = GreedLast.GreedLastRunChannel;
using Move = GreedLast.GreedLastAvoidanceType;
using Result = GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    internal sealed partial class Chamber : MonoBehaviour
    {
        enum Page { Home, Gift, Slots, Prep, Play, Pause, Result, Details, Save, Replace, Discard, Workshop, Swap }
        Page page;
        Judge judge;
        Gallery hall;
        ChamberAudio sound;
        ChamberSave save;
        SeasonPlan plan;
        int alternative;
        bool periodChanged;
        Course chart;
        Expedition run;
        bool endless, demo, passed, missed, retired, restored, writeFailed, personalBest;
        int seed, slot, chosen, next, warned, forks, extra, relic;
        int volleysSeen, volleysCleared;
        bool firstEvaded;
        float ready,menuLock;
        const float Pickup=47.55f;
        int LaneChoice=>Mathf.Clamp(Mathf.RoundToInt(lane)+1,0,2);
        bool HasSlot=>save.Uses(0)+save.Uses(1)+save.Uses(2)>0;
        bool CanRetry=>endless && save.CanRetry(slot);
        float clock, lane, flashUntil, moveAt, direction;
        string flash="", check;
        Move pose;
        float Local => clock-chart.Origin;
        bool Fork => Heist && forks<3 && clock>=forks*Trial.Passage+Trial.ForkOpen && clock<Crossing;
        bool Playing => page==Page.Play;
        bool Heist => !endless && !demo;
        float Crossing => forks * Trial.Passage + Trial.Commit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if(Application.isEditor || Application.companyName!="GreedLastPrototypeChecks" ||
                !Application.productName.StartsWith("GreedChamber-",StringComparison.Ordinal)) return;
            new GameObject("GREED").AddComponent<Chamber>();
        }

        void Start()
        {
            try
            {
                var args=Environment.GetCommandLineArgs();
                int i=Array.IndexOf(args,"-chamberCheck");
                if(i>=0 && (!Application.isBatchMode || !Array.Exists(args,a=>a=="-disableaudio")))
                    throw new Exception("Silent batch mode required");
                if(i>=0) check=Path.GetFullPath(args[i+1]);
                if(Application.isBatchMode && check==null) { Application.Quit(2); return; }
                Application.targetFrameRate=120;
                save=new ChamberSave(check??Application.persistentDataPath);
                judge=new Judge();
                hall=new Gallery(transform);
                sound=new ChamberAudio(transform);
                font=Resources.Load<Font>("GreedLast/Fonts/NotoSansKR-Bold");
                if(!font) throw new Exception("Missing font");
                InitHud();
                Home();
                if(save.HasResult)
                {
                    var previous=save.RestoreResult(out clock,out slot,out retired,out seed);
                    if(previous!=null)
                    {
                        run=previous;extra=run.BonusGift;relic=run.Relic;
                        endless=restored=true;page=Page.Result;
                    }
                }
                if(check!=null) StartCoroutine(Verify());
            }
            catch(Exception e) { Debug.LogException(e);Application.Quit(2); }
        }

        void Home()
        {
            sound.Stop();
            workshop=false;
            page=Page.Home;
            run=new Expedition(1);
            ResetArts();
            linkAt=-10;
            endless=demo=retired=restored=passed=writeFailed=false;
            ready=0;
            clock=0;lane=0;next=0;forks=0;moveAt=-1;pose=Move.None;
            LoadChart(0);
            hall.ShowFork(-1,-1);
            hall.CorePickup(-1);
            hall.SetPressure(0,false);
            ResetTreasure();
            ResetImpact();
            hall.Draw(0,false,Move.None,1,0,false,0);
            hall.DressAvatar(Divinity.None,0,false);
        }

        void LoadChart(int first)
        {
            chart=new Course(judge.Sources,seed,workshop?WorkshopRoad:run,endless,save.Subtle,first,demo);
            hall.DistanceOffset=chart.Origin*Trial.Speed;
            hall.Reset(chart);
            next=0;
            while(next<chart.Gates.Length && chart.Gates[next].Deadline<Local) next++;
            warned=-1;
        }

        void Begin(bool infinite,int pick,bool lesson=false,int? testSeed=null)
        {
            int roll;
            do roll=Guid.NewGuid().GetHashCode()&int.MaxValue; while(roll==seed);
            if(check!=null && testSeed.HasValue && !infinite)roll=testSeed.Value;
            if(infinite && page==Page.Prep && plan.Rules!=save.Rules)
            {
                plan=save.Plan(slot);
                alternative=0;
                periodChanged=true;
                menuLock=.40f;
                return;
            }
            var candidate=!infinite ? new Expedition(roll,lesson?9:6) :
                page==Page.Result ? save.Retry(slot,roll) : save.Take(plan,alternative,roll,extra,pick);
            if(candidate==null)return;
            Launch(candidate,roll,infinite,pick,lesson,false);
        }

        void Launch(Expedition candidate,int roll,bool infinite,int pick,bool lesson,bool comparing)
        {
            workshop=comparing;
            seed=roll;run=candidate;
            ResetArts();
            linkAt=-10;
            if(!infinite)run.StartGift(pick);
            endless=infinite;demo=lesson;restored=retired=false;
            firstEvaded=false;
            volleysSeen=volleysCleared=0;
            clock=0;forks=0;chosen=0;lane=0;moveAt=-2;pose=Move.None;
            ResetTreasure();
            ResetImpact();
            passed=missed=personalBest=writeFailed=false;
            page=Page.Play;
            ready=check==null?1.5f:0;
            LoadChart(0);
            hall.ShowFork(-1,-1);
            if(ready<=0)sound.Play(run,endless,demo);
            Hint(demo?(save.Subtle?"다음 회랑에서 왼벽이 바닥이 됩니다":"같은 네 장치를 평지에서 반복합니다"):run.LastEffect,1.1f);
            DrawWorld();
        }

        void Hint(string text,float seconds) {flash=text;flashUntil=clock+seconds;}
        void Finish(bool win)
        {
            if(!Playing)return;
            passed=win;
            if(Heist){run.Settle();sound.EndRun(win);}else sound.Stop();
            page=Page.Result;
            linkAt=-10;
            hall.Song(Expedition.Link.None,-1);
            ResetArts();
            hall.HideImpact();
            menuLock=.25f;
            if(workshop)return;
            if(endless)
            {
                retired=run.Hp>0;
                if(retired && clock==0){save.Abandon();Home();return;}
                writeFailed=!save.FinishInfinite(run,clock,slot,retired,seed);
            }
            else if(!demo)
            {
                personalBest=run.Score>save.NormalBest;
                writeFailed=!save.FinishNormal(run);
            }
        }
        void Pause(bool pause)
        {
            page=pause ? Page.Pause : Page.Play;
            if(pause)sound.Pause(true);
            else if(check!=null)sound.Pause(false);
            else ready=1.5f;
        }
        void OnApplicationFocus(bool active) {if(check==null && !active && Playing)Pause(true);}
        void OnDestroy() {sound?.Dispose();hall?.Dispose();}

        static readonly Func<int,Touch> TouchAt=Input.GetTouch;
        Vector2 pointerPixel;
        // The previous thumb may still be down. Pick a single fresh contact
        // for every consumer this frame and ignore the emulated mouse click.
        static bool ReadPress(int count,Func<int,Touch> touchAt,bool mouseDown,Vector2 mouse,out Vector2 point)
        {
            point=mouse;
            if(count==0)return mouseDown;
            for(int i=0;i<count;i++)
            {
                Touch touch=touchAt(i);
                if(i==0)point=touch.position;
                if(touch.phase!=TouchPhase.Began)continue;
                point=touch.position;
                return true;
            }
            return false;
        }

        void Update()
        {
            if(check!=null || hall==null)return;
            menuLock-=Time.unscaledDeltaTime;
            bool esc=Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.P);
            bool enter=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter);
            Key key=ReadKey();
            bool click=ReadPress(Input.touchCount,TouchAt,Input.GetMouseButtonDown(0),Input.mousePosition,out pointerPixel);
            if(!Playing)
            {
                if(page==Page.Result && LastBlow && finalImpactAge<ImpactDuration)
                    AdvanceFinalImpact(Time.unscaledDeltaTime);
                else if(page!=Page.Pause)hall.HideImpact();
                if(menuLock>0)return;
                Page before=page;
                if(esc)SelectRow(9);
                else if(enter)SelectRow(FocusedRow);
                else if(click)Click();
                else if(Input.GetKeyDown(KeyCode.Tab))
                    MoveFocus(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)?-1:1);
                else if(key!=Key.None && InWorkshopMenu)WorkshopArrow(key);
                else if(key!=Key.None && DirectChoices)ShortCut(key);
                else if(key==Key.Center)MoveFocus(Input.GetKeyDown(KeyCode.UpArrow)||Input.GetKeyDown(KeyCode.W)?-1:1);
                if(before!=page)menuLock=Mathf.Max(menuLock,.18f);
                return;
            }
            if(esc || (click && PauseRect.Contains(CursorPoint))) {Pause(true);return;}
            if(ready>0)
            {
                ready=Mathf.Max(0,ready-Time.unscaledDeltaTime);
                if(ready==0){if(clock==0)sound.Play(run,endless,demo);else sound.Pause(false);}
                return;
            }
            if(click)key=Fork || SteeringReady ? ForkTouch(CursorPoint) : Trial.Touch(CursorPoint.x/Width);
            Tick(clock+Mathf.Min(.10f,Time.unscaledDeltaTime),key);
            DrawWorld();
        }

        static Key ReadKey()
        {
            if(Input.GetKeyDown(KeyCode.LeftArrow)||Input.GetKeyDown(KeyCode.A))return Key.Left;
            if(Input.GetKeyDown(KeyCode.RightArrow)||Input.GetKeyDown(KeyCode.D))return Key.Right;
            if(Input.GetKeyDown(KeyCode.DownArrow)||Input.GetKeyDown(KeyCode.UpArrow)||
                Input.GetKeyDown(KeyCode.W)||Input.GetKeyDown(KeyCode.S))return Key.Center;
            return Key.None;
        }

        void Tick(float now,Key key)
        {
            if(!Playing)return;
            bool couldSteer=SteeringReady;
            float old=clock;
            clock=now;
            sound.Sync(clock,run.Risk);
            // A dropped frame may straddle the final deadline. Resolve in the old
            // coordinate system before advancing. Keep a whole passage behind us.
            while(next<chart.Gates.Length && Local>chart.Gates[next].Deadline)
            {
                if(ClearDevice(chart.Gates[next]))continue;
                Resolve(chart.Gates[next],Key.None);
                if(!Playing)return;
            }
            if(endless && Local>=48)LoadChart(chart.First+3);
            if(Heist && forks<3 && now>=Crossing)
            {
                chosen=LaneChoice;
                run.Choose(forks,chosen);
                string note=Expedition.GiftName(run.Gifts[forks])+"   /   "+Expedition.SkillHint(run.Gifts[forks]);
                if(forks==2)note=Expedition.GodName(run.God)+" 각성   ·   "+note;
                if(forks==1)run.GiveRelic(chosen);
                sound.Choice(run.Gifts[forks]);
                forks++;
                TreasureBurst(chosen,chosen!=0);
                Hint(note,1.3f);
                chosen=0;
                LoadChart(0);
            }
            // A fresh press after the last trap can be buffered until the road opens.
            // Its own dodge must never decide the route, even when the key is held.
            if(Fork || (couldSteer && SteeringReady))
            {
                if(key!=Key.None)chosen=(int)key-1;
                key=Key.None;
            }
            lane=Mathf.MoveTowards(lane,Fork ? chosen-1:0,(now-old)*(Fork ? 2.8f : 1.8f));
            if(!endless && !demo && old<Pickup && now>=Pickup)
            {
                run.RecoverCore();
                Hint("공명핵 회수   ·   "+run.LastEffect,1.2f);
                sound.Core();
                TreasureBurst(1,true);
            }
            if(next<chart.Gates.Length)
            {
                var g=chart.Gates[next];
                bool automatic=run.WillBreak(g,chart.Leads(next));
                if(!automatic && warned!=next && Local>=g.Warning-.38f)
                {
                    warned=next;
                    sound.Warn(g.Answer,g.Center-Local,Expedition.Offbeat(g));
                }
                if(automatic)ClearDevice(g);
                else if(key!=Key.None)
                {
                    if(Local>=g.Start) Resolve(g,key);
                    else Animate(key,Local>=g.Start-.55f?g.Pattern.AvoidanceType:Move.None,false);
                }
            }
            else if(key!=Key.None)Animate(key,Move.None,false);
            if(workshop && clock>=WorkshopSeconds)Finish(true);
            else if(!endless && clock>=(demo?24:Trial.Duration))Finish(demo||run.RecoveredCore);
        }

        void Resolve(Gate g,Key key)
        {
            var r=judge.Decide(g,key,Local-g.Center);
            bool doubleDodge=g.SecondStrike && firstEvaded && r!=Result.Miss;
            if(g.SecondStrike)volleysSeen++;
            if(doubleDodge)volleysCleared++;
            firstEvaded=chart.Leads(next) && r!=Result.Miss;
            int hpBefore=run.Hp;
            int serial=run.SkillSerial;
            run.Resolve(r,chart.Difficulty[next],Heist,g,Local-g.Center);
            if(run.SkillSerial!=serial)ShowPower(key);
            if(Heist)
            {
                int chapter=Mathf.Min(3,(int)(g.Center/12));
                if(r!=Result.Miss)run.ChapterHits[chapter]++;
                else if(!run.Parried)run.ChapterMisses[chapter]++;
                run.ChapterPoints[chapter]+=run.LastAward;
                if(run.LastGold>0)
                {
                    TreasureBurst(1,run.LastGold>20);
                    if(run.LastGold-run.ExtraGold>20 && !run.LinkFired)sound.Resonance();
                }
            }
            next++;
            if(run.Parried)
            {
                Hint(run.CounterReady?"방패 반격":"방패로 막음",.58f);
                ResetImpact();
                Animate(key,g.Pattern.AvoidanceType,false);
                sound.Resonance();
                return;
            }
            sound.Judge(r);
            if(run.LinkFired)
            {
                linkAt=clock;
                linkPayout=run.LinkBonus;
                linkStyle=run.Style;
                sound.Solo(run.LeadGift);
            }
            string note=r!=Result.Miss?run.LastEffect:key==Key.None?"놓침":key!=g.Answer?"방향 실수":Local<g.Center?"너무 일러요":"너무 늦어요";
            if(workshop && r!=Result.Miss)note=r==Result.Success?"정확":"Good";
            if(r==Result.Miss && run.ShieldedHit)note+="   ·   모래 방패로 체력 보호";
            if(run.SeasonBonus>0)note+="   ·   맥박 +"+run.SeasonBonus+" 포함";
            if(r==Result.Miss && run.Hp<hpBefore)RecordImpact(g,note,hpBefore-run.Hp);
            else ResetImpact();
            if(run.LastGold>0)note+=(run.LastGold-run.ExtraGold>20?"    공명!  황금 +":"    황금 +")+run.LastGold;
            if(doubleDodge)note="연속 회피!   "+note;
            Hint(note,run.LastGold>20?.88f:.65f);
            Animate(key,g.Pattern.AvoidanceType,r==Result.Miss);
            if(run.Hp==0)Finish(false);
        }
        void Animate(Key key,Move action,bool fail)
        {
            // A mistimed press still performs the requested action. Reserve the
            // forward stumble for an unattended hazard, never for a directional tap.
            moveAt=clock;missed=fail && key==Key.None;
            direction=key==Key.Left?-1:key==Key.Right?1:0;
            pose=direction!=0?Move.Twist:action==Move.Slide?Move.Slide:Move.Jump;
        }
        void DrawWorld()
        {
            hall.CorePickup(!demo&&!endless?clock:-1);
            // See the next fork beyond the last trap. It cannot take an input until that
            // trap's deadline has passed. Keep the previous threshold behind the runner.
            float ahead=clock%Trial.Passage;
            bool approach=Heist && forks<3 && ahead>=Trial.ForkSight && ahead<Trial.Commit;
            bool crossing=Heist && forks>0 && clock<Crossing-Trial.Passage+.42f;
            float mark=approach?Crossing:crossing?Crossing-Trial.Passage:-1;
            hall.ShowFork(mark,Fork?LaneChoice:-1,clock);
            if(Fork)hall.Preview(forks+1,LaneChoice,clock);
            hall.SetPressure(run.Risk,run.RecoveredCore);
            float t=Mathf.Clamp01((clock-moveAt)/.65f);
            hall.Power(run,clock,clock-powerAt,powerSide,next,Heist && forks==3?clock-(2*Trial.Passage+Trial.Commit):-1);
            hall.Draw(Local,true,t>=1?Move.None:pose,t,direction,t<1&&missed,lane,Recoil(),ReadCondition());
            hall.DressAvatar(run.God,run.GiftStage);
            DrawImpact();
            DrawTreasure(approach?mark:-1);
            hall.Song(linkStyle,clock-linkAt);
        }
        void Back()
        {
            if(page==Page.Swap){page=Page.Workshop;return;}
            if(workshop && page==Page.Result){Home();return;}
            switch(page)
            {
                case Page.Home:Application.Quit();break;
                case Page.Pause:Pause(false);break;
                case Page.Replace:case Page.Discard:page=Page.Save;break;
                case Page.Prep:page=Page.Slots;break;
                case Page.Details:page=Page.Result;break;
                case Page.Result:
                    if(writeFailed){Application.Quit();break;}
                    if(!endless||save.ClearResult())Home();
                    break;
                default:Home();break;
            }
        }
        void Prepare(int index)
        {
            slot=index;
            // Sensible defaults, editable on the same page. Browsing costs no use.
            var preview=save.Peek(slot,0);
            if(preview==null)return;
            plan=save.Plan(slot);
            alternative=0;
            periodChanged=false;
            extra=preview.Starter;
            relic=preview.Paths[1];
            page=Page.Prep;
        }
        void Choose(int i)
        {
            if(i==9){Back();return;}
            if(InWorkshopMenu || workshop){WorkshopChoice(i);return;}
            switch(page)
            {
                case Page.Home:
                    if(i==0)page=save.Pending?Page.Save:Page.Gift;
                    if(i==1&&HasSlot)page=Page.Slots;
                    if(i==2)page=Page.Workshop;
                    if(i==3)Begin(false,0,true);
                    if(i==4)save.SetSubtle(!save.Subtle);
                    break;
                case Page.Gift: Begin(false,i);break;
                case Page.Slots: if(save.Uses(i)>0)Prepare(i);break;
                case Page.Prep:
                    if(i==0)Begin(true,relic);
                    else if(i==1)extra=(extra+1)%3;
                    else if(i==2)relic=(relic+1)%3;
                    else if(i==3 && plan.Count>1)alternative=(alternative+1)%plan.Count;
                    break;
                case Page.Pause:
                    if(i==0)Pause(false);
                    else if(i==1){if(endless){Pause(false);Finish(false);}else Home();}
                    else Application.Quit();
                    break;
                case Page.Result:
                    if(writeFailed)
                    {
                        if(i==0)writeFailed=!(endless?save.FinishInfinite(run,clock,slot,retired,seed):save.FinishNormal(run));
                        break;
                    }
                    if(i==2){page=Page.Details;break;}
                    if(demo)Begin(false,0,true);
                    else if(endless)
                    {
                        if(i==0 && CanRetry)Begin(true,run.Relic);
                        else if(i==1&&save.ClearResult()){if(HasSlot)page=Page.Slots;else Home();}
                    }
                    else page=passed?Page.Save:Page.Gift;
                    break;
                case Page.Save:
                    if(i==3)page=Page.Discard;
                    else if(save.Uses(i)>0){slot=i;page=Page.Replace;}
                    else if(save.Store(i))Prepare(i);
                    break;
                case Page.Replace:if(save.Store(slot))Prepare(slot);break;
                case Page.Discard:if(save.Discard())Home();break;
            }
        }
    }
}
