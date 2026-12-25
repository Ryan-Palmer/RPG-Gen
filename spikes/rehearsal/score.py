# #481: the count. python -I score.py <folder with key.json, stories/, out/> ; marks as in story-reading-sheet.md section 4
import json,sys,re,random,collections,glob
F=sys.argv[1]; key={k['Code']:k for k in json.load(open(F+'/key.json',encoding='utf-8-sig'))}
norm=lambda t:re.sub(r'[^a-z0-9]+',' ',t.lower().replace('’',"'").replace('\u2018',"'")).strip()
shown={}
for c in key:
    p=re.split(r'(?m)^## Page (\d+)\s*$',open(f'{F}/stories/{c}.md',encoding='utf-8-sig').read())[1:]
    for n,t in zip(p[::2],p[1::2]): shown[c,int(n)]=norm(t)
R={};ok=bad=0
for f in sorted(glob.glob(F+'/out/*.jsonl')):
    reader=re.split(r'[\\/]',f)[-1][0]
    for l in open(f,encoding='utf-8-sig'):
        if not l.strip(): continue
        d=json.loads(l); fs={}
        for x in d['Faults']:
            keep=[]
            for m in x['Pages']:
                parts=[norm(q) for q in re.split(r'\.\.\.|…',m['Quote']) if norm(q)]
                if parts and all(q in shown.get((d['Story'],m['Page']),'') for q in parts): keep.append(m); ok+=1
                else: bad+=1
            if keep: fs[x['Code']]=dict(x,Pages=keep)
        assert (reader,d['Story']) not in R; R[reader,d['Story']]=dict(d,Faults=fs)
assert all((r,c) in R for r in 'AB' for c in key),[ (r,c) for r in 'AB' for c in key if (r,c) not in R]
codes='ignored puppet dead-end contradiction forgotten no-cause against-dice same-image same-shape same-ending retold same-people empty-person no-talk goes-nowhere vague never-fed too-easy unfair forced tone overwritten unclear other'.split()
sp=lambda r,s,c:R[r,s]['Faults'].get(c,{}).get('Spoil',0)
both=lambda s,c:(sp('A',s,c)+sp('B',s,c))/2
new=[c for c in key if key[c]['Group']=='New']; old=[c for c in key if key[c]['Group']=='Old']
mean=lambda v:sum(v)/len(v)
rnd=random.Random(481); boots=[([rnd.choice(new) for _ in new],[rnd.choice(old) for _ in old]) for _ in range(2000)]
print('quotes found',ok,'not',bad,'| new',len(new),'old',len(old))
print('| # | Code | New | Old | New - old (90%) | New stories with it A/B | Agree on new |')
rows=sorted(codes,key=lambda c:-mean([both(s,c) for s in new]))
for i,c in enumerate(rows,1):
    v={s:both(s,c) for s in key}; d=sorted(mean([v[s] for s in a])-mean([v[s] for s in b]) for a,b in boots)
    a=[sp('A',s,c)>0 for s in new]; b=[sp('B',s,c)>0 for s in new]
    print(f"| {i} | {c} | {mean([v[s] for s in new]):.2f} | {mean([v[s] for s in old]):.2f} | {mean([v[s] for s in new])-mean([v[s] for s in old]):+.2f} ({d[100]:+.2f} to {d[1899]:+.2f}) | {sum(a)}/{sum(b)} | {sum(x==y for x,y in zip(a,b))} of {len(new)} |")
for g,l in (('new',new),('old',old)):
    print(g,'read on A',round(mean([R['A',s]['ReadOn'] for s in l]),2),'B',round(mean([R['B',s]['ReadOn'] for s in l]),2))
for s in new+old:
    k=key[s]; print('\n#####',s,k['Group'],k['Scenario'],k['Seed'])
    for r in 'AB':
        d=R[r,s]; print(f" {r} on {d['ReadOn']} WORST {d['Worst']}\n   BEST {d['Best']}")
        if k['Group']=='New':
            for c,x in sorted(d['Faults'].items(),key=lambda t:-t[1]['Spoil']): print(f"   {x['Spoil']} {c} x{x['Count']}: {x['Note']} | "+' / '.join(f"p{m['Page']} \"{m['Quote']}\"" for m in x['Pages'][:3]))
