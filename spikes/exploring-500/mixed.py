"""#500: do pages with one look won and another lost come to nothing more often than pages with every look won?
1) on the 275 won-look pages that two readers labelled for #303 (builds before #382's note); 2) on newer runs, by what the page made.
Usage: python -I spikes/exploring-500/mixed.py <runs folder>"""
import json, glob, sys, os, re
from collections import Counter
runs = sys.argv[1]
LOOK = {'Investigation','Perception','Insight','History','Arcana','Religion','Nature','Survival','Medicine'}
def looks(page):
    return [x['Checked']['success'] for x in page['Rolls'] if 'Checked' in x and next(iter(x['Checked']['check'].values())).get('skill') in LOOK]
def load(run):
    out = {}
    path = f'{runs}/{run}/pages.jsonl'
    if os.path.exists(path):
        for l in open(path, encoding='utf8'):
            r = json.loads(l); out[r['Scenario'], str(r['Seed']), str(r['Page']['Number'])] = r['Page']
    return out
cache = {}; t = Counter()
for l in open('spikes/won-look-303/labels.txt', encoding='utf8'):
    if not l.startswith('2026') or 'LOST-FOUND' in l: continue
    head, one, two = l.strip().split(' ; '); ident, group = head.split(' ')
    run, *rest = ident.split('|'); pages = cache.setdefault(run, load(run)); page = pages.get(tuple(rest))
    if not page: t['missing'] += 1; continue
    kind = 'mixed' if False in looks(page) else 'all won'
    a, b = one.split()[1], two.split()[1]
    t[kind, 'nothing' if a in 'NK' and b in 'NK' else 'vague' if a in 'NKV' and b in 'NKV' else 'gave'] += 1
print('#303 labels (clue pages left out, they gave):', dict(t))
LASTING = {'ItemCreated','LocationCreated','CharacterCreated','PartyMoved','FactSet'}
note = Counter()
for f in sorted(glob.glob(f'{runs}/202612*/pages.jsonl')):
    name = f.replace('\\','/').split('/')[-2]
    if not re.search(r'(325-dev|433-new|433-open|481-night|281-dev|311e)', name): continue
    era = '481' if '481-night' in name else name.split('-', 2)[-1][:11]
    for l in open(f, encoding='utf8'):
        page = json.loads(l)['Page']; k = looks(page)
        if not k or page.get('Round'): continue
        kind = 'all won' if all(k) else 'mixed' if any(k) else 'all lost'
        clue = any('ClueFound' in e for e in page['Events'])
        note[era, kind, bool(clue or LASTING & {next(iter(e)) for e in page['Events']})] += 1
for era in sorted({k[0] for k in note}):
    print(era, {kind: f"{note[era, kind, False]} of {note[era, kind, False] + note[era, kind, True]} made nothing" for kind in ('all won','mixed','all lost')})
