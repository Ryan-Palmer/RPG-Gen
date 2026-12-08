"""Spike (8 Dec): are roll_odds.py's odds repeatable at temperature 0? Re-asks every cached labelled-set action and
reports the largest change and any threshold (0.7) crossing. Usage: python -I spikes/phase1/roll_odds_repeat.py"""
import json, sys, os
sys.argv.append("fresh")  # don't let the import reuse the cache
here = os.path.dirname(os.path.abspath(__file__))
src = open(os.path.join(here, "roll_odds.py"), encoding="utf-8").read()
src = src.split("import sys\nCACHE")[0]  # only the definitions and the labelled cases
ns = {}; exec(src, ns)
cache = json.load(open(".run/roll_odds_cache.json"))
worst, crossings = 0.0, []
for action in ns["cases"]:
    a, b = cache[action][0], cache[action][1]
    a2, _ = ns["odds"](action, ["ROLL", "NO"]); b2, _ = ns["odds"](action, ["NO", "ROLL"])
    worst = max(worst, abs(a - a2), abs(b - b2))
    if (min(a, b) >= 0.7) != (min(a2, b2) >= 0.7): crossings.append((action, min(a, b), min(a2, b2)))
print(f"labelled actions {len(ns['cases'])}: largest change {worst:.3f}; 0.7 crossings {len(crossings)}")
for c in crossings: print("  ", c)
