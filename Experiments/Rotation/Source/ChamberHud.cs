using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using Key = GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        Font font;
        Canvas overlay;
        readonly List<Graphic> widgets=new List<Graphic>();
        int used;
        static readonly Color ink=new Color(.085f,.042f,.137f,.94f), gold=Gallery.Hex(0xffcc69),
            cream=Gallery.Hex(0xfff1d6), dim=Gallery.Hex(0xd1bad6), mint=Gallery.Hex(0x63eed7),
            coral=Gallery.Hex(0xff866a), plum=Gallery.Hex(0x422041);
        static readonly Color[] colors={mint,gold,coral};
        static readonly string[] routes={"안정","변주","탐욕"};
        static readonly string[] keys={"←","↓","→"};
        float Scale=>Mathf.Min(Screen.height/720f,Screen.width/920f);
        float Width=>Screen.width/Scale;
        float H=>Screen.height/Scale;
        Vector2 CursorPoint
        {
            get
            {
                Vector2 p=Input.touchCount==0?(Vector2)Input.mousePosition:Input.GetTouch(0).position;
                return new Vector2(p.x,Screen.height-p.y)/Scale;
            }
        }
        Rect PauseRect=>new Rect(Width-144,21,122,46);
        Rect Button(int i)=>page==Page.Home?new Rect(54,H/2-72+i*55,414,48):new Rect(54,H/2-72+i*65,414,55);
        Rect ExitRect=>new Rect(54,H/2+209,414,48);
        float ForkSpacing=>Mathf.Min(Width*.28f,342);
        Key ForkTouch(Vector2 point)
        {
            // Taps on the outer edge of a plaque always steer toward that plaque.
            if(point.y<H-180)return Trial.Touch(point.x/Width);
            float x=point.x-Width*.5f;
            return x<-.5f*ForkSpacing ? Key.Left : x>.5f*ForkSpacing ? Key.Right : Key.Center;
        }
        void Click()
        {
            Vector2 p=CursorPoint;
            foreach(int i in MenuRows)
                if((InWorkshopMenu?WorkshopButton(i):i==9?ExitRect:Button(i)).Contains(p)){SelectRow(i);return;}
        }

        void InitHud()
        {
            var node=new GameObject("Interface",typeof(RectTransform),typeof(Canvas));
            node.transform.SetParent(transform,false);
            overlay=node.GetComponent<Canvas>();
            overlay.renderMode=RenderMode.ScreenSpaceCamera;
            overlay.worldCamera=hall.View;
            overlay.planeDistance=.11f;
            overlay.pixelPerfect=true;
        }
        T Widget<T>(Rect bounds,Color color) where T:Graphic
        {
            if(used==widgets.Count)widgets.Add(null);
            T item=widgets[used] as T;
            if(!item)
            {
                if(widgets[used])
                {
                    widgets[used].gameObject.SetActive(false);
                    widgets[used].transform.SetAsLastSibling();
                    Destroy(widgets[used].gameObject);
                }
                var node=new GameObject(typeof(T).Name,typeof(RectTransform),typeof(T));
                node.transform.SetParent(overlay.transform,false);
                node.transform.SetSiblingIndex(used);
                item=node.GetComponent<T>();
                item.raycastTarget=false;
                item.rectTransform.anchorMin=item.rectTransform.anchorMax=item.rectTransform.pivot=Vector2.up;
                widgets[used]=item;
            }
            if(item.transform.GetSiblingIndex()!=used)item.transform.SetSiblingIndex(used);
            used++;
            if(!item.gameObject.activeSelf)item.gameObject.SetActive(true);
            item.rectTransform.anchoredPosition=new Vector2(bounds.x,-bounds.y)*Scale;
            item.rectTransform.sizeDelta=bounds.size*Scale;
            item.color=color;
            return item;
        }
        void Box(Rect rect,Color color)=>Widget<Image>(rect,color);
        void Plate(Rect rect,Color color)=>Widget<SunPlate>(rect,color);
        void Text(Rect rect,string value,int size,Color color,bool middle=false)
        {
            var label=Widget<UnityEngine.UI.Text>(rect,color);
            label.font=font;
            label.supportRichText=false;
            label.horizontalOverflow=HorizontalWrapMode.Overflow;
            label.verticalOverflow=VerticalWrapMode.Overflow;
            label.alignment=middle?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            label.fontSize=Mathf.RoundToInt(size*Scale);
            label.text=value;
            if(value.Length>15 && label.preferredWidth>rect.width*Scale)
                label.fontSize=Mathf.Max(10,Mathf.FloorToInt(label.fontSize*rect.width*Scale/label.preferredWidth));
        }
        void Row(int i,string value,Color color)
        {
            Rect r=i==9?ExitRect:Button(i);
            bool enabled=RowEnabled(i);
            bool active=i==focused;
            Color accent=enabled?color:dim;
            Plate(r,active?accent:enabled&&r.Contains(CursorPoint)?Color.Lerp(plum,accent,.18f):plum);
            Box(new Rect(r.x,r.y,5,r.height*.74f),accent);
            if(active)Box(new Rect(r.x-13,r.y+9,5,r.height-18),accent);
            Text(new Rect(r.x+16,r.y,r.width-20,r.height),value,value.Length>24?17:20,active?ink:accent);
        }
        void LateUpdate()
        {
            if(!overlay||chart==null)return;
            // Compose the menu against the right half of the road. No camera travel in play.
            var view=hall.View.transform;
            Vector3 local=view.localPosition;
            local.x=!Playing && page!=Page.Pause ? -1.16f : 0f;
            view.localPosition=local;
            used=0;
            if(Playing)Hud();else Menu();
            for(int i=used;i<widgets.Count;i++)
                if(widgets[i].gameObject.activeSelf)widgets[i].gameObject.SetActive(false);
        }
        void Menu()
        {
            focused=FocusedRow;
            if(InWorkshopMenu){WorkshopMenu();return;}
            Box(new Rect(0,0,Width,H),new Color(.06f,.02f,.11f,page==Page.Home?.07f:.20f));
            Box(new Rect(0,0,516,H),ink);
            Box(new Rect(513,0,3,H),gold);
            float y=H/2;
            Text(new Rect(54,y-319,435,39),"G R E E D      /      피라미드의 심장",18,gold);
            string title="",detail="",back="돌아가기   ·   ESC";
            switch(page)
            {
                case Page.Home:
                    title="황금을 훔쳐라";
                    detail="황금을 지킬까, 칼날을 뚫고 두 배로 챙길까?\n일반 최고   "+save.NormalBest.ToString("N0")+"     /     무한 최고   "+save.Best.ToString("N0");
                    Row(0,save.Pending?"탈출한 조합 저장하기":"일반 런    /    60초",gold);
                    Row(1,HasSlot?"무한 도전    /    저장 조합":"무한 도전    ·    조합 저장 후 열림",mint);
                    Row(2,"기프트 비교    /    24종 자유 조합",coral);
                    Row(3,"지형 체험    /    24초",cream);
                    Row(4,"벽면 전환    /    "+(save.Subtle?"켜짐":"꺼짐")+"     ·     변경",dim);
                    if(FirstSteps)FirstStepsPanel(y);
                    back="게임 종료   ·   ESC";
                    break;
                case Page.Gift:
                    title="첫 기프트";
                    detail="옆은 반대로, 점프와 숙이기는 ↑ 또는 ↓\n낮은 북에 정박   ·   따닥이 들리면 북과 북 사이";
                    for(int i=0;i<3;i++)Row(i,keys[i]+"    "+Expedition.StarterName(i),colors[i]);
                    Text(Button(3),"갈림길에서 회피 뒤에 쓸 기술과 악기를 얻어요",17,gold);
                    break;
                case Page.Slots:case Page.Save:
                    bool store=page==Page.Save;
                    title=store?"조합 보관":"무한 도전";
                    detail=store?save.PendingName+"\n한 칸에 저장하면 두 번 도전할 수 있어요.":"저장한 조합과 함께 끝없이 달리세요.\n일반 런에서 탈출하면 조합을 얻습니다.";
                    for(int i=0;i<3;i++)
                    {
                        string warning=!store && save.Restricted(i)?"대체 필요   ":"";
                        Row(i,$"S{i+1}   {warning}{save.Describe(i)}    {save.Uses(i)}회",colors[i]);
                    }
                    if(store)Row(3,"이번 조합 버리기",dim);
                    break;
                case Page.Prep:
                    title="무한 도전";
                    bool refresh=plan.Rules!=save.Rules;
                    string reason=plan.Duplicate?"중복 기프트":"이번 기간 제한 조합";
                    detail=save.Describe(slot)+"\n"+(refresh?"기간이 바뀌었어요. 새 조건을 확인하세요.":
                        plan.Count==0?reason+"   ·   대체 불가, 도전권 유지":
                        plan.Replaced?reason+"   ·   원본 유지, 오른쪽 조합으로 출전":
                        periodChanged?"새 기간 적용   ·   조건 확인 후 출발하세요.":"선택을 바꿔도 도전권은 그대로예요.");
                    Row(0,refresh?"새 기간 확인   ·   도전권 유지":plan.Count==0?"이번 기간 출전 불가":
                        (plan.Replaced?"대체 조합으로 출발":"출발")+"   ·   1회 사용   /   남은 "+save.Uses(slot)+"회",gold);
                    Row(1,"←   기프트 변경    "+Expedition.StarterName(extra),mint);
                    Row(2,"→   유물 변경    "+Expedition.RelicName(relic),cream);
                    if(plan.Count>1)Row(3,$"↓   대체 조합 변경    {alternative+1} / {plan.Count}",dim);
                    break;
                case Page.Pause:
                    title="잠시 멈춤";
                    detail=workshop?WorkshopSummary:run.BuildName+"\n"+Expedition.StarterName(run.Starter)+"   /   "+Expedition.RelicName(run.Relic);
                    Row(0,"계속 달리기",gold);
                    Row(1,workshop?"멈추고 기프트 바꾸기":endless?(clock==0?"도전 포기   ·   1회 사용됨":"기록 정산"):"입구로 돌아가기",cream);
                    Row(2,"게임 종료",dim);
                    back="계속 달리기   ·   ESC";
                    break;
                case Page.Result:
                    if(workshop)
                    {
                        title=passed?"비교 주행 완료":"비교 주행 종료";
                        detail=WorkshopSummary;
                        Row(0,"같은 조합으로 다시 달리기",gold);
                        Row(1,"기프트 바꾸기",mint);
                        Text(Button(2),"기록과 도전권은 그대로예요",17,dim);
                        back="입구로 돌아가기   ·   ESC";
                        break;
                    }
                    title=demo?"지형 체험 완료":endless?(retired?"무한 도전 종료":"무한 기록"):passed?"공명핵 탈출 성공":run.RecoveredCore?"회수 후 탈출 실패":"공명핵 회수 전 실패";
                    detail=$"{run.Score:N0}점   ·   {clock:F1}초   ·   최고 {run.BestCombo}콤보\n정확 {run.Exact}    Good {run.Good}    실수 {run.Miss}    위험 {run.Risk}";
                    if(LastBlow)
                        Text(new Rect(54,y-115,448,34),$"마지막 피격    {Trial.Names[(int)ImpactFace]}  ·  {DamageReason}",17,coral);
                    if(writeFailed)
                    {
                        title="저장하지 못했습니다";
                        Row(0,"다시 저장",gold);
                        back="저장 없이 게임 종료   ·   ESC";
                        break;
                    }
                    if(endless)
                    {
                        Row(0,CanRetry?"같은 조합 재도전   ·   1회 사용":save.Uses(slot)==0?"같은 조합 소진":"기간 또는 조건 변경   ·   다시 정비",gold);
                        Row(1,HasSlot?"저장 조합 선택":"다시 조합 만들기",mint);
                        Text(new Rect(54,y+129,420,48),(restored?"복구한 결과   ":"")+(save.ResultIsBest?"최고 기록 갱신   ":"최고 기록   ")+save.Best.ToString("N0"),18,gold);
                    }
                    else
                    {
                        Row(0,demo?"다시 체험":passed?"조합 저장    /    무한 도전 준비":"다시 도전",gold);
                        if(!demo)
                        {
                            string stakes=passed?$"탈출  {run.EscapeAward/2:N0} × 2 = {run.EscapeAward:N0}점"
                                :$"잃은 황금  {run.LostGold:N0}";
                            Text(Button(1),$"확보  {run.Secured:N0}점      /      {stakes}",18,passed?gold:coral);
                            Text(Button(3),passed?(personalBest?"일반 최고 갱신   ":"일반 최고   ")+save.NormalBest.ToString("N0")+
                                $"점     ·     공명 {run.Resonances}회":"조합 저장 실패   ·   탈출해야 다음 판에 쓸 수 있어요",17,passed?mint:coral);
                            RouteSummary(y);
                        }
                    }
                    Row(2,Heist?"어디서 얼마나 벌었나":"자세히 보기",cream);
                    back="입구로 돌아가기   ·   ESC";
                    break;
                case Page.Details:
                    title="이번 판의 선택";
                    int hits=run.Exact+run.Good;
                    detail=run.BuildName+"\n회피 "+(hits*100/Mathf.Max(1,hits+run.Miss))+"%    ·    정확 "+run.Exact+"    Good "+run.Good+"    실수 "+run.Miss;
                    Text(Button(0),"시작    "+Expedition.StarterName(run.Starter),20,cream);
                    Text(Button(1),"유물    "+Expedition.RelicName(run.Relic),20,gold);
                    if(endless)Text(Button(2),"추가    "+Expedition.StarterName(run.BonusGift),20,mint);
                    else if(!demo)
                    {
                        for(int j=0;j<4;j++)
                            Text(new Rect(54,y+54+j*29,431,29),$"{(j==3?"4장과 탈출":(j+1)+"장")}     회피 {run.ChapterHits[j]}     실수 {run.ChapterMisses[j]}      {run.ChapterPoints[j]:N0} 점",17,dim);
                        Text(new Rect(54,y+169,431,30),$"점수에 포함된 황금  {run.Secured+run.EscapeAward:N0}점",17,gold);
                        RouteSummary(y);
                    }
                    break;
                case Page.Replace:case Page.Discard:
                    title=page==Page.Replace?"교체할까요?":"버릴까요?";
                    detail=page==Page.Replace?save.Describe(slot)+"\n남아 있는 도전권이 사라집니다.":"이번에 획득한 조합이 사라집니다.";
                    Row(0,page==Page.Replace?"기존 조합 교체":"조합 버리기",coral);
                    break;
            }
            Text(new Rect(52,y-270,456,82),title,46,cream);
            Text(new Rect(54,y-183,451,90),detail,19,dim);
            if(workshop)WorkshopRecap();
            else if(page==Page.Prep || page==Page.Pause || page==Page.Details)Ensemble(y);
            if(!workshop && page==Page.Result && !writeFailed)ArtPanel(y);
            if(!workshop && page==Page.Pause)ArtTips(y);
            if(!workshop && (page==Page.Prep || !demo && (page==Page.Pause || page==Page.Details || page==Page.Result)))
                LinkPanel(y);
            if(page==Page.Home && !FirstSteps || page==Page.Slots || page==Page.Prep ||
                (endless && !workshop && (page==Page.Pause || page==Page.Details || page==Page.Result && !writeFailed)))
                SeasonPanel(y);
            Row(9,back,dim);
            Text(new Rect(54,y+268,455,42),save.Error,15,coral);
            string controls=DirectChoices?(page==Page.Prep?"방향키  변경":"← ↓ →  바로 선택"):"↑ ↓  이동";
            Text(new Rect(54,y+(string.IsNullOrEmpty(save.Error)?268:310),446,37),
                controls+"      Tab / Shift+Tab  이동      Enter  확인",15,dim);
        }

        void SeasonPanel(float y)
        {
            bool inRun=page==Page.Result || page==Page.Pause || page==Page.Details;
            var rules=save.Rules;
            int period=inRun?run.Period:rules.Period;
            float w=Mathf.Min(418,Width-554),x=Width-w-19,top=y+107;
            if(period<0)
            {
                Plate(new Rect(x,top,w,62),ink);
                Text(new Rect(x+19,top,w-38,62),"시즌 도입 전 기록   ·   통산 최고에만 포함",16,dim);
                return;
            }
            int season=period/2;
            bool first=period%2==0;
            Color accent=first?mint:gold;
            Plate(new Rect(x,top,w,195),ink);
            void Line(int i,string value,int size,Color tint) =>
                Text(new Rect(x+19,top+9+i*30,w-38,30),value,size,tint);
            Line(0,$"무한 시즌 {season+1}   /   {(first?"전반":"후반")}    ·    "+SeasonRules.Dates(period),16,cream);
            Line(1,first?"모래 방패    세 번째 피격 때 체력 보호":"태양의 맥박    5연속부터 회피마다 +12점",18,accent);
            Line(2,first?"실수와 콤보 초기화는 그대로 적용돼요.":"Good도 연속 회피에 포함돼요. 실수하면 초기화돼요.",15,dim);
            Line(3,$"전반 최고 {save.High(season*2):N0}    +    후반 최고 {save.High(season*2+1):N0}",16,cream);
            Line(4,$"시즌 합계   {save.Total(season):N0}점"+(inRun && save.PeriodRecord?"     ·     기간 최고 갱신":""),20,gold);
            string limit=rules.HasLimits?"조합 제한 적용":"제한 조합 없음";
            string previous=season>0?$"지난 시즌 {save.Total(season-1):N0}점   /   ":"";
            Line(5,period!=rules.Period?"출발한 기간에 정산   ·   다음 판은 새 기간 적용":previous+limit+"   ·   중복 불가",15,dim);
        }

        void Ensemble(float y)
        {
            int GiftAt(int index)=>page==Page.Prep?plan.Gift(alternative,index):run.Gifts[index];
            if(GiftAt(0)<0)return;
            float w=Mathf.Min(418,Width-554), x=Width-w-19;
            float top=y-181;
            Plate(new Rect(x,top,w,259),ink);
            bool replacement=page==Page.Prep && plan.Replaced;
            Text(new Rect(x+22,top+9,w-38,32),replacement?"이번 도전의 대체 조합":"내 기프트와 연주",18,gold);
            for(int j=0;j<3;j++)
            {
                int gift=GiftAt(j);
                if(gift<0)break;
                float line=top+49+j*66;
                Color accent=colors[Expedition.GiftPath(gift)];
                Box(new Rect(x+19,line+2,3,49),accent);
                int original=replacement?save.PreviewGift(slot,j):gift;
                string change=original==gift?"":Expedition.GiftName(original)+" → ";
                Text(new Rect(x+32,line,w-47,26),change+Expedition.GiftName(gift)+"    /    "+ChamberAudio.OfferSound(gift),18,accent);
                bool showSkill=page==Page.Prep || endless && page==Page.Pause;
                Text(new Rect(x+32,line+26,w-47,25),showSkill?Expedition.SkillHint(gift):
                    Expedition.GiftFamily(gift)+"   ·   "+Expedition.GiftEffect(gift),15,cream);
            }
        }

        void RouteSummary(float y)
        {
            float w=Mathf.Min(418,Width-554), x=Width-w-19;
            float top=y+116;
            Plate(new Rect(x,top,w,187),ink);
            Text(new Rect(x+19,top+6,w-32,35),"이번 판의 길"+(volleysSeen>0?$"     ·     연속 회피 {volleysCleared} / {volleysSeen}":""),
                17,cream);
            for(int j=0;j<3;j++)
            {
                int route=run.Paths[j];
                float line=top+42+j*34;
                if(route<0) {Text(new Rect(x+19,line,w-40,30),(j+1)+"   ·   도달 전",16,dim);continue;}
                string loot=route==0?$"{run.AtFork[j]}점 확보":$"황금 +{run.AtFork[j]}";
                Box(new Rect(x+18,line+8,4,16),colors[route]);
                Text(new Rect(x+32,line,74,30),routes[route],17,colors[route]);
                Text(new Rect(x+91,line,109,30),"함정 "+Course.NextRoom(j,route)+"개",16,cream);
                Text(new Rect(x+183,line,w-198,30),loot,17,gold);
            }
            string ending=forks<3?"":$"누적 위험 {run.Risk}    /    탈출 구간 함정 {Course.EscapeRoom(run.Risk)}개";
            Text(new Rect(x+18,top+144,w-27,34),ending,16,dim);
        }

        string RoomName()
        {
            if(workshop)return "비교 주행   ·   "+WorkshopName;
            if(demo)return clock<12?"바닥":save.Subtle?"왼벽":"평지";
            if(endless)return $"무한 {(int)(clock/12)+1}  ·  {Course.Name(Course.RiskHall(run.Risk))}";
            if(Fork)return $"갈림길   {forks+1} / 3";
            if(run.RecoveredCore)
            {
                string pursuit=chart.Pairs[4]>0?$"연속 공격 {chart.Pairs[4]}쌍":"정박";
                return $"탈출  {Mathf.CeilToInt(Trial.Duration-clock)}초   ·   {pursuit}";
            }
            if(forks==0)return "1장   ·   진입";
            int path=run.Paths[forks-1];
            string room=Course.Name(Course.RouteHall(path));
            return $"{room}   ·   함정 {Course.NextRoom(forks-1,path)}개";
        }

        void GoldCounter()
        {
            float x=Width-251;
            Plate(new Rect(x,79,229,91),ink);
            Text(new Rect(x+15,81,207,38),$"황금   {run.Gold:N0}",21,gold);
            Text(new Rect(x+15,118,207,29),$"탈출하면   +{run.Gold*2:N0}점",16,cream);
            bool pulse=run.LastGold-run.ExtraGold>20 && clock-burstAt<.65f;
            for(int i=0;i<3;i++)
                Box(new Rect(x+14+68*i,155,62,5),pulse?cream:run.Combo%3>i?gold:plum);
            if(!Fork && (run.Relic>=0||run.PulseValue>40))
            {
                string extra=run.PulseValue>40?$"공명 황금 +{run.PulseValue}":"";
                string artifact=run.Relic>=0?Expedition.RelicName(run.Relic):"";
                bool both=extra!=""&&artifact!="";
                if(both)artifact+="\n";
                Rect mod=new Rect(x,174,229,both?54:34);
                Plate(mod,ink);
                Text(mod,artifact+extra,15,mint,true);
            }
        }

        void ForkHud()
        {
            float m=Width/2;
            int picked=LaneChoice;
            float top=H-(forks==1?153:127);
            string sign=picked==0?"정박  ·  황금 확보":
                picked==1?"엇박  ·  점프와 숙이기":$"연속 공격 {Course.RoutePairs(forks,2)}세트";
            int gift=run.OfferedGift(forks,picked);
            sign=sign+"   /   "+Expedition.SkillHint(gift)+"   ·   "+ChamberAudio.OfferSound(gift);
            Rect banner=new Rect(m-318,top-43,636,35);
            Plate(banner,ink);
            string lead=forks==0?(chosen==picked?"진행   "+routes[picked]:"이동 중   "+routes[picked]+" → "+routes[chosen]):
                Course.Name(Course.RouteHall(picked));
            Text(banner,lead+"   /   "+sign,17,colors[picked],true);
            if(forks>0)PreviewLink(gift,top);
            for(int i=0;i<3;i++)
            {
                float x=m+(i-1)*ForkSpacing;
                Rect r=new Rect(x-123,top,246,forks==1?130:104);
                bool selected=i==picked;
                Color primary=selected?ink:colors[i], normal=selected?ink:cream;
                Plate(r,selected?colors[i]:ink);
                int offer=run.OfferedGift(forks,i);
                string risk=Expedition.GiftName(offer);
                Text(new Rect(r.x+15,top+4,104,30),$"{keys[i]}   {routes[i]}",17,primary);
                Text(new Rect(r.x+102,top+4,132,30),risk,15,primary,true);
                string reward=i==0?$"{run.Gold:N0}점 확보":$"황금 +{Expedition.Loot(i)}";
                Text(new Rect(r.x,top+32,r.width,32),$"위험 +{i}   ·   함정 {Course.NextRoom(forks,i)}   /   {reward}",16,normal,true);
                Text(new Rect(r.x+9,top+64,r.width-18,27),Expedition.SkillHint(offer),15,primary,true);
                if(forks==1)Text(new Rect(r.x,top+90,r.width,26),Expedition.RelicName(i),15,normal,true);
                if(selected)Box(new Rect(r.x+16,r.yMax-5,(r.width-16)*(Crossing-clock)/(Trial.Commit-Trial.ForkOpen),5),cream);
            }
        }

        void RhythmLine(float mid)
        {
            // Keep the same scale throughout a passage. The small marks are the actual
            // trap centres. Show the coming room as soon as a lane is committed.
            int room=endless?(int)(Local/Trial.Passage):run.RecoveredCore ? 4 : forks;
            float start=room*Trial.Passage;
            float duration=!endless&&room<3?Trial.ForkOpen:Trial.Passage;
            float x=mid-137, y=76;
            float elapsed=Mathf.Clamp01((Local-start)/duration);
            Box(new Rect(x,y,274,3),plum);
            Box(new Rect(x,y,274*elapsed,3),gold);
            int marks=0;
            for(int i=0;i<chart.Gates.Length;i++)
            {
                float at=chart.Gates[i].Center-start;
                if(at<0 || at>=duration)continue;
                float distance=Mathf.Abs(Local-chart.Gates[i].Center);
                float h=distance<=.105f?15:9;
                float px=x+274*at/duration;
                if(chart.Leads(i))Box(new Rect(px,y,274/duration,3),coral);
                Box(new Rect(px-3,y+1-h/2,6,h),i<next?gold:i==next?mint:chart.Gates[i].SecondStrike?coral:cream);
                marks++;
            }
            for(int i=marks;i<8;i++)Box(new Rect(0,0,0,0),Color.clear);
            Box(new Rect(x+274*elapsed-1,y-6,2,15),cream);
        }

        void Hud()
        {
            float m=Width/2;
            Plate(new Rect(21,20,230,93),ink);
            Text(new Rect(37,23,212,39),workshop?$"남은 시간   {Mathf.CeilToInt(WorkshopSeconds-clock)}초":$"{run.Score:N0}   ·   {run.Combo} 콤보",21,cream);
            float damage=DamageNotice?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.60f,ImpactAge)):0;
            Text(new Rect(37,61,211,35),$"체력 {run.Hp}/{run.MaxHp}     위험 {run.Risk}/6",18,Color.Lerp(gold,coral,damage));
            float unit=201f/run.MaxHp;
            Box(new Rect(36,104,unit*run.Hp,5),run.Hp<=2?coral:mint);
            Box(new Rect(36+unit*run.Hp,102,unit*damageLost*damage,7),Color.Lerp(coral,cream,damage*damage));
            Plate(PauseRect,ink);
            Text(PauseRect,"ESC   멈춤",17,cream,true);
            if(Heist)GoldCounter();
            if(endless && run.Period>=0)
            {
                Rect status=new Rect(Width-251,79,229,46);
                Plate(status,ink);
                bool shield=run.Period%2==0;
                string info=shield?(run.Miss>=3?"모래 방패   ·   사용 완료":$"모래 방패   ·   피격 {run.Miss}/3"):
                    (run.Clean<5?$"맥박   ·   연속 회피 {run.Clean}/5":$"맥박   ·   {run.Clean}연속   +12점");
                Text(status,info,16,shield?mint:gold,true);
            }
            string name=RoomName();
            Plate(new Rect(m-149,21,298,!demo&&!Fork?67:47),ink);
            Text(new Rect(m-149,21,298,47),run.RecoveredCore?name:name+"     "+(int)clock+"초",19,run.RecoveredCore?gold:cream,true);
            if(!demo&&!Fork)RhythmLine(m);
            else if(!endless)Box(new Rect(m-132,68,264*clock/(demo?24:60),4),gold);
            if(ready>0)
            {
                Rect count=new Rect(m-115,H*.30f,230,80);
                Plate(count,ink);
                Text(count,"준비    "+Mathf.CeilToInt(ready*2),32,gold,true);
                if(clock==0 && Heist)
                {
                    Rect tips=new Rect(m-209,H-89,418,48);
                    Plate(tips,ink);
                    Text(tips,"낮은 북은 정박   ·   따닥이 들리면 북과 북 사이",17,cream,true);
                }
                return;
            }
            int block=(int)(Local/12);
            if(block+1<chart.Faces.Length && chart.Faces[block]!=chart.Faces[block+1] && Local%12>=9.25f)
            {
                Rect sign=new Rect(21,126,230,39);
                Box(sign,ink);
                Text(sign,"곧 "+Trial.Names[(int)chart.Faces[block+1]]+" 회랑   ·   조작 유지",15,gold,true);
            }
            if(Fork)
            {
                ForkHud();
                return;
            }
            if(ApproachingFork && (forks==0 || SteeringReady))SteeringHint(m);
            if(clock<flashUntil)
            {
                Rect feedback=new Rect(m-205,H-47,410,40);
                Plate(feedback,ink);
                bool loss=DamageNotice && flash==DamageReason;
                string message=loss?$"{DamageReason}    ·    체력 −{damageLost}":flash;
                Text(feedback,message,loss?20:18,loss?coral:run.LastGold>20&&clock-burstAt<.88f?gold:cream,true);
                if(!workshop && !loss && run.GiftBonus>0 && flash.Contains(run.LastEffect))
                {
                    Rect bonus=new Rect(21,172,230,38);
                    Plate(bonus,ink);
                    Text(bonus,$"{run.Trigger}   +{run.GiftBonus}점 포함",16,mint,true);
                }
            }
            if(!demo && !workshop && run.Style!=Expedition.Link.None)LinkMeter();
            if(!demo)ActionHud();
            if(next>=chart.Gates.Length)return;
            var g=chart.Gates[next];
            bool paired=chart.Leads(next);
            if(run.FirePending && g.SecondStrike)return;
            if(Local<g.Start-(g.SecondStrike?.60f:.35f))return;
            float d=g.Center-Local;
            var c=d>g.Pattern.GoodWindowSeconds?gold:Mathf.Abs(d)<=g.Pattern.SuccessWindowSeconds?mint:cream;
            Rect cue=new Rect(m-151,94,302,55);
            Plate(cue,ink);
            string action=g.Answer==Key.Center?"↑ ↓":g.Answer==Key.Left?"←":"→";
            float window=g.Pattern.GoodWindowSeconds;
            string beat=Expedition.Offbeat(g)?"엇박  따닥":"정박  둥";
            Text(cue,action+"   "+Trial.Actions[(int)g.Side]+"   ·   "+beat+"   "+(d>window?"준비":d< -window?"늦음":"지금"),21,c,true);
            float span=122*Mathf.Clamp01(Mathf.Abs(d));
            Box(new Rect(m-2,149,4,11),cream);
            Box(new Rect(m-span-6,149,6,11),c);
            Box(new Rect(m+span,149,6,11),c);
            if(run.Marked && !g.SecondStrike && (run.CounterReady || Local<=g.Warning+ArtWindow))
            {
                Rect shot=new Rect(m-190,paired?205:166,380,37);
                Plate(shot,ink);
                string aim=Arrow(Grab(g.Answer,g.Side));
                Text(shot,run.CounterReady?"방패 반격   ·   자동 파괴":
                    (Local<g.Warning-ArtWindow?"한 박 먼저   ":"지금   ")+aim+"   파괴    /    기다리면 일반 회피",17,gold,true);
            }
            else if(!artOpen && SpaceForArt(next) && Local<g.Center)
            {
                Rect tip=new Rect(m-177,paired||g.SecondStrike?205:166,354,34);
                Plate(tip,ink);
                Text(tip,"회피 후   "+Hands(g.Answer,Grab(g.Answer,g.Side),true),15,dim,true);
            }
            if(paired || g.SecondStrike)
            {
                Rect link=new Rect(m-88,168,176,32);
                Plate(link,ink);
                string reply=paired?(run.Owns(23)&&run.Marked&&!run.CounterReady&&Local<=g.Warning+ArtWindow?
                    "불꽃 사격":chart.Gates[next+1].Answer==Key.Left?"다음  ←":"다음  →"):"연속 회피";
                Text(link,(paired?"1 / 2    ":"2 / 2    ")+reply,16,paired?cream:coral,true);
            }
        }
    }
}
