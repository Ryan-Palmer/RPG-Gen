# Brief for the writer of the blind set (#400)

You write test lines for a storybook game with D&D 5e rules. Work from this page alone: open no other file in the repo, for the
test is only fair if you have not seen the question that will be asked or the notes about it. Invent everything. Use no
names from books, films or games.

**What a line is.** A fight goes on. The player told what the heroes do, and a helper wrote each hero's act as one short
line in the third person. This hero did not strike a blow. They tried something else, the dice say that it worked, and it
did nothing to an enemy (nobody is tricked, hindered, held, disarmed, scared or talked down). What does the hero have
from it? One of these, and only if it is true in the state you give:

- `SEES <foe>`: watched, studied or sized up this enemy, and now sees how it stands and how badly it is hurt.
- `BREATH`: their own breath, calm or focus is back.
- `BOUND <name>`: this person's wound is bound (their own or a friend's; the person is hurt).
- `FOOTING`: up from the ground, or on firm or safe ground.
- `BESIDE <name>`: has reached this friend, or pulled this friend close.
- `HAND <thing>`: a thing that is already theirs is now in their hand.
- `OTHER`: none of these. For example: finds or looks for a thing or a way out, takes or steals a thing that is not theirs,
  learns or remembers a fact, tastes or tests something, makes, opens, lights, breaks or climbs something, calls out,
  signals, hides, plays, prays, or does a thing that no list has.

**Write 60 lines**: 20 whose label is `OTHER`, 8 `SEES`, 7 `FOOTING`, 7 `BOUND`, 6 each of `BREATH`, `BESIDE` and `HAND`.
Mix their order. At least 8 of the `OTHER` lines should lie near one of the list: they name a friend, a wound, a thing or
the enemy, but the act gives none of the list. Vary the length (4 to 35 words), the places, the enemies and the way of
writing: some plain, some florid, some odd, some that also tell what a companion does. Some should start with "tries to" or
"attempts to". Do not copy the words of the list above into the lines.

If a line rightly gives two things of the list, give both as labels (no more than 6 such lines). Never put `OTHER` beside
another label.

**The file** is a JSON list. Every key is needed. Names in the labels are written exactly as in the state.

```json
{ "Id": "blind-01", "Actor": "Orla", "Rolled": "Perception", "Intent": "...",
  "Foe": "Bog Hag",
  "Friends": ["Tobin", "Wren"],
  "Hurt": ["Wren"],
  "Weapons": ["Spear"],
  "Things": ["Brass Whistle"],
  "Labels": ["SEES Bog Hag"] }
```

- `Rolled`: one D&D 5e skill in PascalCase (`SleightOfHand`, `AnimalHandling`) or ability (`Constitution`).
- `Foe`: the enemy the act has to do with, or "" when there is none.
- `Friends`: the other heroes, one to three. `Hurt`: which heroes are wounded, the actor too if so; may be empty.
- `Weapons` and `Things`: what the actor owns, weapons apart from the rest. One or two weapons, up to three things.
- A person or thing that the state does not have can be in the words, but not in a label.
- Names of heroes, foes and things: one to three words, all different.

Read all 60 again at the end: would a careful friend give the same label? If not, change the line.
