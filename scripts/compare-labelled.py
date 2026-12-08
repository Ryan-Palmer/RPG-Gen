"""Per-item comparison of two labelled runs (docs/evals.md, "Accepting an Interpreter prompt change").
An item counts as right if it is right in at least 2 of its repeats. Usage: compare-labelled.py <base run> <new run>"""
import json, sys, collections, os

def load(run):
    path = os.path.join('evals', 'runs', run, 'outcomes.jsonl')
    hits = collections.defaultdict(list)
    for line in open(path, encoding='utf-8'):
        o = json.loads(line)
        hits[(o['Item']['Input'], o['Item']['Label'])].append(o['Correct'])
    return {k: (sum(v), len(v)) for k, v in hits.items()}

def cls(label):
    return label.split(':')[0]

base, new = load(sys.argv[1]), load(sys.argv[2])
right = lambda hv: hv[0] * 2 > hv[1]
by = collections.defaultdict(lambda: [0, 0, 0])
gained, lost = [], []
for k in base:
    if k not in new: continue
    b, n = right(base[k]), right(new[k])
    c = by[cls(k[1])]; c[0] += b; c[1] += n; c[2] += 1
    if n and not b: gained.append((k, base[k], new[k]))
    if b and not n: lost.append((k, base[k], new[k]))
print(f"{'class':10} {'base':>8} {'new':>8}  (items right in a majority of repeats)")
for c, (b, n, t) in sorted(by.items()):
    print(f"{c:10} {b:>3}/{t:<4} {n:>3}/{t:<4}")
for title, xs in (('GAINED', gained), ('LOST', lost)):
    print(f"\n{title} ({len(xs)}):")
    for (inp, lab), b, n in xs:
        print(f"  [{lab}] {inp}  {b[0]}/{b[1]} -> {n[0]}/{n[1]}")
