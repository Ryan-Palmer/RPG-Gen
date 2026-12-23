import json,io
key=json.load(io.open('spikes/arrival-335/key.json'))
reads=[{(r['case'],r['version']):r for r in json.load(io.open(f'spikes/arrival-335/arr-read-{n}.json',encoding='utf-8'))} for n in (1,2)]
for arm in ('new','head'):
    cells=[(i,v) for i in range(7) for v in 'XY' if key[str(i)][v]==arm]
    print(arm)
    for c in cells:
        a,b=reads[0][c],reads[1][c]
        print('  case',c[0],'first',a['first'],b['first'],'again',a['again'],b['again'],'before',a['before'],b['before'],'reached',a['reached'],b['reached'],'fits',a['fits'],b['fits'])
    reached=[c for c in cells if all(r[c]['reached'] for r in reads)]
    once=[c for c in reached if all(r[c]['first'] is not None and not r[c]['again'] for r in reads)]
    print('  reached',len(reached),'told exactly once',len(once),'twice',sum(any(r[c]['again'] for r in reads) for c in cells),
          'before',sum(all(r[c]['before'] for r in reads) for c in cells),
          'fits',sum(all(r[c]['fits'] for r in reads) for c in once),'of',len(once))
