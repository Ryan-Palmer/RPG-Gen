# A walk alone rolls nothing

31 December. Found in the played turn of an act (`act-turn-read.md`, `painted-7`): "We go to Ticket Square." rolled two checks that nobody asked for, and the page left out most of the event that ends the act.

## The count (no model, `spikes/walk-checks/count.fsx`)

Typed or pressed lines that walk to a known place near by, with nothing against it, on every saved run that has a `pages.jsonl`:

| | pages | rolled a check | code took a check off | event given to the page | told |
|---|---|---|---|---|---|
| Only the walk, the old way | 1,561 | 13 (1%) | 511 | 437 | 413 (95%) |
| **Only the walk, walk first (#574)** | **4** | **4** | 0 | 4 | 3 |
| A walk and more, the old way | 106 | 84 | 4 | 4 | 4 |
| A walk and more, walk first | 5 | 2 | 0 | 1 | 0 |

The four walk-first pages are all of my own trial of that night. The old way is mostly the map's button.

#574's own trial had no line that is only a walk. On its 17 goings with an act after them, 13 pages rolled a check on its build and 10 on head (23 heroes and 14). Much of that is right, for the act is now tried at the place. By my reading 2 of the 17 pages hold a check that the words do not ask for, and none of head's (one reader, who knew the builds): a look by a hero with no part in the act, and a search to buy a lantern. In batch 16's own runs, two more: a hero who watches the woods while another shoots. These come from the same note to the Interpreter. Not mended: to change that note is a change of prompt.

## Where the check comes from

From neither the place nor a plan made before the walk. The four lines were played by both ways from the same pages. The old way's plan was "walk toward Windmill Row", no roll. On a page that walks first the Interpreter is told that the walk is done and to plan "what else the words have them do" there. The words have nothing else, so it makes something up: "scans the crowd for the man in blue velvet", "listens to the whispers". Only one of the eight checks used the place's difficulty, and it was set by that check. The old way takes such rolls off (`PartyMove.withoutRolls`); the walk-first way did not.

## The mend

Words that are the going and nothing more (`PartyMove.isOnlyGoing`) press the map's button again. They end at the place's name, and hold no word of manner: "We creep to the mill" is still rolled for. So is "We follow the drag marks to the mill": following tracks is a deed of its own, and of 45 pages that rolled in the old way, 32 had such words (found on lines that I had not written, after the trial; its four lines are not touched). On #574's three fresh sets, 49 goings that its rule sees, one is called only a walk, and rightly. Words with an act after the walk go as #574 built them. No prompt is changed.

## The marks of the trial, written before it

The four saved lines, each from its saved start, four times over on two builds: `head` is `26721ce36`, `new` has the mend. 32 turns, about 6 minutes.

- **T1:** no page of `new` rolls a check (16 of 16).
- **T2:** the event is told on at least 14 of `new`'s 16 pages, and on no fewer than on `head`.
- **T3:** the log has the party at the place named on 16 of `new`'s 16.

## What came

| | head | new |
|---|---|---|
| T1: pages with a check | 15 of 15, two each | **0 of 16** |
| T2: the event is told | 15 of 15 | **16 of 16** |
| T3: the log is at the place named | 15 of 15 | **16 of 16** |

Every mark held. Head's sixteenth turn was cut off by the piece's time limit. The first try played nothing: the script did not compile.

**The trial does not show that the checks cost the event.** Head rolled two on every page and told it on every page: with the night's four, 18 of 19, which is the 95% of the old way. So the half-told event of `painted-7` came once, and why is open. The mend stands for the other reason: nobody asked for those rolls.

## Two gaps that an outside reader found (31 December)

`spikes/walk-checks/bare.fsx`, no model: 17,823 different saved lines typed outside a fight. The sets that are read once only are not opened. The player's own 200 lines were counted by a search for the words.

**1. A walk that the map has no button for.** The place is known and a few steps off, but nobody has been there and another place lies between. The button refuses, so the line went on as an ordinary turn, with its rolls. 9 of the 240 bare walks are such; 2 of them rolled. Now the rolls come off there too (`PartyMove.withoutWalksRolls`), and the move stays the answer's to make. A place that nobody has told the players of keeps the roll: that nothing is rolled would say that it is there.

**2. Bare walks in other words.**

| Words | Saved lines | The player's own | |
|---|---|---|---|
| "OK, we go to ...", also right, well, yes, with a comma | 0 | 0 | taken: they say nothing |
| "... right away", "straight away", "immediately" | 0 | 0 | taken: they say nothing |
| "... for the night" | 0 | 0 | left: a night's rest is more than the way |
| "the mill" for the Old Mill | 0 | 0 | left: "the gate" may be a gate that stands here, so code is not sure. #589's question is for a known place by another name |

So the second gap is rare in what we have saved. Most saved lines come from players that are programs, and they write whole names.
