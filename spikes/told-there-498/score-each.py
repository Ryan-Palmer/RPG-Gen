# python spikes/told-there-498/score-each.py <tuning|unseen> <each.tsv> [bar]   the pick is the line with the highest least share
import sys, collections
D = "spikes/told-there-498/"
rows = lambda f: [l.rstrip("\n").split("\t") for l in open(f, encoding="utf-8") if l.strip()]
a, b = ({r[0]: set(r[1].replace(" ", "").split(",")) - {"NONE"} for r in rows(f"{D}label-{sys.argv[1]}-{n}.tsv")} for n in (1, 2))
got = collections.defaultdict(dict)
for k, line, name, share in rows(sys.argv[2]): got[name].setdefault(k, []).append((float(share), line))
first = 24 if sys.argv[1] == "unseen" else 999
s = [k for k in a if a[k] & b[k]][:first]
p = [k for k in a if not a[k] and not b[k]][:first]
for name, g in got.items():
    for bar in [float(sys.argv[3])] if len(sys.argv) > 3 else [.3, .5, .7, .8, .9, .95, .98, .99, .995]:
        pick = lambda k: max(g[k])[1] if max(g[k])[0] >= bar else None
        print(f"{name} {bar}: right {sum(pick(k) in a[k] | b[k] for k in s)}, other {sum(pick(k) is not None and pick(k) not in a[k] | b[k] for k in s)} of {len(s)}; false {sum(pick(k) is not None for k in p)} of {len(p)}")
