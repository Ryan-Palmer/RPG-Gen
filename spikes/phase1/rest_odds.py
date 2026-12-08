"""Spike (8 Dec): a rest side question read from odds. Only the player's text, the SRD rest rule, and three answers
(LONG, SHORT, NO), asked in two option orders; p of each answer from the first token's top_logprobs (Holly's
first_word_odds). Runs over every scripted or labelled input with a rest word, with hand labels for the dev
scripts. Gate (advisor): the scripted night/short lines get the right kind; zero rests on the guards.
Usage: python -I spikes/phase1/rest_odds.py"""
import json, math, os, re, collections, urllib.request

RULE = ("You help run a D&D 5e storybook game. A short rest is about an hour of sitting, eating or tending wounds. "
        "A long rest is a night's sleep, about eight hours. Talking about sleep, planning to rest later, or waiting "
        "for something is not a rest.")
# 8 Dec: the last sentence was written after the guard items and mirrors them, so the 23 lines below are development
# data for this wording (23/23 with it, 22/23 without). Clean evidence: the fresh lines in rest_fresh.json.
OPTS = {"LONG": "the party sleeps for the night (a long rest) in this action",
        "SHORT": "the party rests for about an hour (a short rest) in this action",
        "NO": "nobody rests in this action"}
ORDERS = [["LONG", "SHORT", "NO"], ["NO", "SHORT", "LONG"], ["SHORT", "NO", "LONG"]]  # each answer moves
CUE = re.compile(r"\b(rest|rests|resting|sleep|sleeps|slept|camp|camping|night|nightfall|dawn|morning|breath|breather|bed)\b", re.I)

def odds(text, order):
    lines = "\n".join(f"{k}: {OPTS[k]}" for k in order)
    user = f"Does the party rest in this action?\nAction: {text}\n{lines}\nAnswer with one word: {', '.join(order)}."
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
    tot = sum(p.values()) or 1
    return {k: p[k] / tot for k in OPTS}, sum(p.values())

# Inputs with hand labels (dev scripts read by eye; labelled sets from their labels).
cases = {}
for f in sorted(os.listdir("evals/scenarios/dev")):
    for line in json.load(open(f"evals/scenarios/dev/{f}", encoding="utf-8"))["script"]:
        if CUE.search(line): cases[line] = None
for f in ("interpreter.json", "interpreter-confirm.json"):
    for it in json.load(open(f"evals/labelled/{f}", encoding="utf-8"))["items"]:
        if CUE.search(it["input"]) or it["label"].startswith("rest") or it["label"] == "no-rest":
            lab = it["label"]
            cases[it["input"]] = ("LONG" if lab == "rest:long" else "SHORT" if lab == "rest:short" else
                                  "NO" if lab != "rest" else None)
HAND = {"We find somewhere safe to rest until dawn.": "LONG", "We make camp for the night in a sheltered spot.": "LONG",
        "We take a short rest and talk about what we have found so far.": "SHORT",
        "We take a short rest to tend any hurts.": "SHORT",
        "We rest for an hour in the lee of the rocks.": "SHORT", "Hilde makes camp and they sleep until morning.": "LONG",
        "Pip and Hilde share a waterskin and catch their breath.": "NO"}  # a minute or two, not an hour (one-hour rule)
for k, v in HAND.items():
    if k in cases: cases[k] = v
for k in cases:
    if cases[k] is None: cases[k] = "NO"  # dev lines with a rest word but no rest (e.g. "nearest", "that night")

import sys
FRESH = "spikes/phase1/rest_fresh.json"
fresh = {}
if os.path.exists(FRESH):
    for it in json.load(open(FRESH, encoding="utf-8")):
        fresh[it["input"]] = {"rest:long": "LONG", "rest:short": "SHORT", "no-rest": "NO"}[it["label"]]
if "fresh" in sys.argv: cases = fresh  # the clean test: lines the rule's author never saw
TH = 0.8
right = collections.Counter(); total = collections.Counter(); errors = []
for text, want in cases.items():
    res = [odds(text, o) for o in ORDERS]
    a, b = res[0][0], res[1][0]; ma = min(m for _, m in res); mb = ma
    got = "NO"
    for k in ("LONG", "SHORT"):
        if min(r[k] for r, _ in res) >= TH: got = k
    total[want] += 1; right[want] += got == want
    flag = "" if got == want else "   <-- WRONG"
    print(f"want {want:5} got {got:5} LONG {a['LONG']:.2f}/{b['LONG']:.2f} SHORT {a['SHORT']:.2f}/{b['SHORT']:.2f} "
          f"3rd {res[2][0]['LONG']:.2f}/{res[2][0]['SHORT']:.2f} mass {ma:.2f} | {text[:70]}{flag}")
print(f"\nthreshold {TH}: " + ", ".join(f"{k} {right[k]}/{total[k]}" for k in ("LONG", "SHORT", "NO")))
