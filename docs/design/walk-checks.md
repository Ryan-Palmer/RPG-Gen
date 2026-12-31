# A walk alone rolls nothing

31 December. Found in the played turn of an act (`act-turn-read.md`, `painted-7`): "We go to Ticket Square." rolled two checks that nobody asked for, and the page left out most of the event that ends the act.

## The count (no model, `spikes/walk-checks/count.fsx`)

Typed or pressed lines that walk to a known place near by, with nothing against it, on every saved run that has a `pages.jsonl`:

| | pages | rolled a check | code took a check off | event given to the page | told |
|---|---|---|---|---|---|
| Only the walk, the old way | 1,595 | 45 (3%) | 514 | 440 | 416 (95%) |
| **Only the walk, walk first (#574)** | **4** | **4** | 0 | 4 | 3 |
| A walk and more, the old way | 71 | 52 | 1 | 1 | 1 |
| A walk and more, walk first | 4 | 1 | 0 | 1 | 0 |

The four walk-first pages are all of my own trial of that night. The old way is mostly the map's button.

#574's own trial had no line that is only a walk. On its 17 goings with an act after them, 13 pages rolled a check on its build and 10 on head (23 heroes and 14). Much of that is right, for the act is now tried at the place. Now and then a hero with nothing to do gets a look or a listen; so did head. Not mended.

## Where the check comes from

From neither the place nor a plan made before the walk. The four lines were played by both ways from the same pages. The old way's plan was "walk toward Windmill Row", no roll. On a page that walks first the Interpreter is told that the walk is done and to plan "what else the words have them do" there. The words have nothing else, so it makes something up: "scans the crowd for the man in blue velvet", "listens to the whispers". Only one of the eight checks used the place's difficulty, and it was set by that check. The old way takes such rolls off (`PartyMove.withoutRolls`); the walk-first way did not.

## The mend

Words that are the going and nothing more (`PartyMove.isOnlyGoing`) press the map's button again. They end at the place's name, and hold no word of manner: "We creep to the mill" is still rolled for. Words with an act after the walk go as #574 built them. No prompt is changed.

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

**The trial does not show that the checks cost the event.** Head rolled two on every page and told it on every page: with the night's four, 18 of 19. So the half-told event of `painted-7` came once, and why is open. The mend stands for the other reason: nobody asked for those rolls.
