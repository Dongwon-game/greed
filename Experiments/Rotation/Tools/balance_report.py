"""Create a standalone comparison and adjacent Korean Markdown audit.

python balance_report.py <neutral folder> <first-gifts.tsv> <new HTML>
    [--baseline <0accf6 Balance folder>] [--periods <phase 0 folder> <phase 1 folder>]
    [--windows <Windows test comparison.txt>]
"""
import argparse
from collections import Counter
import csv
import json
from pathlib import Path
from statistics import mean, median

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("folder", type=Path)
parser.add_argument("tsv", type=Path)
parser.add_argument("output", type=Path)
parser.add_argument("--baseline", type=Path)
parser.add_argument("--periods", type=Path, nargs=2)
parser.add_argument("--windows", type=Path)
args = parser.parse_args()
folder, output = args.folder, args.output
summary = output.with_suffix(".md")
if output.exists() or summary.exists() or output == summary:
    raise FileExistsError("Choose a new HTML and Markdown destination")
with args.tsv.open(encoding="utf-8-sig") as src:
    catalog = sorted(csv.reader(src, delimiter="\t"), key=lambda x: int(x[0]))
names = [row[2] for row in catalog]
if len(set(names)) != 24 or [int(row[0]) for row in catalog] != list(range(24)):
    raise ValueError("Missing or duplicate gifts")
lanes = [int(row[5]) for row in catalog]
profiles = ["전부 정확", "실수 적음", "실수 많음"]


def read(directory, filename):
    with (directory / (filename + ".csv")).open(encoding="utf-8-sig") as src:
        yield from csv.DictReader(src)


def load(directory, phase):
    stamp = directory / "period.txt"
    if phase is not None and int(stamp.read_text(encoding="utf-8-sig")) != phase:
        raise ValueError(f"Wrong period for {directory}")
    coverage = Counter((int(row["risk"]), int(row["seed"])) for row in read(directory, "pressure"))
    seed_ids = {seed for _, seed in coverage}
    if not seed_ids or any(coverage[risk, seed] != 50 for risk in range(7) for seed in range(len(seed_ids))):
        raise ValueError(f"Missing seeds or rooms in {directory}")
    groups = [[], [], [], []]
    for file in ["normal", "endless"]:
        for row in read(directory, file):
            a, b, c, risk = [int(row[x]) for x in ("a", "b", "c", "risk")]
            if risk != lanes[a] + lanes[b] + lanes[c]:
                raise ValueError("Gift lanes do not match the exported roster")
            if file == "normal":
                groups[3].append([a, b, c, risk, float(row["mean"])])
            elif a < b < c and row["starter"] == row["extra"] == row["relic"] == "1":
                stats = [float(row[x]) for x in ("s120", "s180", "s600", "live120", "live180", "live600")]
                if not (0 < stats[0] <= stats[1] <= stats[2] and 1 >= stats[3] >= stats[4] >= stats[5] >= 0):
                    raise ValueError(f"Invalid score or survival for {a}, {b}, {c} in {directory}")
                groups[int(row["mode"])].append([a, b, c, risk, *stats])
    for i, group in enumerate(groups):
        expected = 12144 if i == 3 else 2024
        if len(group) != expected or len({tuple(r[:3]) for r in group}) != expected:
            raise ValueError(f"Incomplete combination set in {directory}")
        group.sort()
    return len(seed_ids), groups


def triggers(directory):
    totals = [Counter() for _ in profiles]
    fired = [Counter() for _ in profiles]
    cliff_total = cliff_unfired = 0
    for row in read(directory, "offers"):
        mode, mask = int(row["mode"]), int(row["fired"])
        if mode == 0 and int(row["route"]) == 18 and int(row["c"]) == 17:
            cliff_total += 1
            cliff_unfired += int(not (mask & (1 << 17)))
        for slot in "abc":
            gift = int(row[slot])
            if gift >= 0:
                totals[mode][gift] += 1
                fired[mode][gift] += int(bool(mask & (1 << gift)))
    if any(not all(total[i] for i in range(24)) for total in totals):
        raise ValueError(f"Incomplete gift offers in {directory}")
    return list(zip(totals, fired)), cliff_unfired, cliff_total


def matched(group):
    # Fixed two companions, risk and timing draws. Each set receives equal weight.
    values = {tuple(row[:3]): row[6] for row in group}
    deltas = [[] for _ in range(24)]
    for ids, score in values.items():
        for gift in ids:
            keep = [i for i in ids if i != gift]
            alt = [values[tuple(sorted(keep + [i]))] for i, lane in enumerate(lanes)
                   if lane == lanes[gift] and i not in ids]
            deltas[gift].append(score - mean(alt))
    return [mean(samples) for samples in deltas]


def describe(row):
    return " · ".join(names[i] for i in row[:3])


