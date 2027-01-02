using System;
using Key = GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Expedition
    {
        // Stable save IDs. Each family offers two alternatives per path.
        public const int GiftCount=24;
        public const int StakeCap=96;
        static readonly (string name,string effect)[] Catalog={
            ("숨결","체력 +1 · 만피 회피 +10 / 부상 Good +44"),("큰숨결","체력 +2"),
            ("울림","회피 +8 · Good 추가 +30"),("큰울림","회피 +16"),
            ("매의 눈","정확 +16 · 좌우 반전 +16"),("태양의 눈","정확 +12 · 3콤보마다 +36"),
            ("퍼펙트 스텝","정확 +12"),("퍼펙트 체인","3콤보부터 정확 +20"),
            ("엔드 포커스","방 후반 정확 +42"),("엣지 스텝","좌우 정확 +18"),
            ("바늘귀","오차 60ms 안 +20"),("황금 박자","3콤보마다 +64"),
            ("리스크 업","정확 +5 · 위험당 +5"),("리커버리","실수·Good 직후 정확 +68"),
            ("브레이크스루","연타 +20~52 / 무한 +24~64"),("라스트 찬스","방 후반 또는 반피 이하 +22"),
            ("한 끗","끝 0.1초 Good +100"),("벼랑 끝","판돈 축적 · 회피 +2 · 위험 3부터 +4"),
            ("비트 싱크","정박 정확 +14"),("리듬 플로우","엇박 다음 회피 +52"),
            ("모래 시계","중앙 정확과 다음 좌우 +62"),("에코 플로우","같은 박 연속 회피 +14"),
            ("오프비트","엇박 정확 +68"),("불의 메아리","연타 둘 다 정확 +60")
        };
        static readonly string[] Families={"기본","완벽회피","위험감수","리듬·사운드"};
        readonly Random draw;
        bool? previousOffbeat;
        bool afterMiss,previousExact;
        Key previousAnswer;
        public int GiftBonus {get;private set;}
        public string Trigger {get;private set;}="";
        public static int GiftPath(int id)=>(uint)id>=GiftCount?-1:id<6?id/2:id%3;
        public static string GiftName(int id)=>(uint)id<GiftCount?Catalog[id].name:"–";
        public static string GiftFamily(int id)=>Families[id/6];
        public static string GiftEffect(int id)=>Catalog[id].effect;
        static string GiftLabel(int id)=>GiftName(id)+"  "+GiftEffect(id);

        // Roll once per crossing, after the previous gift is committed. No
        // steering rerolls, no repeated offers and no changes to the chart RNG.
        void Deal(int slot)
        {
            for(int path=0;path<3;path++)
            {
                int total=0;
                for(int id=0;id<GiftCount;id++)
                {
                    if(GiftPath(id)!=path)continue;
                    int weight=id==1||id==3||id==5?2:4;
                    for(int j=0;j<slot;j++)
                    {
                        if(offers[j,path]==id){weight=0;break;}
                        if(Gifts[j]/6==id/6)weight+=slot+1;
                    }
                    if(weight==0)continue;
                    total+=weight;
                    if(draw.Next(total)<weight)offers[slot,path]=id;
                }
            }
        }

        // A syncopation is a property of the chart, never a reward for missing
        // a downbeat. Keep the original Success, Good and Miss windows intact.
        public static bool Offbeat(Gate gate)=>
            Math.Abs(gate.Center/Trial.Beat-Math.Round(gate.Center/Trial.Beat))>.1;

        // Only a real first dodge earns the second-strike benefit. A miss
        // resets previousAnswer, and a shattered opener bypasses judgement.
        bool CompletedPair(Gate gate)=>gate.SecondStrike && !brokenOpener && previousAnswer!=Key.None;

        int PairBonus(bool exact)
        {
            if(!exact)return infinite?24:20;
            if(!previousExact)return infinite?40:32;
            return infinite?64:52;
        }

        int AwardGifts(bool exact,Gate gate,float offset)
        {
            bool off=Offbeat(gate);
            bool lateRoom=gate.Center%Trial.Passage>=Trial.Passage/2;
            bool center=gate.Answer==Key.Center;
            bool reversal=previousAnswer==Key.Left && gate.Answer==Key.Right ||
                previousAnswer==Key.Right && gate.Answer==Key.Left;
            int count=0,mask=0;
            for(int slot=0;slot<Gifts.Length;slot++)
            {
                int id=Gifts[slot];
                int award=id switch
                {
                    0 when Hp==MaxHp => 10,
                    0 when !exact => 44,
                    2 when !exact => 30,
                    4 when exact && reversal => 16,
                    5 when exact && Combo%3==0 => 36,
                    6 when exact => 12,
                    7 when exact && Combo>=3 => 20,
                    8 when exact && lateRoom => 42,
                    9 when exact && !center => 18,
                    10 when exact && Math.Abs(offset)<=.06001f => 20,
                    11 when exact && Combo%3==0 => 64,
                    12 when exact => (1+Risk)*5,
                    13 when exact && (afterMiss || previousOffbeat.HasValue && !previousExact) => 68,
                    14 when CompletedPair(gate) => PairBonus(exact),
                    15 when lateRoom || Hp<=MaxHp/2 => 22,
                    16 when !exact && offset>=gate.Pattern.GoodWindowSeconds-.1f => 100,
                    // Most of the payout now stays at risk until cashed.
                    17 => Risk>=3 ? 4 : 2,
                    18 when exact && !off => 14,
                    19 when previousOffbeat==true => 52,
                    20 when (center ? exact : previousExact && previousAnswer==Key.Center) => 62,
                    21 when previousOffbeat==off => 14,
                    22 when exact && off => 68,
                    23 when exact && gate.SecondStrike && previousExact && !brokenOpener => 60,
                    _ => 0
                };
                if(award>0 || id==1 && Hp<MaxHp || id==2 || id==3 || exact && (id==4 || id==5))
                    mask|=1<<slot;
                if(award==0)continue;
                if(count++==0)Trigger=GiftName(id);
                GiftBonus+=award;
            }
            if(count>1)Trigger+=" 외 "+(count-1);
            previousOffbeat=off;
            brokenOpener=false;
            previousExact=exact;
            previousAnswer=gate.Answer;
            return mask;
        }

        void BreakGiftChain()
        {
            previousOffbeat=null;
            brokenOpener=false;
            previousExact=false;
            previousAnswer=Key.None;
        }
    }
}
