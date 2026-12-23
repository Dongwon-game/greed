"""python balance_report.py <audit output> <Windows test first-gifts.tsv> <new html>"""
import csv
import json
import sys
from pathlib import Path

folder, tsv, output = map(Path, sys.argv[1:])
with (folder / "pressure.csv").open() as src:
    seeds = len({row["seed"] for row in csv.DictReader(src)})
with tsv.open(encoding="utf-8-sig") as src:
    names = [row[2] for row in sorted(csv.reader(src, delimiter="\t"), key=lambda x: int(x[0]))]
assert len(set(names)) == 24
rows = [[], [], [], []]
for file in ["normal", "endless"]:
    with (folder / (file + ".csv")).open() as src:
        for row in csv.DictReader(src):
            a, b, c, risk = [int(row[x]) for x in ("a", "b", "c", "risk")]
            if file == "normal":
                rows[3].append([a, b, c, risk, float(row["mean"])])
            elif a < b < c and row["starter"] == row["extra"] == row["relic"] == "1":
                stats = [float(row[x]) for x in ("s120", "s180", "s600", "live120", "live180", "live600")]
                rows[int(row["mode"])].append([a, b, c, risk, *stats])
for i, group in enumerate(rows):
    assert len(group) == len({tuple(r[:3]) for r in group}) == (12144 if i == 3 else 2024)
