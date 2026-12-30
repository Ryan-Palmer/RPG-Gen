# python spikes/told-there-498/score.py <tuning|unseen> <answers.tsv> [bar]   (a sheet tool; no app code)
import sys
D = "spikes/told-there-498/"
rows = lambda f: [l.rstrip("\n").split("\t") for l in open(f, encoding="utf-8") if l.strip()]
a, b = ({r[0]: set(r[1].replace(" ", "").split(",")) - {"NONE"} for r in rows(f"{D}label-{sys.argv[1]}-{n}.tsv")} for n in (1, 2))
shared = [k for k in a if a[k] & b[k]]
plain = [k for k in a if not a[k] and not b[k]]
print("both share a line", len(shared), "| both none", len(plain), "| apart", len(a) - len(shared) - len(plain))
if len(sys.argv) > 2:
    got = {r[0]: (r[1], float(r[2])) for r in rows(sys.argv[2])}
    first = {"unseen": 24, "last": 48}.get(sys.argv[1], 999)
    for bar in [float(sys.argv[3])] if len(sys.argv) > 3 else [0.5, 0.2, 0.1, 0.05, 0.02, 0.01, 0.005, 0.002, 0.001]:
        pick = lambda k: got[k][0] if got[k][1] <= bar else None
        s, p = shared[:first], plain[:first]
        print(f"{bar}: right {sum(pick(k) in a[k] | b[k] for k in s)}, other line {sum(pick(k) is not None and pick(k) not in a[k] | b[k] for k in s)} of {len(s)}; false {sum(pick(k) is not None for k in p)} of {len(p)}")
