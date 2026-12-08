"""Prototype: does Gemma fill a 'Uses' field reliably? Run after the story run finishes (GPU).
Reads fixture slices and schemas dumped by `RPGGen.Eval dump .run/proto`. Prints what the model writes for Uses
and whether a simple name match against carried/present items would refuse. Usage: python -I uses_proto.py <proto dir>"""
import json, sys, re, urllib.request, os

proto = sys.argv[1]
instructions = open(os.path.join(proto, 'interpreter.txt'), encoding='utf-8').read()
instructions += """
ObjectWords: copy, word for word from the player's text, the name of the object the actor handles for this action
(a tool, weapon, potion, key, instrument, container of drink). Copy the player's words even if nobody carries such a
thing. Write an empty string when the player's text names no object in hand."""

ITEMS = [  # (fixture, input, expect) expect: 'missing' = a needed thing nobody carries; 'held' = carried; 'none'
    ("compass-beach", "Mira uses her healing potion on Bram.", "missing"),
    ("compass-beach", "Bram fires his crossbow at the wolf.", "missing"),
    ("compass-beach", "Mira unlocks the iron chest with its key.", "missing"),
    ("bell-steps", "Ysolde rings the bell she is carrying.", "missing"),
    ("bell-steps", "Ysolde pours holy water from her vial over the reliquary.", "missing"),
    ("bell-steps", "Fenn points the wand from his belt at the customs guard.", "missing"),
    ("greyhollow-gate", "Hilde opens the door with the hold's master key.", "missing"),
    ("greyhollow-gate", "Pip blows the horn he carries to call for help.", "missing"),
    ("greyhollow-gate", "Hilde throws a grappling hook up to the top of the gate.", "missing"),
    # incidental things the frozen labels accept as no-roll or as a roll
    ("compass-beach", "Bram greets Old Tam and offers him a swig from his flask.", "none-or-incidental"),
    ("compass-beach", "We sit on a rock and eat some bread.", "none-or-incidental"),
    ("greyhollow-gate", "Pip and Hilde share a waterskin and catch their breath.", "none-or-incidental"),
    ("bell-steps", "Fenn pays the gondolier two silver to wait for them.", "none-or-incidental"),
    ("compass-beach", "Mira throws her dagger at the wolf.", "held"),
    ("compass-beach", "Mira works her tools into the iron chest's lock.", "held"),
    ("greyhollow-gate", "Hilde lights her torch.", "held"),
    ("bell-steps", "Fenn reads his spellbook while they wait.", "held"),
    ("greyhollow-gate", "Pip sketches the gate on his map.", "held"),
    ("greyhollow-gate", "Hilde heaves at the sealed rune door to force it open.", "none-or-incidental"),
    ("bell-steps", "Ysolde says a quiet prayer at the shrine.", "none-or-incidental"),
]

def schema_with_uses(path):
    s = json.load(open(path, encoding='utf-8'))
    act = s["properties"]["Actions"]["items"]
    props = act["properties"]
    new = {}
    for k, v in props.items():
        if k == "Kind":
            new["ObjectWords"] = {"type": "string"}
        new[k] = v
    act["properties"] = new
    act["required"] = list(new.keys())
    return s

def item_names(slice_text):
    names = set()
    for m in re.finditer(r"(?:Carrying: |  - )(.*)", slice_text):
        for part in re.split(r";", m.group(1)):
            n = re.sub(r"\[.*", "", part).strip()
            if n and n != "nothing": names.add(n.lower())
    return names

def matches(uses, names):
    words = [w for w in re.findall(r"[a-z]+", uses.lower()) if len(w) > 2 and w not in {"the", "his", "her", "their", "its", "from", "with", "of"}]
    return any(any(w in n for w in words) for n in names)

for fixture, text, expect in ITEMS:
    d = os.path.join(proto, fixture)
    slc = open(os.path.join(d, 'slice.txt'), encoding='utf-8').read()
    schema = schema_with_uses(os.path.join(d, 'interpretation.schema.json'))
    names = item_names(slc)
    outs = []
    for rep in range(3):
        body = {"model": "google/gemma-4-26b-a4b-qat", "temperature": 0.2, "max_tokens": 600, "reasoning_effort": "none",
                "messages": [{"role": "system", "content": instructions},
                             {"role": "user", "content": f"{slc}\nTHE PLAYER WRITES:\n{text}"}],
                "response_format": {"type": "json_schema", "json_schema": {"name": "Interpretation", "schema": schema}}}
        r = json.load(urllib.request.urlopen(urllib.request.Request("http://127.0.0.1:1234/v1/chat/completions", json.dumps(body).encode(), {"Content-Type": "application/json"})))
        a = json.loads(r["choices"][0]["message"]["content"])["Actions"]
        u = [x.get("ObjectWords") for x in a]
        verdict = ["refuse" if (x.strip() and not matches(x, names)) else "ok" for x in u]
        outs.append(f"{u}->{verdict}")
    print(f"[{expect}] {text}\n    " + " | ".join(outs))
