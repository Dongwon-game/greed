using UnityEngine;
using Key=GreedLast.GreedLastRunChannel;
using Move=GreedLast.GreedLastAvoidanceType;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        // No extra action over a volley, a steering decision or an early input
        // window. Tap follows chart time, hold follows the player's key-down.
        const float ArtWindow=.135f, HoldTime=.30f;
        float artTarget,artPressed,artAt=-8,stealSide,powerAt=-10;
        bool artOpen,holdingArt;
        int artFlashKind;
        string artText;
        Key artKey,grabKey;

        void ResetArts()
        {
            artOpen=holdingArt=false;
            artAt=-8;
            powerAt=-10;
            hall.HideArts();
        }

        static Key HeldDodge()
        {
            if(Input.GetKey(KeyCode.LeftArrow)||Input.GetKey(KeyCode.A))return Key.Left;
            if(Input.GetKey(KeyCode.RightArrow)||Input.GetKey(KeyCode.D))return Key.Right;
            if(Input.GetKey(KeyCode.DownArrow)||Input.GetKey(KeyCode.UpArrow)||
               Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.S))return Key.Center;
            if(Input.touchCount>0)return Trial.Touch(Input.GetTouch(0).position.x/Screen.width);
            if(Input.GetMouseButton(0))return Trial.Touch(Input.mousePosition.x/Screen.width);
            return Key.None;
        }

        static Key Grab(Key dodge,Face hazard)=>dodge==Key.Left?Key.Right:
            dodge==Key.Right?Key.Left:hazard==Face.Floor?Key.Right:Key.Left;

        bool SpaceForArt(int i)
        {
            if(demo || run.Gifts[0]<0 || i<0 || i>=chart.Gates.Length || chart.Leads(i))return false;
            float when=chart.Origin+chart.Gates[i].Center;
            float end=when+Trial.Beat+ArtWindow;
            if(i+1<chart.Gates.Length && end+.12f>=chart.Origin+chart.Gates[i+1].Start)return false;
            if(Heist)
            {
                if(forks<3 && (i+1>=chart.Gates.Length || chart.Origin+chart.Gates[i+1].Center>Crossing ||
                    end>=Crossing-Trial.Commit+Trial.ForkOpen))return false;
                if(when<Pickup && end>=Pickup || end>=Trial.Duration)return false;
            }
            return true;
        }

        void OpenArt(Gate gate,Key key)
        {
            if(!SpaceForArt(next-1))return;
            artTarget=chart.Origin+gate.Center+Trial.Beat;
            artPressed=clock;
            artKey=key;
            grabKey=Grab(key,gate.Side);
            holdingArt=run.Offers(0);
            artOpen=true;
        }

        void ArtFlash(int path,string value)
        {
            artFlashKind=path;
            artAt=clock;
            artText=value;
        }

        bool Respond(Key press,Key held)
        {
            if(!artOpen)return false;
            if(clock>artTarget+ArtWindow || Fork || SteeringReady ||
               next<chart.Gates.Length && Local>=chart.Gates[next].Start)
            {artOpen=false;return false;}
            holdingArt&=held==artKey;
            bool sustain=holdingArt && clock-artPressed>=HoldTime && clock>=artTarget-.30f;
            bool tap=press!=Key.None && Mathf.Abs(clock-artTarget)<=ArtWindow;
            if(!tap && !sustain)return false;
            int hand=tap?(press==artKey?1:press==grabKey?2:-1):0;
            artOpen=false;
            if(!run.UseArt(hand))return false;
            Key side=hand==2?grabKey:artKey;
            ShowPower(side);
            ArtFlash(hand,run.ActionName);
            if(Heist && (run.FX&PowerFX.Gold)!=0)TreasureBurst(2,true);
            if((run.FX&PowerFX.Dash)!=0)Animate(side,Move.Twist,false);
            return tap;
        }

        void ShowPower(Key side)
        {
            stealSide=side==Key.Left?-1:1;
            powerAt=clock;
            sound.Power(run);
        }

        // Optional shot one beat before impact. It never takes the real
        // answer key. Only a flame launched by the paired opener clears its tail.
        float fireAt;
        bool FireAtDevice(Gate g,Key press)
        {
            if(run.FirePending && g.SecondStrike && clock>=fireAt && run.FinishFire(g))
            {
                hall.Shatter(next++,clock);
                sound.CancelDevice();
                ArtFlash(2,"불의 메아리   ·   연속 함정 파괴");
                return true;
            }
            if(!run.Marked || g.SecondStrike)return false;
            bool shot=!run.CounterReady;
            Key aim=Grab(g.Answer,g.Side);
            if(shot)
            {
                if(press!=aim || Mathf.Abs(Local-g.Warning)>ArtWindow)return false;
            }
            else if(Local<g.Warning)return false;
            if(!run.BreakDevice(g,shot,chart.Origin+g.Center,chart.Leads(next)))return false;
            if(run.FirePending)fireAt=clock+Trial.Beat;
            hall.Shatter(next,clock);
            next++;
            firstEvaded=artOpen=holdingArt=false;
            sound.CancelDevice();
            ShowPower(aim);
            ArtFlash(shot?2:0,run.ActionName+(shot && !workshop?
                (endless?"   점수 +":"   황금 +")+run.RaidAward:""));
            return true;
        }
    }
}
