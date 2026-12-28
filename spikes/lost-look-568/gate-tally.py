"""#568: the gate's marks. python -I gate-tally.py <key.tsv> <one.txt> <two.txt> [<pairs-key.tsv> <pair one> <pair two>]"""
import sys, re
from collections import Counter
tsv = lambda f: {r[0]: r[1:] for r in (l.rstrip('\n').split('\t') for l in open(f, encoding='utf8'))}
key = tsv(sys.argv[1]); names = ['DEAD', 'CLUE', 'WRONG', 'UNDONE', 'WON', 'MORE', 'RULES']
def read(f): return {m[1]: m[2].split() for l in open(f, encoding='utf8') if (m := re.match(r'(P\d+) ([YN] [YN] [YN] [YN] [TE-] [YN] [YN])\b', l))}
R = [read(f) for f in sys.argv[2:4]]; print('blocks', len(key), [len(r) for r in R])
for i, n in enumerate(names):
    a, b = (Counter(r[k][i] for k in key) for r in R)
    p = sum(R[0][k][i] == R[1][k][i] for k in key) / len(key); e = sum(a[x] * b[x] for x in a) / len(key) ** 2
    print(f'{n:7} agree {p:.2f} kappa {(p - e) / (1 - e) if e < 1 else 1:.2f}')
for kind in ('lost', 'both'):
    for arm in ('head', 'new'):
        ks = [k for k in key if key[k][0] == arm and key[k][1] == kind]; print('\n', arm, kind, len(ks))
        for i, n in enumerate(names):
            hit = [[k for k in ks if r[k][i] in ('E' if n == 'WON' else 'Y')] for r in R]; both = [k for k in hit[0] if k in hit[1]]
            print(f'   {n}: one {len(hit[0])}, two {len(hit[1])}, both {len(both)}', ' '.join(both) if len(both) < 9 else '')
if len(sys.argv) > 4:
    pk = tsv(sys.argv[4]); P = [{m[1]: m[2] for l in open(f, encoding='utf8') if (m := re.match(r'(Q\d+) ([12=])', l))} for f in sys.argv[5:7]]
    pick = lambda q, v: '=' if v == '=' else pk[q][int(v) - 1]
    for r in P: print('pairs', Counter(pick(q, r[q]) for q in pk))
    print('both the same', Counter(pick(q, P[0][q]) for q in pk if P[0][q] == P[1][q]))