seeds, current = load(folder, -1)
if args.windows and args.windows.read_text(encoding="utf-8-sig").strip() != (folder / "seed72.txt").read_text(encoding="utf-8-sig").strip():
    raise ValueError("Seed 72 Windows scores differ from the simulated scores")
versions = {"조정 후 · 공명 없음": current}
if args.baseline:
    count, old = load(args.baseline, None)
    if count != seeds:
        raise ValueError("Use the same seed count as the baseline")
    versions["조정 전 · 0accf6"] = old
for i, path in enumerate(args.periods or []):
    count, period = load(path, i)
    if count != seeds or period[3] != current[3]:
        raise ValueError("Period changed the seed set or normal-run scores")
    versions[f"조정 후 · {i+1}기 공명"] = period

lines = [
    "# GREED · 기프트 24종 비교",
    "",
    f"무한에서 중복 없는 3종 조합 2,024개를 시드 {seeds}개로 비교했다. 시작 집중·추가 집중·매듭을 고정했다. "
    "10분 전에 끝난 판은 사망 시점의 점수를 평균에 포함했다. 자동 입력 모형으로 얻은 점수로 실제 선택률을 알 수는 없다.",
    "",
    "## 무한 최고 평균과 상위 50세트 집중도",
    "",
    "| 버전 | 입력 | 10분 1위 세트 | 1위 평균 | 전체 중앙값 | 최다 포함 | 태양의 눈 |",
    "| --- | --- | --- | ---: | ---: | --- | ---: |",
]
if args.windows:
    lines.insert(3, "\n일반 시드 72의 안정·중간·탐욕 전부 정확 점수가 Windows 검사와 일치했다.")
if args.periods:
    lines.insert(3, "\n1기는 세 번째 피격 시 체력을 보전한다. 2기는 연속 회피 다섯 번째부터 회피마다 12점을 더한다. "
                    "각 기간을 따로 시뮬레이션했다. 시즌 합산 순위는 별도다.")
for version, groups in versions.items():
    for mode, profile in enumerate(profiles):
        ranked = sorted(groups[mode], key=lambda row: -row[6])
        counts = Counter(gift for row in ranked[:50] for gift in row[:3])
        common, freq = counts.most_common(1)[0]
        lines.append(f"| {version} | {profile} | {describe(ranked[0])} | {ranked[0][6]:,.0f} | "
                     f"{median(row[6] for row in ranked):,.0f} | {names[common]} {freq}/50 | {counts[5]}/50 |")
lines += ["", "## 1위 조합의 위험과 생존", "",
          "각 시점의 1위 조합에서 누적 위험(0~6), 평균 점수, 그 시점까지 살아남은 비율을 차례로 표시했다. "
          "시점별로 1위 조합이 다를 수 있다.", "",
          "| 버전 | 입력 | 2분 | 3분 | 10분 |", "| --- | --- | ---: | ---: | ---: |"]
for version, groups in versions.items():
    for mode, profile in enumerate(profiles):
        cells = []
        for k in (4, 5, 6):
            best = max(groups[mode], key=lambda row: row[k])
            cells.append(f"위험 {best[3]} · {best[k]:,.0f}점 · {best[k+3]:.1%}")
        lines.append(f"| {version} | {profile} | " + " | ".join(cells) + " |")
lines += ["", "## 무한에서 같은 길의 대안과 비교", "",
          "다른 두 이름을 고정하고 같은 길에서 중복 없이 교체한 대안의 평균 점수를 뺐다. "
          "각 기프트가 들어간 253세트를 같은 비중으로 평균했다. 양수면 대안보다 점수가 높다. "
          "공명 없는 조건으로만 비교한다.", "",
          "| 기프트 | " + " | ".join(profiles) + " |", "| --- | ---: | ---: | ---: |"]
scores = [matched(g) for g in current[:3]]
previous = [matched(g) for g in old[:3]] if args.baseline else []
if previous:
    lines.insert(-3, "왼쪽은 조정 전, 오른쪽은 조정 후의 점수 차이다.")
for i, name in enumerate(names):
    cells = [(f"{previous[m][i]:+,.0f} → " if previous else "") + f"{scores[m][i]:+,.0f}" for m in range(3)]
    lines.append(f"| {name} | " + " | ".join(cells) + " |")
lines += ["", "## 일반 런에서 조건부 추가점이 한 번도 발동하지 않은 판", "",
          "실제 제안으로 27경로와 시드 1,024개를 검사했다. 각 칸은 미발동 판수 / 획득 판수다. "
          "기본 체력과 상시 보너스는 집계하지 않는다. ‘상시’는 해당 버전에 별도 추가점이 없는 기프트다.", ""]
