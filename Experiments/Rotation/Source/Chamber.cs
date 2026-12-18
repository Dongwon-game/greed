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
        enum Page { Home, Gift, Slots, Prep, Play, Pause, Result, Save, Replace, Discard }
        Page page;
        Judge judge;
        Gallery hall;
        ChamberAudio sound;
        ChamberSave save;
        Course chart;
        Expedition run;
        bool endless, demo, passed, missed;
        int seed, slot, chosen, next, warned, forks;
        float clock, lane, flashUntil, moveAt, direction;
        string flash="", check;
        Move pose;
        float Local => clock-chart.Origin;
        bool Fork => !endless&&!demo && forks<3 && clock>=forks*12+Trial.ForkOpen && clock<forks*12+Trial.Commit;
        bool Playing => page==Page.Play;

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
                Home();
                if(check!=null) StartCoroutine(Verify());
            }
            catch(Exception e) { Debug.LogException(e);Application.Quit(2); }
        }

        void Home()
        {
            sound.Stop();
            page=Page.Home;
            run=new Expedition(1);
            endless=demo=false;
            clock=0;lane=0;next=0;forks=0;moveAt=-1;pose=Move.None;
            LoadChart(0);
            hall.ShowFork(-1,-1);
            hall.Draw(0,false,Move.None,1,0,false,0);
        }

        void LoadChart(int first)
        {
            chart=new Course(judge.Sources,seed,run,endless,save.Subtle,first,demo);
            hall.DistanceOffset=chart.Origin*Trial.Speed;
            hall.Reset(chart.Faces,chart.Gates);
            next=0;
            while(next<chart.Gates.Length && chart.Gates[next].Deadline<Local) next++;
            warned=-1;
        }

        void Begin(bool infinite,int pick,bool lesson=false)
        {
            int roll=Guid.NewGuid().GetHashCode()&int.MaxValue;
            var candidate=infinite ? save.Take(slot,roll) : new Expedition(roll,lesson?9:6);
            if(candidate==null)return;
            seed=roll;run=candidate;
            if(infinite) run.GiveRelic(pick); else run.StartGift(pick);
            endless=infinite;demo=lesson;
            clock=0;forks=0;chosen=0;lane=0;moveAt=-2;pose=Move.None;
            passed=missed=false;
            page=Page.Play;
            LoadChart(0);
            hall.ShowFork(-1,-1);
            sound.Play();
            Hint(demo?(save.Subtle?"다음 회랑에서 왼벽이 바닥이 됩니다":"같은 네 장치를 평지에서 반복합니다"):run.LastEffect,1.1f);
            DrawWorld();
        }

        void Hint(string text,float seconds) {flash=text;flashUntil=clock+seconds;}
        void Finish(bool win)
        {
            if(!Playing)return;
            passed=win;
            sound.Stop();
            page=Page.Result;
            if(endless)save.Record(run.Score);
            else if(win&&!demo)save.Offer(run);
        }
        void Pause(bool pause)
        {
            page=pause ? Page.Pause : Page.Play;
            sound.Pause(pause);
        }
        void OnApplicationFocus(bool active) {if(check==null && !active && Playing)Pause(true);}
        void OnDestroy() {sound?.Dispose();hall?.Dispose();}

        void Update()
        {
            if(check!=null || hall==null)return;
            bool esc=Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.P);
            bool enter=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter);
            Key key=ReadKey();
            bool click=Input.GetMouseButtonDown(0);
            if(Input.touchCount>0)click=Input.GetTouch(0).phase==TouchPhase.Began;
            if(!Playing)
            {
                if(esc)Back();
                else if(enter)Choose(0);
                else if(click)Click();
                else if(key!=Key.None && (page==Page.Gift||page==Page.Prep||page==Page.Slots||page==Page.Save))
                    Choose((int)key-1);
                return;
            }
            if(esc || (click && PauseRect.Contains(CursorPoint))) {Pause(true);return;}
            if(click)key=Trial.Touch(CursorPoint.x/Width);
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
            float old=clock;
            clock=now;
            sound.Sync(clock,run.Risk);
            if(endless && Local>=48)LoadChart(chart.First+4);
            if(!endless&&!demo && forks<3 && now>=forks*12+Trial.Commit)
            {
                run.Choose(forks,chosen);
                string note=run.LastEffect;
                if(forks==1){run.GiveRelic(chosen);note+="   /   "+run.LastEffect;}
                forks++;
                sound.Choice(chosen);
                Hint(note,1.4f);
                chosen=0;
                LoadChart(0);
            }
            if(Fork)
            {
                if(key!=Key.None)chosen=(int)key-1;
                key=Key.None;
            }
            lane=Mathf.MoveTowards(lane,Fork ? chosen-1:0,(now-old)*3.8f);
            if(!endless && !demo && old<47 && now>=47) {Hint("공명핵 회수   ·   탈출하세요",1.8f);sound.Choice(2);}
            if(next<chart.Gates.Length)
            {
                var g=chart.Gates[next];
                if(warned!=next && Local>=g.Start)
                {
                    warned=next;
                    sound.Warn(g.Answer,Mathf.Max(0,g.Center-Local));
                }
                if(Local>g.Deadline)Resolve(g,Key.None);
                else if(key!=Key.None && Local>=g.Start) Resolve(g,key);
                else if(key!=Key.None) Animate(key,Move.None,false);
            }
            if(!endless && clock>=(demo?24:Trial.Duration))Finish(true);
        }

        void Resolve(Gate g,Key key)
        {
            var r=judge.Decide(g,key,Local-g.Center);
            run.Resolve(r,chart.Difficulty[next]);
            next++;
            sound.Judge(r);
            string note=r!=Result.Miss?run.LastEffect:key==Key.None?"놓침":key!=g.Answer?"방향 실수":Local<g.Center?"너무 일러요":"너무 늦어요";
            Hint(note,.6f);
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
            hall.ShowFork(Fork?forks*12+Trial.Commit:-1,chosen);
            float t=Mathf.Clamp01((clock-moveAt)/.65f);
            hall.Draw(Local,true,t>=1?Move.None:pose,t,direction,t<1&&missed,lane);
        }
        void Back()
        {
            switch(page)
            {
                case Page.Home:Application.Quit();break;
                case Page.Pause:Pause(false);break;
                case Page.Replace:case Page.Discard:page=Page.Save;break;
                case Page.Prep:page=Page.Slots;break;
                default:Home();break;
            }
        }
        void Choose(int i)
        {
            if(i==9){Back();return;}
            switch(page)
            {
                case Page.Home:
                    if(i==0)page=save.Pending?Page.Save:Page.Gift;
                    if(i==1)page=Page.Slots;
                    if(i==2)Begin(false,0,true);
                    if(i==3)save.SetSubtle(!save.Subtle);
                    break;
                case Page.Gift: Begin(false,i);break;
                case Page.Slots: if(save.Uses(i)>0){slot=i;page=Page.Prep;}break;
                case Page.Prep:Begin(true,i);break;
                case Page.Pause:
                    if(i==0)Pause(false);
                    else if(i==1){if(endless){Pause(false);Finish(false);}else Home();}
                    else Application.Quit();
                    break;
                case Page.Result:
                    if(demo)Begin(false,0,true);
                    else if(endless)
                    {
                        if(i==0 && save.Uses(slot)>0)Begin(true,run.Relic);
                        else page=Page.Slots;
                    }
                    else page=passed?Page.Save:Page.Gift;
                    break;
                case Page.Save:
                    if(i==3)page=Page.Discard;
                    else if(save.Uses(i)>0){slot=i;page=Page.Replace;}
                    else if(save.Store(i)){slot=i;page=Page.Prep;}
                    break;
                case Page.Replace:if(save.Store(slot))page=Page.Prep;break;
                case Page.Discard:if(save.Discard())Home();break;
            }
        }
    }
}
