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
        float artTarget,artPressed,artAt=-8,stealSide;
        bool artOpen,holdingArt;
        int artFlashKind;
        string artText;
        Key artKey,grabKey;

        void ResetArts()
        {
            artOpen=holdingArt=false;
            artAt=-8;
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
            return run.ShieldAvailable || run.Level(1)>0 || run.Level(2)>0;
        }

        void OpenArt(Gate gate,Key key)
        {
            if(!SpaceForArt(next-1))return;
            artTarget=chart.Origin+gate.Center+Trial.Beat;
            artPressed=clock;
            artKey=key;
            grabKey=Grab(key,gate.Side);
            holdingArt=run.ShieldAvailable;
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
            int path=tap?(press==artKey?1:press==grabKey?2:-1):0;
            artOpen=false;
            if(path<0 || !run.UseArt(path))return false;
            stealSide=grabKey==Key.Left?-1:1;
            if(path==0)ArtFlash(0,run.Barrier?"방패 완성   ·   한 번 방어":"방패   1 / 2");
            if(path==1)ArtFlash(1,"메아리   ·   다음 회피 강화");
            if(path==2)
            {
                string doubled=run.EchoPoints>0?"메아리 ×2   ":"";
                ArtFlash(2,doubled+(endless?"약탈 +"+run.RaidAward+"점":"황금 +"+run.RaidAward+"   ·   탈출하면 두 배"));
                if(Heist)TreasureBurst(2,true);
                Animate(press,Move.Twist,false);
            }
            sound.Art(run.ArtGift);
            return tap;
        }
    }

    internal sealed partial class ChamberAudio
    {
        public void Art(int id)
        {
            if(Live && (uint)id<giftCues.Length)reward.PlayOneShot(giftCues[id],.40f);
        }
    }
}
