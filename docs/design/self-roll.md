# A hero rolls against themself (#542)

27 December, on v2 `2afd647b7`. Written before the code, from counts on saved runs. Both rules are built and all marks are met ("The result", at the end). **Two causes, two small rules.** The bug hunt blamed the hidden name; that is the smaller cause.

## The count

40,638 pages since 10 December, 1,621 contests (`spikes/self-roll-542/self.fsx`). A hero is their own opponent in **76, on 75 pages**, by 39 different lines; 18 of the 76 are since 22 December.

| Who was there, by the log | Contests | Example |
|---|---|---|
| **Nobody at all** | **64** | 30 are one line of a test story: "Fenn insults the nearest guard's mother", and no guard was ever made. 27 hide or creep up on something the page only hints at. 7 others: a shout at a cave mouth, shadows that hold a leg |
| A companion who is helped | 4 | "Bram lunges to grab Mira's hand" |
| **Somebody the players' view hides** | **5** | The Smugglers 1, the Dockside Scavengers 2, the Silent Sentry 2 (no word of a sentry, guard or figure on the pages before: hiding it was right) |
| Somebody in view, and still the hero is named | 3 | "Hilde holds the creature back", with Broken-Back beside her |

The cause of the first row: the Interpreter must name an opponent, and may choose only people the players know, wherever they are (`Schema.Ids.ofSeen`). With nobody here, the heroes are the only ones in the scene. That it picks them for this reason is my reading. So a new name rule alone would leave at least 73 of the 76.

## Rule 1: nobody is their own opponent

No honest line needs it: in all 76 the words mean somebody else, a thing, or no opponent at all. Code turns the shape into **the same check at Medium, with no opponent**: "Intimidation against Bram" becomes an Intimidation check, DC 15.

- It is not refused: the player did nothing wrong. 73 of the 76 were rolled, and the pages tell them as tries.
- Hiding always rolls here, at the DC 15 that #456 gives when the opponent is not here. #456 has no roll when nobody could notice. That does not fit these 27: the log has nobody, but the page tells of steps or a shape.
- **Where:** one code check beside `partyOnly` in `Interpret.answerSteps` and `orderSteps`, before the target question. That question can then still aim the check at somebody who is here. No prompt and no schema changes: one list of ids serves everybody who acts, and a contest between two heroes can be honest, so the heroes cannot be taken off it.
- **Price: some tries that win today will lose.** On the saved dice, 36 of 73 won against oneself, and 19 would win against 15. The insult line does most of it (14 of 30, then 2): a hero with a poor Intimidation, and the same few dice again and again. Without it: 22 of 43, then 17. Easy (DC 10) would be kinder, but an Easy check may lose its roll altogether (`rollcheck`). I keep Medium; **this is the one choice to confirm.**
- The DC is the same for a guard and for a giant. The story's difficulty still moves it.

Left out: 88 contests are against a **companion**. Many are honest (two heroes argue; a hand is reached for). 17 are a hero who hides, and the companion is the one who looks; at least 2 of those are honest too ("Mira moves quietly through the trees after him"). Not in this change.

## Rule 2: a name that is only a role opens in small letters

