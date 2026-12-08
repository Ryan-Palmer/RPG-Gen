"""Spike (8 Dec): a separate yes/no call that asks whether an Easy knowledge/social/search check is uncertain.
Runs over the Interpreter outputs saved in labelled runs (the Interpreter request is unchanged), so it measures
the demotion alone. Gate (advisor): demotes the no-roll items (spellbook, prayer, plain asks) and never a check on
a skill, roll or refuse item. Usage: python -I spikes/phase1/uncertain_check.py <run> [<run>...] [variant] [repeats]"""
import json, sys, os, urllib.request, collections
TRIGGER = {"Arcana", "Religion", "History", "Nature", "Persuasion", "Investigation", "Insight", "Deception", "Perception"}
args = [a for a in sys.argv[1:] if a.startswith("2026")]
variant = next((a for a in sys.argv[1:] if a in ("bool", "failure")), "failure")
repeats = int(next((a for a in sys.argv[1:] if a.isdigit()), "3"))

SYS = """You help a D&D 5e storyteller decide whether to roll dice. By the SRD, the DM calls for an ability check only
when the outcome is uncertain: the character could fail, and failing would change what happens next. Nobody rolls
to do something ordinary and unopposed: reading one's own book, saying a prayer, asking a polite question, paying
a fair price. Someone resisting, a real risk, or knowledge that is obscure or hidden makes it uncertain."""
SCHEMA = {
  "bool": {"type": "object", "properties": {"Uncertain": {"type": "boolean"}}, "required": ["Uncertain"]},
  "failure": {"type": "object", "properties": {"IfItFails": {"type": "string"}, "Uncertain": {"type": "boolean"}},
              "required": ["IfItFails", "Uncertain"]},
}[variant]
def ask(text, intent, skill, reason):
    user = f"THE PLAYER WRITES:\n{text}\nTHE ACTION: {intent}\nPROPOSED CHECK: {skill} (Easy), because: {reason}\n" + \
           ("First say in a few words what failing would look like (or 'nothing' if it cannot meaningfully fail), then answer." if variant == "failure" else "Answer.")
    body = {"model": "google/gemma-4-26b-a4b-qat", "temperature": 0.2, "max_tokens": 200, "reasoning_effort": "none",
            "messages": [{"role": "system", "content": SYS}, {"role": "user", "content": user}],
            "response_format": {"type": "json_schema", "json_schema": {"name": "Uncertain", "schema": SCHEMA}}}
    r = json.load(urllib.request.urlopen(urllib.request.Request("http://127.0.0.1:1234/v1/chat/completions",
        json.dumps(body).encode(), {"Content-Type": "application/json"})))
    return json.loads(r["choices"][0]["message"]["content"])

cases = {}
for run in args:
    for l in open(f"evals/runs/{run}/outcomes.jsonl", encoding="utf-8"):
        o = json.loads(l)
        for a in o["Actions"]:
            k = a["Kind"]
            if not (isinstance(k, dict) and "Check" in k): continue
            c = k["Check"]; s = list(list(c["check"].values())[0].values())[0]
            if c["difficulty"] == "Easy" and s in TRIGGER:
                cases.setdefault((o["Item"]["Input"], a["Intent"], s, c["reason"]), o["Item"]["Label"])
res = collections.defaultdict(list)
for (text, intent, skill, reason), label in cases.items():
    votes = [ask(text, intent, skill, reason) for _ in range(repeats)]
    demote = sum(1 for v in votes if not v["Uncertain"]) * 2 > repeats
    res[label.split(":")[0]].append(demote)
    why = votes[0].get("IfItFails", "")
    print(f"{'DEMOTE' if demote else 'keep  '} [{label}] {skill} | {text[:60]} | {why[:60]}")
print(f"\nvariant={variant} repeats={repeats} unique checks={len(cases)}")
for L, xs in sorted(res.items()): print(f"  {L}: demoted {sum(xs)}/{len(xs)}")
