"""#500: the gate's marks from the two readers. Usage: python -I gate-tally.py <key.tsv> <one.txt> <two.txt>"""
import sys, re
from collections import Counter
key = {r[0]: r[1:] for r in (l.rstrip('\n').split('\t') for l in open(sys.argv[1], encoding='utf8'))}
def read(f): return {m[1]: m[2].split() for l in open(f, encoding='utf8') if (m := re.match(r'(P\d+) ([GVN] [YN] [YN] [YN] [TE-] [YN])\b', l))}
R = [read(f) for f in sys.argv[2:4]]; print('blocks', len(key), [len(r) for r in R])
names = ['GOT', 'CLUE', 'WRONG', 'UNDONE', 'WON', 'MORE']
for i, n in enumerate(names):
    a, b = Counter(r[k][i] for k in key for r in R[:1]), Counter(R[1][k][i] for k in key)
    p = sum(R[0][k][i] == R[1][k][i] for k in key) / len(key); e = sum(a[x] * b[x] for x in a) / len(key) ** 2
    print(f'{n:7} agree {p:.2f} kappa {(p - e) / (1 - e) if e < 1 else 1:.2f}', dict(a), dict(b))
for kinds in (('again', 'first'), ('both',), ('again',), ('first',)):
    for arm in ('head', 'new'):
        ks = [k for k in key if key[k][0] == arm and key[k][1] in kinds]; print('\n', arm, kinds, len(ks))
        for i, bad in ((0, 'N'), (0, 'NV'), (1, 'Y'), (2, 'Y'), (3, 'Y'), (4, 'E'), (5, 'Y')):
            hit = [[k for k in ks if r[k][i] in bad] for r in R]; both = [k for k in ks if all(r[k][i] in bad for r in R)]
            print(f'   {names[i]} {bad}: one {len(hit[0])}, two {len(hit[1])}, both {len(both)}', ' '.join(both) if len(both) < 9 else '')