for label, path, passive in ([("조정 전", args.baseline, set(range(6)))] if args.baseline else []) + [
        ("조정 후", folder, {1, 3})]:
    top = max(old[3] if label == "조정 전" else current[3], key=lambda row: row[4])
    lines += [f"### {label}", "",
              f"별도 순서 지정 시험에서 전부 정확 최고 평균은 {describe(top)} 조합의 {top[4]:,.0f}점이다. "
              f"12,144개 순서를 시드 {min(64, seeds)}개로 비교했다.", "",
              "| 기프트 | " + " | ".join(profiles) + " |", "| --- | ---: | ---: | ---: |"]
    counts, unfired, total = triggers(path)
    if not total:
        raise ValueError(f"Missing low-risk cliff sample in {path}")
    lines.insert(-2, f"일반 전부 정확에서 안정 → 안정 → 탐욕으로 벼랑 끝을 받은 {total}판 중 "
                     f"{total-unfired}판에서 추가점이 발동했다.\n")
    for i, name in enumerate(names):
        cells = ["상시" if i in passive else f"{total[i]-hits[i]:,} / {total[i]:,}" for total, hits in counts]
        lines.append(f"| {name} | " + " | ".join(cells) + " |")
    lines.append("")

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
</style><main><b>GREED　 /　 기프트 조정 비교</b><h1>기프트 조합과 가상 제한</h1>
<p>세 이름을 고르면 그 세 가지를 모두 가진 경우만 제외합니다. 하나만 고르면 그 기프트 전체를 제외합니다. 저장과 게임은 바뀌지 않습니다.</p>
<section><label>버전 <select id="version"></select></label><label>모드 <select id="mode"><option>무한 · 전부 정확</option><option>무한 · 실수 적음</option><option>무한 · 실수 많음</option><option>일반 · 전부 정확</option></select></label>
<label>시점 <select id="time"><option>2분</option><option>3분</option><option selected>10분</option></select></label>
<label>누적 위험 <select id="risk"><option value="-1">전체</option></select></label>
<label>점수 <select id="sort"><option>높은 순</option><option>낮은 순</option></select></label>
<div id="ban"></div><div id="quick"></div><div id="info" role="status"></div>
<small id="impact"></small></section>
<p id="note"></p><label>목록에서 찾기 <select id="find"></select></label>
<div><table><thead><tr><th>순서</th><th>기프트 세 가지</th><th>위험</th><th>평균 점수</th><th id="delta"></th><th>생존율</th></tr></thead><tbody id="list"></tbody></table></div>
<div id="pages"><button id="prev">이전</button><button id="next">다음</button> <span id="page"></span></div>
<small>인위적으로 만든 입력 조건입니다. 사람의 승률이나 보유율을 뜻하지 않습니다. 밴 수치는 기존 조합을 제외했을 때의 결과이며, 재추첨이나 플레이 변화는 포함하지 않습니다. 조합별 평균을 반올림해 표시합니다.</small></main>
<script>
const [names,versions]=PAYLOAD, $=x=>document.getElementById(x), fmt=n=>Math.round(n).toLocaleString('ko-KR');
let page=0;
for(const name of Object.keys(versions))$('version').add(new Option(name,name));
const before=versions['조정 전 · 0accf6'], neutral=Object.values(versions)[0];
const key=a=>(a[0]*24+a[1])*24+a[2];
const index=groups=>groups.map(rows=>new Map(rows.map(a=>[key(a),a])));
const previous=index(before||neutral), next=index(neutral);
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
 const data=versions[$('version').value];
 const m=$('mode').selectedIndex,normal=m===3,t=normal?0:$('time').selectedIndex,k=4+t,r=+$('risk').value;
 const reference=data===neutral&&before?previous:next;
 $('delta').textContent=reference===previous?'조정 전 대비':'조정 후 무공명 대비';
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
  const delta=Math.round(a[k]-reference[m].get(key(a))[k]);
  [page*20+i+1,a.slice(0,3).map(x=>names[x]).join(normal?' → ':' · '),a[3],fmt(a[k]),delta>0?'+'+fmt(delta):fmt(delta),normal?'—':(100*a[k+3]).toFixed(1)+'%'].forEach(x=>tr.insertCell().textContent=x)
 });
 $('prev').disabled=page===0;$('next').disabled=(page+1)*20>=v.length;
 $('page').textContent=v.length?(page+1)+' / '+Math.ceil(v.length/20)+' 쪽':'해당 조합 없음'
}
$('prev').onclick=()=>{page--;draw()};$('next').onclick=()=>{page++;draw()};
document.querySelectorAll('select').forEach(s=>s.onchange=reset);draw()
</script></html>"""
payload = json.dumps([names, versions], separators=(",", ":")).replace("<", r"\u003c")
template = template.replace("64개 시드", f"{min(seeds, 64)}개 시드").replace("256개 시드", f"{seeds}개 시드")
output.write_text(template.replace("PAYLOAD", payload), encoding="utf-8")
summary.write_text("\n".join(lines), encoding="utf-8")
