"""#500: the two blind readers against the dice, the state and my labels. Usage: python -I spikes/exploring-500/tally.py <runs folder>"""
import json, glob, sys, re
from collections import Counter
runs = sys.argv[1]; here = 'spikes/exploring-500/'
LOOK = {'Investigation','Perception','Insight','History','Arcana','Religion','Nature','Survival','Medicine'}
def codes(f):
    return {m[1]: m[2].split() for l in open(here + f, encoding='utf8') if (m := re.match(r'(P\d+) ([GVN] [YN] [YN])', l))}
one, two = codes('reader-one.txt'), codes('reader-two.txt')
key = {r[0]: r[1:] for r in (l.rstrip('\n').split('\t') for l in open(here + 'key.tsv', encoding='utf8'))}
print('blocks', len(key), len(one), len(two))
for i, q in enumerate(('GOT', 'PLAIN', 'RISK')):
    a = sum(one[k][i] == two[k][i] for k in key) / len(key)
    p = Counter(one[k][i] for k in key); s = Counter(two[k][i] for k in key); e = sum(p[x] * s[x] for x in p) / len(key) ** 2
    print(q, f'agree {a:.2f} kappa {(a - e) / (1 - e):.2f}', dict(p), dict(s))
pages = {}
for run in {v[1] for v in key.values()}:
    for l in open(f'{runs}/{run}/pages.jsonl', encoding='utf8'):
        r = json.loads(l); pages[run, r['Scenario'], str(r['Seed']), str(r['Page']['Number'])] = r['Page']
mine = {(r[0], r[1]): r[2:] for r in (l.rstrip('\n').split('\t') for l in open(here + 'labels.tsv', encoding='utf8') if not l.startswith('#'))}
def dice(page, only=False):
    r = [(next(iter(x['Checked']['check'].values())).get('skill'), x['Checked']['success']) for x in page['Rolls'] if 'Checked' in x]
    if only: r = [x for x in r if x[0] in LOOK]
    w = {x[1] for x in r}
    return 'no roll' if not r else 'all won' if w == {True} else 'all lost' if w == {False} else 'mixed'
def got(k): return one[k][0] if one[k][0] == two[k][0] else '/'.join(sorted({one[k][0], two[k][0]}))
print('\nlines of #481, by dice, both readers:'); t = Counter()
for k, v in key.items():
    if v[0] == 'lines': t[dice(pages[tuple(v[1:])]), got(k)] += 1
for x in sorted(t.items()): print('  ', *x)
m = Counter((mine[key[k][2], key[k][4]][1], one[k][0], two[k][0]) for k in key if key[k][0] == 'lines'); print('mine, one, two:', sorted(m.items()))
print('\nPLAIN and RISK on lines both readers call N, by dice and whether the state held an answer:'); t = Counter()
for k, v in key.items():
    if v[0] == 'lines' and got(k) == 'N':
        t[dice(pages[tuple(v[1:])]), 'held ' + mine[v[2], v[4]][2], 'plain ' + one[k][1] + two[k][1], 'risk ' + one[k][2] + two[k][2]] += 1
for x in sorted(t.items()): print('  ', *x)
print('\nlooks won and lost together, before the note and after:'); t = Counter()
for k, v in key.items():
    p = pages[tuple(v[1:])]; d = dice(p, True)
    if v[0] != 'lines': t[v[0], got(k)] += 1
    else:
        noted = any('Checked' in x and next(iter(x['Checked']['check'].values())).get('skill') in ('Perception', 'Investigation') and not x['Checked']['success'] for x in p['Rolls'])
        if d in ('mixed', 'all won'): t['481 ' + d + (' note' if noted else ''), got(k)] += 1
for x in sorted(t.items()): print('  ', *x)
