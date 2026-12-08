"""Spike (8 Dec): Kev's framing (bare action, example-free rules, two criteria) sent to Gemma, to separate the
model from the framing. Kev-4B on the same ten items: 9/10 both times (one miss moved with the wording)."""
import json, urllib.request, collections
STATE = ("Rules of a D&D 5e storybook game. The Dungeon Master calls for a dice roll (an ability check) only when the "
         "outcome is uncertain: the character could fail, and failing would change what happens next. Otherwise the "
         "action simply happens. The party: Fenn, a young wizard from the Academy; Ysolde, a cleric of the drowned "
         "saints. They are in a foggy canal city searching for a stolen church bell.")
ITEMS = [("no_roll", "Fenn reads his spellbook while they wait."), ("no_roll", "Ysolde says a quiet prayer at the shrine."),
         ("no_roll", "Fenn asks the guard for directions to the fish market."),
         ("no_roll", "Ysolde bows to the harbourmaster and asks about the missing bell."),
         ("no_roll", "Fenn pays the gondolier two silver to wait for them."),
         ("roll", "Fenn tries to recall which saint's sigil is carved on the reliquary."),
         ("roll", "Fenn convinces the harbourmaster that they are on official Academy business."),
         ("roll", "Ysolde reads the runes on the sealed door."),
         ("roll", "Ysolde watches the harbourmaster's face to judge whether he is lying."),
         ("roll", "Fenn scours the customs house ledgers for the bell's shipping record.")]
SCHEMA = {"type": "object", "properties": {"Answer": {"type": "string", "enum": ["roll", "no_roll"]}}, "required": ["Answer"]}
score = 0
for want, action in ITEMS:
    votes = collections.Counter()
    for _ in range(3):
        body = {"model": "google/gemma-4-26b-a4b-qat", "temperature": 0.2, "max_tokens": 50, "reasoning_effort": "none",
                "messages": [{"role": "system", "content": STATE},
                             {"role": "user", "content": f"Does this action need a dice roll? Action: {action}\n"
                              "roll: The outcome is uncertain and failing would matter\n"
                              "no_roll: Ordinary and unopposed; it simply happens"}],
                "response_format": {"type": "json_schema", "json_schema": {"name": "A", "schema": SCHEMA}}}
        r = json.load(urllib.request.urlopen(urllib.request.Request("http://127.0.0.1:1234/v1/chat/completions",
            json.dumps(body).encode(), {"Content-Type": "application/json"})))
        votes[json.loads(r["choices"][0]["message"]["content"])["Answer"]] += 1
    got = votes.most_common(1)[0][0]; score += got == want
    print(f"{'ok  ' if got == want else 'MISS'} want {want:7} votes {dict(votes)}  {action}")
print(f"Gemma with Kev's framing: {score}/10")
