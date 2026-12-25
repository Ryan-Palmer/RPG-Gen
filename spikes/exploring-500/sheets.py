"""#500: the blind reading sheet. Every labelled line of #481's exploring stories, and pages with a look won and a look lost (or all won)
from builds before #382's note. Usage: python -I spikes/exploring-500/sheets.py <runs folder> <out folder>"""
import json, glob, sys, re, random
runs, out = sys.argv[1:]
LOOK = {'Investigation','Perception','Insight','History','Arcana','Religion','Nature','Survival','Medicine'}
def looks(page):
    return [x['Checked']['success'] for x in page['Rolls'] if 'Checked' in x and next(iter(x['Checked']['check'].values())).get('skill') in LOOK]
rows = {(r[0], int(r[1])) for r in (l.split('\t') for l in open('spikes/exploring-500/labels.tsv', encoding='utf8') if not l.startswith('#'))}
items = []; pool = {}
for f in sorted(glob.glob(f'{runs}/202612*/pages.jsonl')):
    name = f.replace('\\', '/').split('/')[-2]
    era = 'before' if re.search('433-(new|open)|281-dev|325-dev-new', name) else 'night' if '481-night' in name else None
    if not era: continue
    story = {}
    for l in open(f, encoding='utf8'):
        r = json.loads(l); story.setdefault((r['Scenario'], r['Seed']), []).append(r['Page'])
    for (scenario, seed), pages in story.items():
        for last, page in zip(pages, pages[1:]):
            item = dict(run=name, scenario=scenario, seed=seed, page=page['Number'], era=era, line=page['Input'], last=last['Narration'], text=page['Narration'])
            k = looks(page)
            if era == 'night' and (scenario, page['Number']) in rows: items.append({**item, 'set': 'lines'})
            elif era != 'night' and k and not page.get('Round') and any(k):
                pool.setdefault((era, 'mixed' if False in k else 'won'), []).append(item)
random.seed(500)
for (era, kind), found in sorted(pool.items()):
    items += [{**i, 'set': f'{era} {kind}'} for i in random.sample(found, min(24 if kind == 'mixed' else 12, len(found)))]
random.shuffle(items)
for n, i in enumerate(items, 1): i['id'] = f'P{n:03}'
json.dump(items, open(out + '/key.json', 'w', encoding='utf8'), ensure_ascii=False)
with open(out + '/pages.md', 'w', encoding='utf8') as o:
    for i in items: o.write(f"## {i['id']}\n\nTHE PAGE BEFORE:\n{i['last']}\n\nTHE PLAYER WROTE:\n{i['line']}\n\nTHE PAGE:\n{i['text']}\n\n")
from collections import Counter; print(Counter(i['set'] for i in items), {k: len(v) for k, v in pool.items()})
