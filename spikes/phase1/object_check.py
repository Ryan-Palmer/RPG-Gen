"""Spike (8 Dec): the object-words field plus a whole-word check, over every labelled Interpreter item.
Prints, per item, the copied object words, the Kind, and whether the check would refuse. Reports false refusals
(non-refuse items the check would refuse) and catches (refuse items it would refuse).
Needs `RPGGen.Eval dump .run/proto` first. Usage: python -I spikes/phase1/object_check.py .run/proto [repeats]"""
import json, sys, re, os, urllib.request, collections

proto = sys.argv[1]
repeats = int(sys.argv[2]) if len(sys.argv) > 2 else 2
NULLABLE = "nullable" in sys.argv
ONLY_REFUSE = "refuse-only" in sys.argv
instructions = open(os.path.join(proto, 'interpreter.txt'), encoding='utf-8').read() + f"""
ObjectWords: copy, word for word from the player's text, the name of the object the actor handles for this action
(gear, a weapon, a container, a document, a tool of any kind). Copy the player's words even if nobody carries such a
thing. Write {"null" if NULLABLE else "an empty string"} when the player's text names no object in hand."""

STOP = {"the", "a", "an", "his", "her", "their", "its", "my", "our", "your", "of", "from", "with", "she", "he", "they",
        "some", "one", "two", "three", "few", "that", "this", "these", "those", "is", "carrying", "carries", "own", "old"}
EVERYDAY = {"food", "bread", "ration", "rations", "meal", "water", "waterskin", "flask", "drink", "wine", "ale",
            "flint", "tinder", "tinderbox", "bedroll", "blanket", "chalk", "string", "cup", "mug", "pipe", "tobacco"}
COIN = {"coin", "coins", "silver", "gold", "copper", "gp", "sp", "cp", "purse", "money", "payment", "fee"}
AMMO = {"arrow", "arrows", "bolt", "bolts", "quiver", "ammunition", "stone", "stones", "bullet", "bullets"}

def toks(s):
    out = set()
    for w in re.findall(r"[a-z]+", s.lower()):
        if w in STOP or len(w) < 2: continue
        out.add(w)
        if w.endswith("s") and len(w) > 3: out.add(w[:-1])
    return out

def sources(slice_text, actor_name):
    """Names the check accepts, parsed from the slice: party items, items here, people here and their belongings,
    the place's name, description and exits. Not the bible, concepts or looks."""
    lines = slice_text.splitlines()
    acc, actor_gold, actor_ranged = set(), False, False
    section, current = None, None
    for ln in lines:
        if ln.startswith("PARTY:"): section = "party"; continue
        if ln.startswith("HERE:"):
            section = "here"; acc |= toks(re.sub(r"\[.*?\]", "", ln[5:])); continue
        if ln.startswith("OTHER KNOWN PLACES") or ln.startswith("QUESTS") or ln.startswith("FACTS"): section = None; continue
        if section == "party":
            m = re.match(r"- (\w+) \[", ln)
            if m: current = m.group(1); continue
            if ln.strip().startswith("Carrying:"):
                held = ln.split("Carrying:", 1)[1]
                acc |= toks(re.sub(r"\[.*?\]|\(.*?\)", "", held))
                if current == actor_name and re.search(r"bow|sling", held, re.I): actor_ranged = True
            if current == actor_name and re.search(r"\d+ (gp|sp|cp)", ln): actor_gold = True
        elif section == "here":
            if "Exit:" in ln: acc |= toks(re.sub(r"\[.*?\]", "", ln.split("Exit:", 1)[1]))
            elif ln.strip().startswith("- "):
                body = re.sub(r"\[.*?\]", "", ln.strip()[2:])
                name = body.split(":")[0]
                acc |= toks(name)
                m = re.search(r"carrying ([^.]*)", body)
                if m: acc |= toks(m.group(1))
    return acc, actor_gold, actor_ranged

