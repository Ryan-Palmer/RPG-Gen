"""Compare Resolver labelled runs label by label (each outcome carries Results: [label, passed] pairs).
A label on an item counts as right if it passed in a majority of repeats.
Usage: python scripts/compare-resolver.py <base run>[,<base run>...] <new run>[,<new run>...]
Several runs per side are pooled per item and label. Run names are folders under evals/runs."""
import json, sys, collections, os

def load(names):
    hits = collections.defaultdict(lambda: [0, 0])  # (input, label) -> [passed, total]
    for n in names.split(","):
        for line in open(os.path.join("evals", "runs", n, "outcomes.jsonl"), encoding="utf-8"):
            o = json.loads(line)
            item = o["Item"]
            text = item.get("input", item.get("Input")) if isinstance(item, dict) else item
            for label, ok in o.get("Results", []):
                h = hits[(text, label)]
                h[0] += 1 if ok else 0
                h[1] += 1
    return hits

base, new = load(sys.argv[1]), load(sys.argv[2])
by_kind = collections.defaultdict(lambda: [0, 0, 0, 0])  # kind -> base right, base n, new right, new n
for key in sorted(set(base) | set(new)):
    kind = key[1].split(":")[0]
    for side, h, off in ((base, base.get(key), 0), (new, new.get(key), 2)):
        if h:
            by_kind[kind][off] += 1 if h[0] * 2 > h[1] else 0
            by_kind[kind][off + 1] += 1
print("label kind      base      new   (items right in a majority of repeats)")
for k, (br, bn, nr, nn) in sorted(by_kind.items()):
    print(f"{k:14} {br:3}/{bn:<4}  {nr:3}/{nn:<4}")
print()
for key in sorted(set(base) | set(new)):
    b, n = base.get(key, [0, 0]), new.get(key, [0, 0])
    bo, no = b[0] * 2 > b[1], n[0] * 2 > n[1]
    if bo != no or "--all" in sys.argv:
        print(f"{'GAINED' if no and not bo else 'LOST  ' if bo and not no else '      '} [{key[1]}] {key[0][:70]}  {b[0]}/{b[1]} -> {n[0]}/{n[1]}")
