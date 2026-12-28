using System;
using Key = GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Expedition
    {
        // Two matching families set the challenge. Routes independently set its payoff.
        // No new random draws, altered judgement windows or changes to the saved IDs.
        public enum Link { None=-1, Lotus, Falcon, Furnace, Echo, Prism }
        public Link Style { get; private set; }=Link.None;
        public int FinishPath { get; private set; }=-1;
        public int Charge { get; private set; }
        public int Directions { get; private set; }
        public int Bursts { get; private set; }
        public int LinkPoints { get; private set; }
        public int LinkGold { get; private set; }
        public int LinkBonus { get; private set; }
        public int ExtraGold { get; private set; }
        public bool Guard { get; private set; }
        public bool Repeat { get; private set; }
        public bool LinkFired { get; private set; }
        public int LeadGift { get; private set; }=-1;
        public int Peak { get; private set; }
        public Link PeakStyle { get; private set; }=Link.None;
        int steps,voices;
        bool? lastBeat;
        public int Need=>Style==Link.Echo?6:Style==Link.Prism?3:4;
        public static Link LinkOf(int a,int b,int c)
        {
            if(a<0 || b<0)return Link.None;
            int x=a/6,y=b/6,z=c<0?-1:c/6;
            return x==y || x==z?(Link)x:y==z?(Link)y:Link.Prism;
        }
        public static int PathOf(int a,int b,int c)
        {
            int x=GiftPath(a),y=GiftPath(b),z=GiftPath(c);
            return x==y || x==z?x:y==z?y:3;
        }
        public static string LinkName(Link kind)=>kind switch
        {
            Link.Lotus=>"연꽃의 숨",Link.Falcon=>"매의 비상",Link.Furnace=>"태양 도박",
            Link.Echo=>"쌍북의 울림",Link.Prism=>"세 갈래 빛",_=>"두 번째 기프트로 합주 시작"
        };
        public static string Challenge(Link kind)=>kind switch
        {
            Link.Lotus=>"4회 연속 회피 · Good도 가능",
            Link.Falcon=>"정확 4칸 · Good이면 한 칸 감소",
            Link.Furnace=>"세 번 피하고 네 번째에 정확",
            Link.Echo=>"6칸 · 박이 바뀌거나 연타 끝이면 2칸",
            Link.Prism=>"좌·중·우를 모으거나 6회 연속 회피",
            _=>""
        };
        public static string Payoff(int path,bool night)=>path switch
        {
            0=>"다음 Good 콤보 보호",
            1=>"다음 회피에 메아리 +44점",
            2=>night?"다음 정확 +64점":"황금 +36 · 탈출하면 두 배",
            _=>"함께 울린 기프트마다 +16점"
        };

        void EquipLink()
        {
            Style=LinkOf(Gifts[0],Gifts[1],Gifts[2]);
            FinishPath=PathOf(Gifts[0],Gifts[1],Gifts[2]);
            // Keep the phrase under way across a fork, including the directions
            // already played if the last choice completes a mixed build.
            Charge=Style==Link.Prism ? Bits(Directions) : Math.Min(Charge,Need-1);
        }

        static int Bits(int x)=>(x&1)+((x>>1)&1)+((x>>2)&1);
        void ResetPhrase()
        {
            steps=Charge=Directions=voices=0;
            lastBeat=null;
        }
        void InterruptLink()
        {
            ResetPhrase();
            Guard=Repeat=wager=false;
        }
        bool wager;
        public bool Wager=>wager;

        void PlayLink(bool exact,Gate gate,int active,bool heist)
        {
            if(Style==Link.None)return;
            if(!exact && Guard)
            {
                // A knot already keeps the combo. Pay the overlap as a small echo.
                if(Relic==1 || Combo==0)LinkBonus+=28;
                Guard=false;
            }
            if(Repeat)LinkBonus+=44;
            if(wager && exact)LinkBonus+=64;
            Repeat=wager=false;

            steps++;
            Directions|=gate.Answer==Key.Left?1:gate.Answer==Key.Right?4:2;
            bool off=Offbeat(gate);
            voices=Math.Max(voices,Bits(active));
            switch(Style)
            {
                case Link.Lotus:Charge++;break;
                case Link.Falcon:Charge=Math.Max(0,Charge+(exact?1:-1));break;
                case Link.Furnace:if(Charge<3 || exact)Charge++;break;
                case Link.Echo:Charge+=gate.SecondStrike || lastBeat.HasValue && off!=lastBeat.Value?2:1;break;
                case Link.Prism:Charge=steps>=6?3:Bits(Directions);break;
            }
            lastBeat=off;
            if(Charge>=Need)
            {
                LinkFired=true;
                Bursts++;
                // Rotate the solo between actual contributors. Passive builds
                // with no bonus on this gate take turns in acquisition order.
                int slots=Gifts[2]<0?2:3;
                for(int j=0;j<slots;j++)
                {
                    int slot=(Bursts-1+j)%slots;
                    if(active!=0 && (active&(1<<slot))==0)continue;
                    LeadGift=Gifts[slot];
                    break;
                }
                int reward=Style switch
                {
                    Link.Lotus=>64, Link.Falcon=>104, Link.Furnace=>92,
                    Link.Echo=>98, _=>Directions==7?98:62
                };
                reward+=voices*8;
                if(FinishPath==0)Guard=true;
                else if(FinishPath==1)Repeat=true;
                else if(FinishPath==2)
                {
                    if(heist && !infinite)ExtraGold=36;
                    else if(infinite)wager=true;
                }
                else reward+=voices*16;
                LinkBonus+=reward;
                if(reward>Peak){Peak=reward;PeakStyle=Style;}
                ResetPhrase();
            }
            LinkPoints+=LinkBonus;
            LinkGold+=ExtraGold;
        }
    }
}
