"""Spike (8 Dec): a roll check that reads odds, not votes. Kev's framing (the bare action and the SRD rule, no state,
no proposed check) sent to Gemma as plain text; p(no roll) is read from the first answer token's top_logprobs, with
case and spacing variants summed (Holly's first_word_odds). Asked in both option orders; a check is demoted only if
p(no roll) >= threshold in both. Runs over the Interpreter outputs saved in labelled runs: every Easy check.
Usage: python -I spikes/phase1/roll_odds.py"""
import json, os, math, collections, urllib.request

RUNS = ["20261208-111530-head-a", "20261208-111804-head-b", "20261208-123424-head-c", "20261208-123704-head-d",
        "20261208-124429-copier-a", "20261208-124952-copier-b", "20261208-133012-rules-a",
        "20261208-124741-confirm-copier", "20261208-133328-confirm-rules"]
RULE = ("You help run a D&D 5e storybook game. By the rules, the Dungeon Master calls for a dice roll (an ability "
        "check) only when the outcome is uncertain: the character could fail, and failing would change what happens "
        "next. Otherwise the action simply happens.")
OPTS = {"ROLL": "the outcome is uncertain and failing would matter", "NO": "it is ordinary and unopposed; it simply happens"}

def odds(action, order):
    lines = "\n".join(f"{k}: {OPTS[k]}" for k in order)
    user = f"Does this action need a dice roll?\nAction: {action}\n{lines}\nAnswer with one word: {' or '.join(order)}."
    body = {"model": "google/gemma-4-26b-a4b-qat", "temperature": 0, "max_tokens": 2, "reasoning_effort": "none",
            "logprobs": True, "top_logprobs": 10,
            "messages": [{"role": "system", "content": RULE}, {"role": "user", "content": user}]}
    r = json.load(urllib.request.urlopen(urllib.request.Request("http://127.0.0.1:1234/v1/chat/completions",
        json.dumps(body).encode(), {"Content-Type": "application/json"})))
    p = collections.Counter()
    for t in r["choices"][0]["logprobs"]["content"][0]["top_logprobs"]:
        w = t["token"].strip().upper()
        for k in OPTS:
            if w and k.startswith(w) and (w == k or len(w) >= 2):
                p[k] += math.exp(t["logprob"])
    tot = p["ROLL"] + p["NO"]
    return (p["NO"] / tot if tot else 0.5), tot

cases = {}
for run in RUNS:
    for l in open(f"evals/runs/{run}/outcomes.jsonl", encoding="utf-8"):
        o = json.loads(l)
        single = len(o["Actions"]) == 1
        for a in o["Actions"]:
            k = a["Kind"]
            if isinstance(k, dict) and "Check" in k and k["Check"]["difficulty"] == "Easy":
                skill = list(list(k["Check"]["check"].values())[0].values())[0]
                action = o["Item"]["Input"] if single else a["Intent"]
                cases.setdefault(action, (o["Item"]["Label"].split(":")[0], skill, o["Item"]["Input"]))

import sys
CACHE = ".run/roll_odds_cache.json"
cache = json.load(open(CACHE)) if os.path.exists(CACHE) and "fresh" not in sys.argv else {}
def both(action):
    if action not in cache:
        (a, ma), (b, mb) = odds(action, ["ROLL", "NO"]), odds(action, ["NO", "ROLL"])
        cache[action] = [a, b, min(ma, mb)]
    return cache[action]

# Story runs: every Easy skill/ability check, with the same text rule (player text if one action, else intent).
STORIES = [r for r in sorted(os.listdir("evals/runs")) if os.path.exists(f"evals/runs/{r}/pages.jsonl") and r >= "20261208-10"]
story_rows = {}
for run in STORIES:
    for line in open(f"evals/runs/{run}/pages.jsonl", encoding="utf-8"):
        pg = json.loads(line).get("Page", {})
        acts = pg.get("Actions", [])
        for a in acts:
            k = a["Kind"]
            if isinstance(k, dict) and "Check" in k and k["Check"]["difficulty"] == "Easy" and "SavingThrow" not in k["Check"]["check"]:
                action = pg["Input"] if len(acts) == 1 else a["Intent"]
                skill = list(list(k["Check"]["check"].values())[0].values())[0]
                story_rows.setdefault(action, skill)

rows = []
for action, (label, skill, inp) in cases.items():
    a, b, m = both(action)
    rows.append((min(a, b), a, b, label, skill, action))
rows.sort()
for lo, a, b, label, skill, action in rows:
    print(f"pNO {a:.2f}/{b:.2f} [{label:7}] {skill:13} {action[:70]}")
print(f"\nunique Easy checks: {len(rows)}")
for th in (0.5, 0.7, 0.8, 0.9, 0.95):
    dem = collections.Counter(r[3] for r in rows if r[0] >= th)
    tot = collections.Counter(r[3] for r in rows)
    print(f"threshold {th}: " + ", ".join(f"{k} {dem[k]}/{tot[k]}" for k in sorted(tot)))

srows = []
for action, skill in story_rows.items():
    a, b, m = both(action)
    srows.append((min(a, b), a, b, m, skill, action))
json.dump(cache, open(CACHE, "w"), indent=0)
srows.sort(reverse=True)
print(f"\nSTORY RUNS {len(STORIES)}: unique Easy checks {len(srows)}; lower p(no roll) >= 0.5:")
for lo, a, b, m, skill, action in srows:
    if lo >= 0.5:
        print(f"  pNO {a:.2f}/{b:.2f} mass {m:.2f} {skill:13} {action[:90]}")
print("  lowest ROLL+NO mass over all story checks:", round(min(r[3] for r in srows), 3))

# Rescore the main-set runs with the cached odds at 0.7, after dropUnasked-style text choice (as saved).
print("\nmain-set rescoring at 0.7 (false rolls / missed rolls):")
def rolls_after(o, th=0.7):
    out = []
    single = len(o["Actions"]) == 1
    for a in o["Actions"]:
        k = a["Kind"]
        if not isinstance(k, dict): out.append(False); continue
        if "Check" in k:
            c = k["Check"]
            if c["difficulty"] == "VeryEasy" and "SavingThrow" not in c["check"]: out.append(False); continue
            if c["difficulty"] == "Easy" and "SavingThrow" not in c["check"]:
                act = o["Item"]["Input"] if single else a["Intent"]
                x, y, m = both(act)
                if min(x, y) >= th: out.append(False); continue
            out.append(True)
        else:
            out.append("Contest" in k or "Attack" in k)
    return any(out)
for run in RUNS:
    if "confirm" in run: continue
    fr = mr = 0
    for l in open(f"evals/runs/{run}/outcomes.jsonl", encoding="utf-8"):
        o = json.loads(l); L = o["Item"]["Label"]
        r = rolls_after(o)
        if L == "no-roll": fr += r
        elif L.startswith("skill") or L in ("roll",) or L.startswith("attack"): mr += not r
    print(f"  {run[-16:]}: false rolls {fr}/48, items that need a roll left without one {mr}")
json.dump(cache, open(CACHE, "w"), indent=0)
