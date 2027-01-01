"""The blind set's draw: saved pages on which the question is asked, from 28 December on, one of each story at most, no line that
my earlier counts had listed (<cases.tsv> of page-and-log). Two kinds by code: W, the player's own words name another of the choices and the log stays;
P, only the page names it, or the log moved. Ordered by a hash. Usage: draw.py <list.tsv> <cases.tsv> <out.tsv, holds the lines: keep it in .run>"""
import hashlib, re, sys
rows=[l.rstrip('\n').split('\t') for l in open(sys.argv[1],encoding='utf-8-sig')]
seen={l.split('\t')[8] for l in open(sys.argv[2],encoding='utf-8-sig')}
key=lambda r: hashlib.sha256('\t'.join(['page-place-2']+r[:3]).encode()).hexdigest()
lines,stories,picked=set(),set(),{'W':[],'P':[]}
for r in sorted(rows,key=key):
    run,story,_,before,choices,line,page=r
    log,*others=choices.split(',')[:-2]
    if run<'20261228' or line in seen or line in lines or line.startswith('/') or (run,story) in stories or 'evening' in run: continue
    plain=re.sub(r'"[^"]*"|“[^”]*”',' ',line).lower()
    named=any(re.sub('^the-','',o).replace('-',' ') in re.sub(r"[^a-z ]"," ",plain) for o in others)
    kind='W' if named and log==before else 'P'
    if len(picked[kind])>=70: continue
    lines.add(line); stories.add((run,story)); picked[kind].append(r)
with open(sys.argv[3],'w',encoding='utf-8',newline='\n') as f:
    for kind in 'WP':
        for r in picked[kind]: f.write('\t'.join(r)+'\n')
print({k:len(v) for k,v in picked.items()})
