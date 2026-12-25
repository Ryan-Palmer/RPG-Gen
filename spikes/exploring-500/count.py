"""#500: counts over labels.tsv and the saved pages. Usage: python -I spikes/exploring-500/count.py <runs folder> <folder of #481's reading>"""
import json, glob, sys, os
from collections import Counter
runs, reading = sys.argv[1:]
LOOK = {'Investigation','Perception','Insight','History','Arcana','Religion','Nature','Survival','Medicine'}
pages = {}
for f in glob.glob(f'{runs}/*481-night*/pages.jsonl'):
    for l in open(f, encoding='utf8'):
        r = json.loads(l); pages[r['Scenario'], r['Page']['Number']] = r['Page']
def rolls(page):
    return [(next(iter(x['Checked']['check'].values())).get('skill') in LOOK, x['Checked']['success']) for x in page['Rolls'] if 'Checked' in x]
def dice(page):
    r = rolls(page)
    if not r: return 'no roll'
    won = {w for _, w in r}
    return 'all won' if won == {True} else 'all lost' if won == {False} else 'mixed'
key = {k['Code']: k['Scenario'] for k in json.load(open(reading + '/key.json')) if k['Group'] == 'New'}
cited = Counter()
for f in glob.glob(reading + '/out/*.jsonl'):
    for l in open(f, encoding='utf8', errors='replace'):
        if l.strip():
            s = json.loads(l)
            if s['Story'] in key:
                for x in s['Faults']:
                    if x['Code'] == 'dead-end':
                        for p in {q['Page'] for q in x['Pages']}: cited[key[s['Story']], p] += 1
rows = [l.rstrip('\n').split('\t') for l in open(os.path.dirname(os.path.abspath(__file__)) + '/labels.tsv', encoding='utf8') if not l.startswith('#')]
t = Counter(); h = Counter(); c = Counter()
for story, page, kind, result, held, note in rows:
    d = dice(pages[story, int(page)])
    t[d, result] += 1; h[d, result, held] += 1
    if cited[story, int(page)]: c[d, result, held] += 1
print('lines', len(rows))
for d in ('all won', 'mixed', 'all lost', 'no roll'):
    print(f'{d:9}', {r: t[d, r] for r in ('gave', 'vague', 'nothing')})
print('result, held:'); [print('  ', k, v) for k, v in sorted(h.items())]
print('pages a reader called a dead end, by label:'); [print('  ', k, v) for k, v in sorted(c.items())]
print('cited but not labelled:', [k for k in cited if k[0] in {r[0] for r in rows} and not any(r[0] == k[0] and int(r[1]) == k[1] for r in rows)])