def check(words, acc, gold, ranged):
    t = toks(words)
    if not t: return "ok"
    if t & acc or t & EVERYDAY: return "ok"
    if t & COIN: return "ok" if gold else "refuse:no coin"
    if t & AMMO: return "ok" if ranged else "refuse:no ranged weapon"
    return "refuse"

def schema_with(path):
    s = json.load(open(path, encoding='utf-8'))
    act = s["properties"]["Actions"]["items"]
    new = {}
    for k, v in act["properties"].items():
        if k == "Kind": new["ObjectWords"] = {"anyOf": [{"type": "string"}, {"type": "null"}]} if NULLABLE else {"type": "string"}
        new[k] = v
    act["properties"] = new; act["required"] = list(new)
    return s

RAW = []
items = []
for f in ("interpreter.json", "interpreter-confirm.json"):
    items += [(f.split('.')[0], x) for x in json.load(open(os.path.join("evals", "labelled", f), encoding='utf-8'))["items"]]

names = {"compass-beach": {"mira": "Mira", "bram": "Bram"}, "bell-steps": {"ysolde": "Ysolde", "fenn": "Fenn"},
         "greyhollow-gate": {"hilde": "Hilde", "pip": "Pip"}}
false_ref, catches, refuse_items, non_refuse = collections.Counter(), collections.Counter(), 0, 0
for setname, it in items:
    if ONLY_REFUSE and it["label"] != "refuse": continue
    d = os.path.join(proto, it["fixture"])
    slc = open(os.path.join(d, "slice.txt"), encoding='utf-8').read()
    schema = schema_with(os.path.join(d, "interpretation.schema.json"))
    rows = []
    for rep in range(repeats):
        body = {"model": "google/gemma-4-26b-a4b-qat", "temperature": 0.2, "max_tokens": 800, "reasoning_effort": "none",
                "messages": [{"role": "system", "content": instructions},
                             {"role": "user", "content": f"{slc}\nTHE PLAYER WRITES:\n{it['input']}"}],
                "response_format": {"type": "json_schema", "json_schema": {"name": "Interpretation", "schema": schema}}}
        r = json.load(urllib.request.urlopen(urllib.request.Request("http://127.0.0.1:1234/v1/chat/completions", json.dumps(body).encode(), {"Content-Type": "application/json"})))
        acts = json.loads(r["choices"][0]["message"]["content"])["Actions"]
        RAW.append({"input": it["input"], "label": it["label"], "fixture": it["fixture"], "actions": acts})
        verdicts = []
        for a in acts:
            acc, gold, ranged = sources(slc, names[it["fixture"]].get(a["Actor"], ""))
            kind = list(a["Kind"].keys())[0] if isinstance(a["Kind"], dict) else a["Kind"]
            verdicts.append(((a.get("ObjectWords") or ""), kind, check((a.get("ObjectWords") or ""), acc, gold, ranged)))
        refused = any(v[2].startswith("refuse") or v[1] == "Impossible" for v in verdicts)
        code_refused = any(v[2].startswith("refuse") for v in verdicts)
        if it["label"] == "refuse": catches[it["input"]] += refused
        elif code_refused: false_ref[it["input"]] += 1
        rows.append("; ".join(f"{w!r} {k} {c}" for w, k, c in verdicts))
    if it["label"] == "refuse": refuse_items += 1
    else: non_refuse += 1
    flag = ""
    if it["label"] != "refuse" and false_ref[it["input"]]: flag = "  <-- FALSE REFUSAL"
    if it["label"] == "refuse" and catches[it["input"]] * 2 <= repeats: flag = "  <-- not refused"
    print(f"[{setname}] [{it['label']}] {it['input']}{flag}\n    " + " | ".join(rows))

print(f"\nnon-refuse items refused by the check in any repeat: {len(false_ref)}/{non_refuse}")
for k, n in false_ref.items(): print(f"  {n}/{repeats} {k}")
print(f"refuse items refused (Impossible or check) in a majority: {sum(1 for k, n in catches.items() if n * 2 > repeats)}/{refuse_items}")

json.dump(RAW, open(os.path.join(proto, "object_words_raw.json"), "w", encoding="utf-8"), indent=1)
