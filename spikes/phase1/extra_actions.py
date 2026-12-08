"""Spike (8 Dec): rescore saved runs with a rule that drops actions for party members the text does not name.
Usage: python -I spikes/phase1/extra_actions.py (reads evals/runs)."""
import json,re,os,collections,sys
NAMES={'mira':'mira','bram':'bram','ysolde':'ysolde','fenn':'fenn','hilde':'hilde','pip':'pip'}
GROUP=re.compile(r"\b(we|us|our|everyone|everybody|all|together|party|both)\b",re.I)
def named(actor,text): return actor in text.lower() or NAMES.get(actor,actor) in text.lower()
def keep(actions,text):
    if GROUP.search(text): return actions
    k=[a for a in actions if named(a['Actor'],text)]
    return k if k else actions
def rolls(a):
    k=a['Kind']; return isinstance(k,dict) and any(x in k for x in ('Check','Contest','Attack'))
runs=sorted(os.listdir('evals/runs'))
lab=[r for r in runs if r>='20261208-11' and os.path.exists(f'evals/runs/{r}/outcomes.jsonl')]
drops=collections.Counter(); flips=collections.Counter()
for r in lab:
    for l in open(f'evals/runs/{r}/outcomes.jsonl',encoding='utf-8'):
        o=json.loads(l); t=o['Item']['Input']; acts=o['Actions']; k=keep(acts,t)
        if len(k)<len(acts):
            drops[(o['Item']['Label'].split(':')[0],t[:60])]+=1
            L=o['Item']['Label']
            if L=='no-roll':
                flips[('no-roll fixed' if any(map(rolls,acts)) and not any(map(rolls,k)) else 'no-roll same',)]+=1
            elif not L.startswith('refuse'):
                # did a needed roll get dropped?
                if any(map(rolls,acts)) and not any(map(rolls,k)): flips[('ROLL LOST',L,t[:50])]+=1
print('labelled runs',len(lab))
for k,v in sorted(drops.items()): print(v,k)
print(dict(flips))
print('--- story runs: dropped actions')
for r in runs:
    p=f'evals/runs/{r}/pages.jsonl'
    if not os.path.exists(p) or r<'20261208': continue
    n=0
    for line in open(p,encoding='utf-8'):
        pg=json.loads(line).get('Page',{}); t=pg.get('Input',''); acts=pg.get('Actions',[])
        if not t: continue
        k=keep(acts,t)
        for a in acts:
            if a not in k: n+=1; print('  ',r[-12:],'|',t[:60],'| drop',a['Actor'],a['Intent'][:50])
    print(r,'dropped',n)