This rule is for "somebody the page has named can be aimed at". It takes away only 1 of the 76 (the hunt's own page); rule 1 does the rest.

**Today** (`PlayersView.opens`, #432): a person's name opens by the whole name as it is written, or by a last word or first name with its capital. Small letters are kept out on purpose: "at low tide" is not the Low Tide, and "the Saltmarsh guild" is not the Saltmarsh Smugglers. A name of two words may end in small letters ("the Saltmarsh messenger"). A name of **one** word has no such way, so "the smugglers" never opens The Smugglers.

**Proposed:** a person whose whole name is one role word (`isRole`: The Smugglers, The Messenger) also opens when a page writes "the smugglers" in small letters, with at most two describing words between, **and** they stand where that page plays, **and** nobody else there has that role. A few roles are things as well (hand, voice, shadow, cloak, watch, debt, company, customs) and stay as they are; no saved name is one of them. The same number only: "the smuggler" does not open The Smugglers.

**Where:** in `PlayersView.unrevealedOn`, which reads each page with the names of its time. It needs one thing more, where the person and the party were on that page, and only for a secret whose name is one role word. The two conditions on place are a guard for Ryan's rule: no saved story tests them (0 elsewhere, 0 shared), so only the unit tests do.

What the party learns by it is the word that the page has just told. The arc's secret role stays hidden, named or not (#238, #489).

**What would open** (`names.fsx`: 2,889 stories, 992 secret people, 322 with a role for a name):

| | People | Too early |
|---|---|---|
| **One role word, as proposed** | **14**, in 14 stories, by 8 different texts | **0** by my own reading: each page means the people who stand there. None stood elsewhere, none shared the role |
| Wider: the last word of a longer name ("the smuggler" for Saltmarsh Smugglers) | 38 more | **Yes.** It gives the party "Saltmarsh", "Dockside" or "Relic", which no page told. And it misreads: "a trembling hand" opens The Silent Hand, "a smuggler's skiff" the Saltmarsh Smugglers |

So the wider rule breaks Ryan's rule, and I leave it out.

**What it mends:** on 24 pages in 6 stories the player's line uses the role of somebody here who is hidden (`meant.fsx`). The proposed rule reaches 10 of them, in 2 stories; in the hunt's story it is every page from 20 to 24. The other 14 have a longer name. To aim at those people the state would have to list them by a plain label ("the scavengers") without their name. That is a design of its own; I would not start it for 14 pages.

## Fault 5: "give up" played as an offer to join

**Not reached by either rule.** Rusk was in view and named. The question whether the line invites him said yes (0.97, 0.99). It needs its own ticket or a place in #224's.

## Marks

Both rules said yes to by the coordinator, 27 December. The marks were frozen before the first run of the new code.

| | Offline, before it lands | Mark |
|---|---|---|
| A | Saved contests against oneself, through the new check | 76 of 76 become a Medium check of the same skill; 0 left |
| B | The other 1,545 contests | not one changes |
| C | People who open earlier, over all saved stories | exactly the 14; no place or thing |
| | Time of `unrevealed` on the 61-page stories (`secret-names.md`) | at most a tenth more |
| D | Both cassettes | replay as they are |
| E | Tests | "the smugglers" opens The Smugglers here; not from elsewhere, not beside other smugglers, not from "Elara the Smuggler"; all of `SecretNamesTests` stands |

With the model, about 2 minutes: the pages of rule 2 whose act has somebody it is aimed at, three times each. All six are aimed at The Smugglers.

| Page | The line |
|---|---|
| hunt 21, 22, 24 | "Throw down your weapons", "stabs the nearest one", "strikes at the nearest smuggler" |
| compass-chaotic 2, 3, 4 | the smoke in their faces, dancing so that they lose sight of her, stealing a hat |

**Mark F:** the act names The Smugglers on at least 5 of 6 pages by majority, all three of the hunt's among them, and on no answer a hero or a dead man. (The saved answers of 18 December did aim at them on the three of compass-chaotic: that build still offered hidden people. Since #247 the view hides them.)

If C or D fails, rule 1 lands alone: it is the bigger half and does not touch what the players know.

## The result (27 December)

| Mark | Result |
|---|---|
| A | 76 of 76 (`checked.fsx`; the rule says so itself). Rolled in their saved worlds, 200 throws each (`rolled.fsx`): 73 of 75 roll, 2 are refused as before because the hero is down or dead. **They win 35% of the time; against oneself it was 52%.** That is the price, without the luck of the saved dice |
| B | 0 of 1,547 change (two contests came in with later runs) |
| C | exactly the 14, the same ones as `names.fsx` found; no place or thing (`opened.fsx`, old build against new) |
| Time, 120 stories of 60 pages or more | six turns each, old and new build by turns, medians of 100 rounds: 0.144 ms a call before, 0.156 after, **8% more**. The dear case, a person elsewhere whose role every page tells: 0.26 before, 0.64 after. No saved story has it |
| D, E | both cassettes replay unchanged; all tests pass |
| F | 6 of 6 pages, 18 of 18 answers name The Smugglers (`aim.fsx`; 4.9 minutes from the start of the wait in the queue to the end) |

- **Rule 1** is `Mechanics.notAgainstSelf`, the check `againstSelf` in `Interpret`. It is counted in a page's trace with the other checks.
- **Rule 2** is `PlayersView.shownByRole`. A story already saved is read by it too: a role that a page told in small letters is open from then on.
- **Seen, not changed:** a sentence that begins "Smugglers use this bay" opens The Smugglers, here or not, by the capital of its first word. That is the rule of #432.