template = """<!doctype html><html lang="ko"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1"><title>GREED · 기프트 밸런스</title>
<style>
*{box-sizing:border-box}body{background:#150e21;color:#fff3de;font:16px/1.55 "Malgun Gothic",sans-serif;margin:auto;padding:32px 4vw;max-width:1100px}
h1{margin:0;font-size:clamp(26px,4vw,42px)}b,th{color:#ffcf79}p{color:#d7c9de;margin:8px 0 20px}
section{padding:18px 20px;background:#2d1c37;border-radius:12px;border-top:3px solid #ff997e}
label{display:inline-block;font-size:14px;margin:4px}button,select{display:inline-block;padding:9px 12px;color:#fff5ec;background:#44294a;border:1px solid #846681;border-radius:6px;font:inherit;cursor:pointer}
button:hover,button.active{background:#7cdfce;color:#181029}button{margin:3px 4px 3px 0;font-size:14px}
#info{font-size:18px;font-weight:bold;color:#82e9cf;padding-top:14px}div{overflow:auto}
table{width:100%;border-collapse:collapse;white-space:nowrap}td,th{text-align:right;padding:10px 8px;border-bottom:1px solid #3c3044;font-variant-numeric:tabular-nums}td:nth-child(2),th:nth-child(2){text-align:left}
#pages{margin:12px 0}small{color:#cfbbd4}button:disabled{opacity:.5}
</style><main><b>GREED　 /　 독립판 0accf6</b><h1>기프트 조합과 시즌 밴</h1>
<p>세 이름을 고르면 그 세 가지를 모두 가진 경우만 제외합니다. 하나만 고르면 그 기프트 전체를 제외합니다. 저장과 게임은 바뀌지 않습니다.</p>
<section><label>모드 <select id="mode"><option>무한 · 전부 정확</option><option>무한 · 실수 적음</option><option>무한 · 실수 많음</option><option>일반 · 전부 정확</option></select></label>
<label>시점 <select id="time"><option>2분</option><option>3분</option><option selected>10분</option></select></label>
<label>누적 위험 <select id="risk"><option value="-1">전체</option></select></label>
<label>점수 <select id="sort"><option>높은 순</option><option>낮은 순</option></select></label>
<div id="ban"></div><div id="quick"></div><div id="info" role="status"></div>
<small id="impact"></small></section>
<p id="note"></p><label>목록에서 찾기 <select id="find"></select></label>
<div><table><thead><tr><th>순서</th><th>기프트 세 가지</th><th>위험</th><th>평균 점수</th><th>생존율</th></tr></thead><tbody id="list"></tbody></table></div>
<div id="pages"><button id="prev">이전</button><button id="next">다음</button> <span id="page"></span></div>
<small>인위적으로 만든 입력 조건입니다. 사람의 승률이나 보유율을 뜻하지 않습니다. 밴 수치는 기존 조합을 제외했을 때의 결과이며, 재추첨이나 플레이 변화는 포함하지 않습니다. 조합별 평균을 반올림해 표시합니다.</small></main>
<script>
const [names,data]=PAYLOAD, $=x=>document.getElementById(x), fmt=n=>Math.round(n).toLocaleString('ko-KR');
let page=0;
for(let i=0;i<=6;i++)$('risk').add(new Option(i,i));
const picks=[0,1,2].map(i=>{
 const s=document.createElement('select');s.setAttribute('aria-label','제한 기프트 '+(i+1));$('ban').append(s);return s
});
for(const s of [...picks,$('find')]){
 s.add(new Option(s===$('find')?'전체 기프트':'제한 없음',-1));names.forEach((n,i)=>s.add(new Option(n,i)))
}
for(const [title,ids] of [['밴 해제',[]],['태양의 눈 전체',[5]],['두 개 동시 보유',[5,14]],['세 개 동시 보유',[5,14,17]]]){
 const btn=document.createElement('button');btn.textContent=title;
 btn.onclick=()=>{picks.forEach((s,i)=>s.value=ids[i]??-1);reset()};$('quick').append(btn);
}
function reset(){page=0;draw()}
function draw(){
 const m=$('mode').selectedIndex,normal=m===3,t=normal?0:$('time').selectedIndex,k=4+t,r=+$('risk').value;
 $('time').disabled=normal;
 const banned=picks.map(s=>+s.value).filter(x=>x>=0), has=(a,x)=>a[0]===x||a[1]===x||a[2]===x;
 const all=data[m].filter(a=>r<0||a[3]===r).sort((a,b)=>b[k]-a[k]);
 const ok=all.filter(a=>!banned.length||!banned.every(x=>has(a,x)));
 const pct=(100*(1-ok.length/all.length)).toFixed(2);
 $('info').textContent='제외 '+fmt(all.length-ok.length)+' / '+fmt(all.length)+'개 ('+pct+'%)　·　남은 조합 '+fmt(ok.length)+'개';
 $('impact').textContent='최상위 평균 점수　'+fmt(all[0][k])+' → '+fmt(ok[0][k])+'　('+((ok[0][k]/all[0][k]-1)*100).toFixed(2)+'%)';
 $('note').textContent=normal?'일반 60초 · 집중으로 시작해 세 이름을 순서대로 지정한 가상 비교, 64개 시드. 실제 제안 빈도는 다릅니다.':'무한 · 시작 집중, 추가 집중, 유물 매듭 고정. 256개 시드에서 사망한 판은 최종 점수를 유지합니다. 획득 순서를 합치고 이전판 중복은 제외했습니다.';
 const id=+$('find').value,v=ok.filter(a=>id<0||has(a,id));if($('sort').selectedIndex)v.reverse();
 $('list').replaceChildren();
 v.slice(page*20,page*20+20).forEach((a,i)=>{
  const tr=$('list').insertRow();
  [page*20+i+1,a.slice(0,3).map(x=>names[x]).join(normal?' → ':' · '),a[3],fmt(a[k]),normal?'—':(100*a[k+3]).toFixed(1)+'%'].forEach(x=>tr.insertCell().textContent=x)
 });
 $('prev').disabled=page===0;$('next').disabled=(page+1)*20>=v.length;
 $('page').textContent=v.length?(page+1)+' / '+Math.ceil(v.length/20)+' 쪽':'해당 조합 없음'
}
$('prev').onclick=()=>{page--;draw()};$('next').onclick=()=>{page++;draw()};
document.querySelectorAll('select').forEach(s=>s.onchange=reset);draw()
</script></html>"""
if output.exists():
    raise FileExistsError(output)
payload = json.dumps([names, rows], separators=(",", ":")).replace("<", r"\u003c")
template = template.replace("64개 시드", f"{min(seeds, 64)}개 시드").replace("256개 시드", f"{seeds}개 시드")
output.write_text(template.replace("PAYLOAD", payload), encoding="utf-8")
