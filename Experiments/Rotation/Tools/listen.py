"""Build an offline Listen.html from the silent -CaptureRun export.

python listen.py <1280x720> <Assets/Resources/GreedLast/RunAudio> <Listen.html>
"""
import argparse
import base64
import csv
from itertools import product
import json
from pathlib import Path
import wave

import numpy as np


def catalog(folder):
    gifts = {}
    with (folder / "first-gifts.tsv").open(encoding="utf-8-sig", newline="") as stream:
        for row in csv.reader(stream, delimiter="\t"):
            index, seed, name, voice, effect, path, *family = row
            index, path = int(index), int(path)
            if index in gifts or path not in range(3) or not (name and voice and effect):
                raise ValueError(f"Invalid gift {row}")
            category = family[0] if family else ("기본", "완벽회피", "위험감수", "리듬·사운드")[index // 6]
            gifts[index] = dict(name=name, voice=voice, effect=effect, path=path, family=category)
    if set(gifts) != set(range(24)):
        raise ValueError("Expected all 24 gifts")
    return [gifts[i] for i in range(24)]


def read_mixes(folder, count):
    # Preserve the actual balances from ScoreLevels, including the empty mix.
    # Never have to play the entire catalogue to keep newly chosen parts in phase.
    mixes = {}
    used = set()
    with (folder / "arrangements.tsv").open(encoding="utf-8-sig", newline="") as stream:
        rows = csv.reader(stream, delimiter="\t")
        names = next(rows)[1:]
        if len(set(names)) != len(names):
            raise ValueError("Duplicate track name")
        for key, *values in rows:
            if len(values) != len(names) or key in mixes:
                raise ValueError(f"Malformed mix {key}")
            active = {i: x for i, x in enumerate(map(float, values)) if x != 0}
            if not active or any(not 0 < x <= 1 for x in active.values()):
                raise ValueError(f"Invalid gain for {key}")
            mixes[key] = active
            used.update(active)
    # The export includes older saved builds with a repeated gift. Check these
    # too, but never allow the interactive picker to add duplicates.
    for size in range(4):
        for picks in product(range(count), repeat=size):
            key = "g" + "-".join(map(str, picks))
            if key not in mixes:
                raise ValueError(f"Missing mix {key}")
            parts = {names[i] for i in mixes[key] if names[i].startswith("Gift")}
            if parts != {f"Gift{gift}-{slot}" for slot, gift in enumerate(picks)}:
                raise ValueError(f"Unexpected gift tracks in {key}")
    return mixes, {i: names[i] for i in sorted(used)}


def samples(folder, audio, name):
    if name == "PyramidRunLoop":
        with wave.open(str(audio / (name + ".wav"))) as song:
            channels, rate = song.getnchannels(), song.getframerate()
            if song.getsampwidth() != 2 or song.getcomptype() != "NONE":
                raise ValueError("Expected PCM16 song")
            raw = song.readframes(song.getnframes())
    else:
        channels, rate = 1, 24000
        data = np.fromfile(folder / "stems" / (name + ".pcm"), "<f4")
        if not 0 < np.abs(data).max() < 1:
            raise ValueError(f"Invalid samples for {name}")
        raw = np.rint(data * 32768).clip(-32768, 32767).astype("<i2").tobytes()
    return [channels, rate, base64.b64encode(raw).decode("ascii")]


PAGE = """<!doctype html>
<html lang="ko"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>GREED · 기프트 합주실</title>
<style>
*{box-sizing:border-box}
body{margin:0;background:#180f21;color:#fff1d4;font:16px/1.45 "Malgun Gothic",sans-serif}
main{max-width:1000px;width:96%;margin:20px auto}
header{padding:22px 26px;position:relative;overflow:hidden;isolation:isolate;
 background:linear-gradient(118deg,#562043,#dc4568);border-radius:18px 18px 0 0}
header:before,header:after{position:absolute;content:"";z-index:-1}
header:before{width:18%;aspect-ratio:1;right:13%;top:12%;border-radius:50%;background:#ffca53}
header:after{inset:0;background:#27182f;clip-path:polygon(0 4%,44% 90%,60% 55%,66% 74%,71% 45%,77% 85%,90% 22%,100% 79%,100% 100%,0 100%)}
h1,h2,p{margin:0}h1{font-size:clamp(23px,4vw,34px);letter-spacing:-.05em}
small{font-weight:700;color:#ffd275;letter-spacing:.1em}
#desk{position:sticky;top:0;background:#27182f;z-index:1;padding:14px 20px;border-radius:0 0 16px 16px}
.bar{display:flex;align-items:center;flex-wrap:wrap;gap:9px}
button{font:inherit;cursor:pointer;color:inherit;border-radius:10px;background:#35233e;
 padding:9px 12px;border:1px solid #573957}
button:hover:enabled{filter:brightness(1.22)}button:focus-visible{outline:3px solid white}
button:disabled{cursor:default;opacity:.5}button[aria-pressed=true]{border-color:var(--c,#ffd275);background:#492842}
#play{background:#ffd275;color:#25152b;font-weight:bold;min-width:115px}
#status{flex:1;text-align:center;font-weight:bold;color:#ffdda1}
.grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px}
#slots{margin:14px 0 8px}#slots button{padding:8px 4px}
.lane{color:var(--c);margin-top:15px;text-align:center}
.lane button{display:block;width:100%;margin-top:7px;text-align:left;border-left:4px solid var(--c)}
.lane button:disabled{opacity:1;background:#201627}
h2{font-size:17px;text-align:center}b{display:block;font-size:16px}em{font-size:13px;font-style:normal}
span{font-size:14px;display:block;color:#fff1d4}p,footer{font-size:14px;color:#dfcde3;word-break:keep-all}
footer{margin:20px 0;text-align:center}
@media(max-width:650px){#desk,header{padding:12px}.bar{gap:6px}#status{order:-1;flex-basis:100%}
button{font-size:14px;padding:8px}#play{flex:1}.grid{gap:4px}b{font-size:14px}
em,p,span{font-size:12px}.lane button{padding:9px 4px;border-left-width:2px;word-break:keep-all;overflow-wrap:anywhere}
h2{font-size:14px}}
</style>
<main><header><small>GREED　/　무한 런</small><h1>기프트 합주실</h1></header>
<section id="desk">
<div class="bar"><button id="play">▶ 재생</button><div id="status" aria-live="polite"></div>
<button id="backing" aria-pressed="false">반주만</button>
<button id="undo">한 번 취소</button><button id="reset">초기화</button></div>
<div class="grid" id="slots"></div>
<p id="hint">재생 후 기프트를 골라 보세요. 위에서 바꿀 자리를 누르면 같은 순서에 다른 악기를 넣어 볼 수 있어요.</p>
</section>
<div class="grid" id="lanes"></div>
<footer>미리듣기 전용　·　기프트 24종　·　게임 저장과 무관<br>
무한 반주 위에 자유롭게 조합해 보세요. 통과음과 함정음, 판정음은 생략했어요.</footer></main>
<script id="data" type="application/json">__DATA__</script>
<script>
const {gifts,mixes,clips,layers}=JSON.parse(document.getElementById('data').textContent);
const $=id=>document.getElementById(id);
const palette=['#73e8cd','#ffd265','#ff9984'];
const picks=[],past=[],buffers=new Map(),sources=new Map();
let slot=0,context,origin,backingOnly=false;
function add(parent,tag,text){
  const el=document.createElement(tag);
  el.textContent=text;
  parent.appendChild(el);
  return el;
}
const lanes=['안정','변주','탐욕'].map((name,i)=>{
  const lane=add($('lanes'),'section','');
  lane.className='lane';
  lane.style.setProperty('--c',palette[i]);
  add(lane,'h2',name+'　위험 +'+i);
  add(lane,'p',['정박 · 체력 증가','엇박 · 점프와 숙이기','연속 공격 · 공명 강화'][i]);
  return lane;
});
const cards=gifts.map((g,i)=>{
  const b=add(lanes[g.path],'button','');
  add(b,'em',g.family+' · '+g.voice);
  add(b,'b',g.name);
  add(b,'span',g.effect);
  b.onclick=()=>{
    if(picks.includes(i))return;
    remember();
    backingOnly=false;
    const append=slot===picks.length;
    picks[slot]=i;
    if(append&&slot<2)slot++;
    update();
  };
  return b;
});
const slots=[0,1,2].map(i=>{
  const b=add($('slots'),'button','');
  b.onclick=()=>{slot=i;update()};
  return b;
});
function remember(){
  past.push([slot,picks.slice()]);
  if(past.length>64)past.shift();
}
$('reset').onclick=()=>{remember();picks.length=slot=0;update()};
$('backing').onclick=()=>{backingOnly=!backingOnly;update()};
$('undo').onclick=()=>{
  const [index,previous]=past.pop();
  slot=index;picks.splice(0,picks.length,...previous);update();
};
function update(){
  if(!picks.length)backingOnly=false;
  $('backing').disabled=!picks.length;
  $('backing').setAttribute('aria-pressed',backingOnly);
  $('backing').textContent=backingOnly?'합주 듣기':'반주만';
  slots.forEach((b,i)=>{
    const g=gifts[picks[i]];
    b.textContent=(i+1)+'　'+(g?g.name:'선택 전');
    add(b,'span',g?g.voice:'—');
    b.disabled=i>picks.length;
    b.setAttribute('aria-pressed',i===slot);
  });
  cards.forEach((b,i)=>{
    b.disabled=picks.includes(i);
    b.setAttribute('aria-pressed',b.disabled);
  });
  const risk=picks.reduce((v,i)=>v+gifts[i].path,0);
  $('status').textContent=(slot+1)+'번째 '+(picks.length>slot?'교체':'선택')+'　·　위험 '+risk+' / 6';
  $('undo').disabled=!past.length;
  $('reset').disabled=!picks.length;
  if(context)mix();
}
function decode(id){
  if(buffers.has(id))return buffers.get(id);
  const [channels,rate,b64]=clips[id],bytes=atob(b64);
  const buffer=context.createBuffer(channels,bytes.length/(channels*2),rate);
  for(let c=0;c<channels;c++){
    const out=buffer.getChannelData(c);
    for(let k=0,j=2*c;k<out.length;k++,j+=2){
      const value=bytes.charCodeAt(j)|(bytes.charCodeAt(j+1)<<8);
      out[k]=(value<<16>>16)/32768;
    }
  }
  buffers.set(id,buffer);
  return buffer;
}
function mix(){
  const active=mixes['g'+picks.join('-')];
  Object.keys(active).forEach(decode);
  const time=context.currentTime+.03;
  if(origin===undefined)origin=time;
  for(const [id,{src,vol}] of sources){
    if(id in active)continue;
    vol.gain.setTargetAtTime(0,time,.015);
    src.stop(time+.10);
    sources.delete(id);
  }
  for(const [id,gain] of Object.entries(active)){
    if(!sources.has(id)){
      const src=context.createBufferSource(),vol=context.createGain();
      src.buffer=buffers.get(id);src.loop=true;vol.gain.value=0;
      src.connect(vol).connect(context.destination);
      // Match the original downbeat, even when a slot changes mid-bar.
      src.start(time,(time-origin)%src.buffer.duration);
      sources.set(id,{src,vol});
    }
    const mute=backingOnly&&layers.includes(id);
    sources.get(id).vol.gain.setTargetAtTime(mute?0:gain,time,.02);
  }
}
const play=$('play');
play.onclick=async()=>{
  play.disabled=true;
  try{
    if(!context){context=new AudioContext();mix();await context.resume()}
    else if(context.state==='running')await context.suspend();
    else await context.resume();
    play.textContent=context.state==='running'?'Ⅱ 일시정지':'▶ 재생';
  }catch(e){$('hint').textContent='Edge나 Chrome에서 다시 열어 주세요.'}
  finally{play.disabled=false}
};
document.addEventListener('visibilitychange',()=>{
  if(document.hidden&&context?.state==='running'&&!play.disabled)play.onclick();
});
update();
</script></html>"""


def build(folder, audio, output):
    gifts = catalog(folder)
    mixes, names = read_mixes(folder, len(gifts))
    clips = {i: samples(folder, audio, name) for i, name in names.items()}
    layers = [str(i) for i, name in names.items() if name.startswith("Gift")]
    payload = json.dumps(dict(gifts=gifts, mixes=mixes, clips=clips, layers=layers), separators=(",", ":"))
    output.write_text(PAGE.replace("__DATA__", payload.replace("<", "\\u003c")), encoding="utf-8")
    print(f"{len(gifts)} gifts, {len(mixes)} mixes, {len(clips)} loops → {output}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for argument in ("folder", "audio", "output"):
        parser.add_argument(argument, type=Path)
    args = parser.parse_args()
    build(args.folder, args.audio, args.output)
