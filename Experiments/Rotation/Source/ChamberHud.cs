using UnityEngine;
using Key = GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        Font font;
        GUIStyle textStyle;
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
        Rect Button(int i)=>new Rect(54,H/2-72+i*65,414,55);
        Rect ExitRect=>new Rect(54,H/2+209,414,48);
        void Click()
        {
            if(ExitRect.Contains(CursorPoint)){Back();return;}
            int count=page==Page.Home||page==Page.Save?4:
                page==Page.Replace||page==Page.Discard?1:
                page==Page.Result?(endless&&save.Uses(slot)>0?2:1):3;
            for(int i=0;i<count;i++)if(Button(i).Contains(CursorPoint)){Choose(i);return;}
        }

        void Box(Rect rect,Color color)
        {
            GUI.color=color;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }
        void Text(Rect rect,string value,int size,Color color,bool middle=false)
        {
            textStyle.fontSize=size;
            textStyle.alignment=middle?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            textStyle.normal.textColor=color;
            GUI.Label(rect,value,textStyle);
        }
        void Row(int i,string value,Color color,bool enabled=true)
        {
            Rect r=i==9?ExitRect:Button(i);
            bool active=enabled&&r.Contains(CursorPoint);
            Color accent=enabled?color:dim;
            Box(r,active?accent:plum);
            Box(new Rect(r.x,r.y,5,r.height),accent);
            Text(new Rect(r.x+16,r.y,r.width-20,r.height),value,value.Length>24?17:20,active?ink:accent);
        }
        void OnGUI()
        {
            if(!font||chart==null||Event.current.type!=EventType.Repaint)return;
            if(textStyle==null)textStyle=new GUIStyle{font=font,wordWrap=false,clipping=TextClipping.Clip};
            GUI.matrix=Matrix4x4.Scale(new Vector3(Scale,Scale,1));
            if(Playing){Hud();return;}
            Box(new Rect(0,0,Width,H),new Color(.06f,.02f,.11f,.24f));
            Box(new Rect(0,0,516,H),ink);
            Box(new Rect(513,0,3,H),gold);
            float y=H/2;
            Text(new Rect(54,y-319,435,39),"G R E E D      /      피라미드의 심장",18,gold);
            string title="",detail="",back="돌아가기   ·   ESC";
            switch(page)
            {
                case Page.Home:
                    title="얼마나 가져갈까";
                    detail="욕심낼수록 길은 험해지고 보상은 커진다.\n무한 최고 기록   "+save.Best.ToString("N0")+" 점";
                    Row(0,save.Pending?"탈출한 조합 저장하기":"일반 런    /    60초      ENTER",gold);
                    Row(1,"무한 도전    /    저장 조합",mint);
                    Row(2,"지형 체험    /    24초",cream);
                    Row(3,"회랑 변화    /    "+(save.Subtle?"켜짐":"꺼짐")+"     ·     전환",dim);
                    back="게임 종료   ·   ESC";
                    break;
                case Page.Gift:
                    title="첫 기프트";
                    detail="좌우의 함정은 반대로 피하세요.\n바닥과 천장은 ↑ 또는 ↓로 대응합니다.";
                    for(int i=0;i<3;i++)Row(i,keys[i]+"    "+Expedition.StarterName(i),colors[i]);
                    break;
                case Page.Slots:case Page.Save:
                    bool store=page==Page.Save;
                    title=store?"조합 보관":"무한 도전";
                    detail=store?"기프트 네 개를 보관할 칸을 고르세요.\n조합 하나로 무한 모드에 두 번 도전합니다.":"저장한 조합과 함께 끝없이 달리세요.\n일반 런에서 탈출하면 조합을 얻습니다.";
                    for(int i=0;i<3;i++)Row(i,$"S{i+1}   {save.Describe(i)}    {save.Uses(i)}회",colors[i],store||save.Uses(i)>0);
                    if(store)Row(3,"이번 조합 버리기",dim);
                    break;
                case Page.Prep:
                    title="시작 유물";
                    detail=save.Describe(slot)+"\n선택하면 도전권 1회 사용    ·    남음 "+save.Uses(slot)+"회";
                    for(int i=0;i<3;i++)Row(i,keys[i]+"    "+Expedition.RelicName(i),colors[i]);
                    break;
                case Page.Pause:
                    title="잠시 멈춤";
                    detail=run.BuildName+"\n"+Expedition.StarterName(run.Starter)+"   /   "+Expedition.RelicName(run.Relic);
                    Row(0,"계속 달리기",gold);Row(1,endless?"기록 정산":"입구로 돌아가기",cream);Row(2,"게임 종료",dim);
                    back="계속 달리기   ·   ESC";
                    break;
                case Page.Result:
                    title=demo?"지형 체험 완료":endless?"무한 기록":passed?"공명핵 탈출 성공":"탈출 실패";
                    detail=$"{run.Score:N0}점   ·   {clock:F1}초   ·   최고 {run.BestCombo}콤보\n정확 {run.Exact}    Good {run.Good}    실수 {run.Miss}    위험 {run.Risk}";
                    bool retry=endless && save.Uses(slot)>0;
                    Row(0,demo?"다시 체험":retry?"같은 조합 재도전   ·   1회 사용":endless?"다른 조합 선택":passed?"조합 저장":"다시 도전",gold);
                    if(retry)Row(1,"다른 조합 선택",cream);
                    back="입구로 돌아가기   ·   ESC";
                    break;
                case Page.Replace:case Page.Discard:
                    title=page==Page.Replace?"교체할까요?":"버릴까요?";
                    detail=page==Page.Replace?save.Describe(slot)+"\n남아 있는 도전권이 사라집니다.":"이번에 획득한 조합이 사라집니다.";
                    Row(0,page==Page.Replace?"기존 조합 교체":"조합 버리기",coral);
                    break;
            }
            Text(new Rect(52,y-270,456,82),title,46,cream);
            Text(new Rect(54,y-183,451,90),detail,19,dim);
            Row(9,back,dim);
            Text(new Rect(54,y+268,455,42),save.Error,15,coral);
        }

        void Hud()
        {
            float m=Width/2;
            Box(new Rect(21,20,230,93),ink);
            Text(new Rect(37,23,212,39),$"{run.Score:N0}   ·   {run.Combo} 콤보",21,cream);
            Text(new Rect(37,61,211,35),$"체력 {run.Hp}/{run.MaxHp}     위험 {run.Risk}/6",18,gold);
            Box(new Rect(21,108,230f*run.Hp/run.MaxHp,5),mint);
            Box(PauseRect,ink);
            Text(PauseRect,"ESC   멈춤",17,cream,true);
            string name=demo?(clock<12?"바닥":save.Subtle?"왼벽":"평지"):endless?"무한  ·  "+((int)(clock/12)+1)+"구간":
                clock>=48?"공명핵 탈출":clock>=36?"4장  ·  공명핵 회수":(1+(int)(clock/12))+"장  ·  진입";
            Box(new Rect(m-149,21,298,47),ink);
            Text(new Rect(m-149,21,298,47),name+"     "+(int)clock+"초",19,cream,true);
            if(!endless)Box(new Rect(m-149,68,298*clock/(demo?24:60),4),gold);
            int block=(int)(Local/12);
            if(block+1<chart.Faces.Length && chart.Faces[block]!=chart.Faces[block+1] && Local%12>=9.25f)
            {
                Rect sign=new Rect(m-160,174,320,40);
                Box(sign,ink);
                Text(sign,"곧 "+Trial.Names[(int)chart.Faces[block+1]]+" 회랑   ·   조작 유지",17,gold,true);
            }
            if(Fork)
            {
                Text(new Rect(0,H-163,Width,36),"갈 길 선택    ·    통과 전까지 변경 가능",20,cream,true);
                for(int i=0;i<3;i++)
                {
                    float x=m+(i-1)*Width*.26f;
                    Rect r=new Rect(x-117,H-124,234,88);
                    Box(r,i==chosen?colors[i]:ink);
                    Text(new Rect(r.x,r.y+5,234,38),keys[i]+"   "+routes[i]+"   위험 +"+i,20,i==chosen?ink:colors[i],true);
                    Text(new Rect(r.x,r.y+41,234,37),run.Preview(forks,i),18,i==chosen?ink:cream,true);
                    if(i==chosen)Box(new Rect(r.x,r.yMax,r.width*(11.5f+12*forks-clock)/3.5f,5),cream);
                }
                return;
            }
            if(clock<flashUntil)
            {
                Box(new Rect(m-205,H-84,410,44),ink);
                Text(new Rect(m-205,H-84,410,44),flash,18,cream,true);
            }
            if(next>=chart.Gates.Length)return;
            var g=chart.Gates[next];
            if(Local<g.Start-.35f)return;
            float d=g.Center-Local;
            var c=d>g.Pattern.GoodWindowSeconds?gold:Mathf.Abs(d)<=g.Pattern.SuccessWindowSeconds?mint:cream;
            Rect cue=new Rect(m-134,94,268,55);
            Box(cue,ink);
            string action=g.Answer==Key.Center?"↑ ↓":g.Answer==Key.Left?"←":"→";
            Text(cue,action+"    "+Trial.Actions[(int)g.Side]+"   ·   "+(d>.3f?"준비":d<-.3f?"늦음":"지금"),22,c,true);
            float span=122*Mathf.Clamp01(Mathf.Abs(d));
            Box(new Rect(m-2,149,4,11),cream);
            Box(new Rect(m-span-6,149,6,11),c);
            Box(new Rect(m+span,149,6,11),c);
        }
    }
}
