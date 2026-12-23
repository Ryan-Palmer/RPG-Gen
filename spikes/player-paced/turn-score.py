import json,io
key=json.load(io.open('spikes/player-paced/turn-key.json'))
reads=[{(r['case'],r['version']):r for r in json.load(io.open(f'spikes/player-paced/turn-read-{n}.json',encoding='utf-8'))} for n in (1,2)]
rows=[json.loads(l) for h in (0,1) for l in io.open(f'I:/Repos/RPGGen/evals/runs/20261223-161000-288-arrivals/turn-{h}.jsonl',encoding='utf-8')]
strict={(r['Start'],r['Arm'],r['Turn']):r['Strict'] for r in rows}
for arm in ('new','head'):
    cells=[(i,v) for i in range(24) for v in 'XY' if key[str(i)][v]==arm]
    print(arm)
    for m in ('seen','asks','fits','played','settled'):
        a=[reads[0][c][m] for c in cells]; b=[reads[1][c][m] for c in cells]
        print(f'  {m}: both {sum(x and y for x,y in zip(a,b))}, one {sum(x or y for x,y in zip(a,b))}, r1 {sum(a)}, r2 {sum(b)}; no-for-both {[i for (i,v),x,y in zip(cells,a,b) if not (x and y)] if m!="settled" else [i for (i,v),x,y in zip(cells,a,b) if x or y]}')
    agree=[strict[(i,arm,1)]==(reads[0][(i,v)]['seen'] and reads[1][(i,v)]['seen']) for i,v in cells]
    print('  strict agrees',sum(agree),'differs',[i for (i,v),x in zip(cells,agree) if not x])
    three=[i for i,v in cells if (i,arm,3) in strict]
    print('  with third page',len(three))
