using System.Collections.Generic;
using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        // One reusable dynamic mesh for the gift kit. Distinct clocks keep the
        // second stroke of a flame from cancelling a dash or a ward's recoil.
        readonly List<float> brokenBeats=new List<float>();
        bool[] broken=System.Array.Empty<bool>();
        float smashAt=-10,smashBeat;
        Face smashFace;
        float powerNow,gestureSide=1,lastAccent=-10,dashAt=-10,burstAt=-10,flameAt=-10,
            guardAt=-10,counterAt=-10,echoAt=-10,goldAt=-10,sightAt=-10,waveAt=-10,healAt=-10;
        bool ward,primed,bakePose;
        Divinity patron;
        int giftStage;
        float castSide;
        float revealAge=-1;
        Divinity revealGod;
        PowerFX dashStyle;
        internal int MarkedGate { get; private set; }=-1;
        int vision,stake,focusGate;
        Mesh strokes,poseInk;
        Transform brush;
        readonly Transform[] twins=new Transform[2];
        internal bool PowerVisible=>brush && brush.gameObject.activeSelf;
        internal float DashTravel=>.50f*Envelope(powerNow-dashAt,.17f,.54f);

        // Absolute chart beats survive the three-room roll in endless mode.
        // A destroyed first strike never disables the second in a pair.
        void RestoreBreaks()
        {
            if(broken.Length<chart.Length)broken=new bool[chart.Length];
            for(int i=brokenBeats.Count-1;i>=0;i--)
                if(brokenBeats[i]<route.Origin)brokenBeats.RemoveAt(i);
            for(int i=0;i<chart.Length;i++)
                broken[i]=brokenBeats.Contains(route.Origin+chart[i].Center);
        }

        public void Shatter(int i,float now)
        {
            if((uint)i>=chart.Length || broken[i])return;
            smashAt=now;
            smashBeat=route.Origin+chart[i].Center;
            smashFace=chart[i].Side;
            brokenBeats.Add(smashBeat);
            broken[i]=true;
            hazards[i].gameObject.SetActive(false);
            strikes[i].gameObject.SetActive(false);
            if(HallAt(chart[i])==Hall.Sun)wheels[wheelIndex[i]].gameObject.SetActive(false);
        }

        internal bool Shattered(int i)=>(uint)i<chart.Length && broken[i] &&
            !hazards[i].gameObject.activeSelf && !strikes[i].gameObject.activeSelf &&
            (HallAt(chart[i])!=Hall.Sun || !wheels[wheelIndex[i]].gameObject.activeSelf);

        public void HideArts()
        {
            if(PowerVisible)brush.gameObject.SetActive(false);
            foreach(var t in twins)if(t && t.gameObject.activeSelf)t.gameObject.SetActive(false);
            powerNow=0;
            smashAt=lastAccent=dashAt=burstAt=flameAt=guardAt=counterAt=echoAt=goldAt=sightAt=waveAt=healAt=-10;
            ward=primed=bakePose=false;
            patron=Divinity.None;
            revealAge=-1;
            giftStage=0;
            MarkedGate=-1;
            vision=stake=0;
            brokenBeats.Clear();
        }

        // Called before Draw with the same simulation time as the course. A
        // repeated render, pause, or read of the same event does not retrigger.
        public void Power(Expedition run,float now,float since,float side,int next=0,float coronation=-1)
        {
            revealAge=coronation-.35f;
            revealGod=run.God;
            powerNow=now;
            ward=run.Barrier;
            primed=run.EchoArmed;
            // A full charge can wait for a pair. Only mark an actual clear.
            MarkedGate=(uint)next<chart.Length && run.WillBreak(chart[next],route.Leads(next))?next:-1;
            focusGate=next;
            vision=run.Vision;
            stake=run.Stake;
            float at=now-since;
            if(since<0 || since>.8f || Mathf.Abs(lastAccent-at)<.001f || run.FX==PowerFX.None)return;
            lastAccent=at;
            // Keep a cast's silhouette and facing through the end of its follow-through.
            patron=run.God;
            giftStage=run.GiftStage;
            castSide=side<0?-1:1;
            var fx=run.FX;
            if((fx&PowerFX.Dash)!=0)
            {
                // Keep the activated gift readable through the whole stride.
                // The wide sun ring belongs to a separate burst or shatter.
                if(at-dashAt>.48f){dashAt=at;dashStyle=fx;}
            }
            else if((fx&PowerFX.Sun)!=0)burstAt=at;
            // The fire instrument also enters one full beat after the cast.
            if((fx&PowerFX.Flame)!=0)flameAt=at+Trial.Beat;
            if((fx&PowerFX.Ward)!=0)guardAt=at;
            if((fx&PowerFX.Counter)!=0)counterAt=at;
            if((fx&PowerFX.Echo)!=0){echoAt=at;bakePose=true;}
            if((fx&PowerFX.Gold)!=0){goldAt=at;gestureSide=side<0?-1:1;}
            if((fx&PowerFX.Sight)!=0)sightAt=at;
            if((fx&PowerFX.Pulse)!=0)waveAt=at;
            if((fx&PowerFX.Heal)!=0)healAt=at;
        }

        static float Envelope(float age,float peak,float duration)
        {
            if(age<=0 || age>=duration)return 0;
            float t=age<peak?age/peak:(duration-age)/(duration-peak);
            return Mathf.SmoothStep(0,1,t);
        }

        // The twins are small silhouettes cast from the actual dodge. Cache
        // one snapshot per cast and let both copies peel away from the runner.
        void Phantoms(Vector3 foot,float age)
        {
            if(bakePose)
            {
                bakePose=false;
                if(!poseInk)
                {
                    poseInk=Bake("Reflected runner");
                    for(int i=0;i<2;i++)twins[i]=Item("Mirror",poseInk);
                }
                runner.CaptureEcho(poseInk);
                poseInk.GetVertices(vertices);
                foreach(var p in vertices)
                    colors.Add(p.y>1.38f?Gilt:p.y>.94f?Verdigris:p.y>.71f?Vermilion:Sumi);
                poseInk.SetColors(colors);
                vertices.Clear();colors.Clear();
            }
            if(!poseInk)return;
            float show=Envelope(age,.16f,.54f);
            for(int i=0;i<2;i++)
            {
                var item=twins[i];
                if(item.gameObject.activeSelf!=(show>0))item.gameObject.SetActive(show>0);
                if(show<=0)continue;
                float s=i*2-1;
                item.localPosition=foot+new Vector3(s*(.36f+1.10f*age),.08f+age*.26f,.47f-.28f*age);
                item.localScale=new Vector3(.66f*s,.66f,.66f)*show;
            }
        }

        void DrawPowers(float local)
        {
            if(!brush)
            {
                strokes=Bake("Gift strokes");
                strokes.MarkDynamic();
                brush=Item(strokes.name,strokes);
            }
            var foot=runner.MotionOffset;
            Phantoms(foot,powerNow-echoAt);
            var floor=new Vector3(foot.x,.10f,foot.z);
            // Keeping the guard near the runner works for both a crouch and
            // a jump. Radial strokes always stay anchored to the road surface.
            var body=foot+runner.Pelvis;
            float dash=DashTravel*2;
            if(dash>0)FalconRush(body,dash);
            if(powerNow-burstAt<.58f)Sunburst(floor,powerNow-burstAt);
            if(powerNow-flameAt<.63f)FireWake(floor,powerNow-flameAt);
            if(ward || powerNow-guardAt<.46f)LotusWard(body,powerNow-guardAt);
            if(powerNow-counterAt<.57f)Riposte(floor,powerNow-counterAt);
            if(powerNow-echoAt<.56f || primed)EchoTrace(body,powerNow-echoAt);
            if(powerNow-goldAt<.66f || stake>0)WagerTrail(body,powerNow-goldAt);
            if(powerNow-waveAt<.69f)BeatWaves(floor,powerNow-waveAt);
            if(powerNow-healAt<.74f)LifeSigns(body,powerNow-healAt);
            if(MarkedGate>=0 || vision>0 || powerNow-sightAt<.46f)Sight(local,body,powerNow-sightAt);
            if(powerNow-smashAt<.51f)BrokenTeeth(powerNow-smashAt);
            // Unfurl once as the final gate recedes. No artificial cast, hit,
            // score, sound or input event. Normal casts take precedence.
            if(patron!=Divinity.None && giftStage>0 && powerNow-lastAccent<.65f)
                Invocation(floor,body,powerNow-lastAccent,patron,giftStage,castSide);
            else if(revealAge>=0 && revealAge<.94f && revealGod!=Divinity.None)
                Invocation(floor,body,revealAge*(.65f/.94f),revealGod,3,1);
            bool visible=vertices.Count!=0;
            if(PowerVisible!=visible)brush.gameObject.SetActive(visible);
            if(!visible)return;
            strokes.Clear();
            strokes.SetVertices(vertices);
            strokes.SetColors(colors);
            strokes.SetTriangles(indices,0);
            vertices.Clear();colors.Clear();indices.Clear();
        }
    }
}
