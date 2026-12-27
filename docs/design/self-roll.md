# A hero rolls against themself (#542)

27 December, on v2 `2afd647b7`. Paper only: counts on saved runs, no model, no code changed. **Two causes, two small rules.** The bug hunt blamed the hidden name; that is the smaller cause.

## The count

40,638 pages since 10 December, 1,621 contests (`spikes/self-roll-542/self.fsx`). A hero is their own opponent in **76, on 75 pages**, by 39 different lines; 18 of the 76 are since 22 December.

| Who was there, by the log | Contests | Example |
|---|---|---|
| **Nobody at all** | **64** | 30 are one line of a test story: "Fenn insults the nearest guard's mother", and no guard was ever made. 27 hide or creep up on something the page only hints at. 7 others: a shout at a cave mouth, shadows that hold a leg |
| A companion who is helped | 4 | "Bram lunges to grab Mira's hand" |
| **Somebody the players' view hides** | **5** | The Smugglers 1, the Dockside Scavengers 2, the Silent Sentry 2 (no page had shown the sentry: hiding it was right) |
| Somebody in view, and still the hero is named | 3 | "Hilde holds the creature back", with Broken-Back beside her |

The cause of the first row: the Interpreter may choose an opponent only from the people in the state. With nobody there, the only ids left are the heroes'. So a new name rule alone would leave at least 73 of the 76.

## Rule 1: nobody is their own opponent

No honest line needs it: in all 76 the words mean somebody else, a thing, or no opponent at all. Code turns the shape into **the same check at Medium, with no opponent**: "Intimidation against Bram" becomes an Intimidation check, DC 15.

- It is not refused: the player did nothing wrong. 73 of the 76 were rolled, and the pages tell them as tries.
- Medium is what a hidden hero gets today when the opponent is not here (#456), so hiding has one rule.
- **Where:** one code check beside `partyOnly` in `Interpret.answerSteps` and `orderSteps`, before the target question. That question can then still aim the check at somebody who is here. No prompt and no schema changes.
- **Price:** the DC is the same for a guard and for a giant. The story's difficulty still moves it.

Left out: 88 contests are against a **companion**. Many are honest (two heroes argue; a hand is reached for). 17 are a hero who hides, and the companion is the one who looks; at least 2 of those are honest too ("Mira moves quietly through the trees after him"). Not in this change.

## Rule 2: a name that is only a role opens in small letters

**Today** (`PlayersView.opens`, #432): a person's name opens by the whole name as it is written, or by a last word or first name with its capital. Small letters are kept out on purpose: "at low tide" is not the Low Tide, and "the Saltmarsh guild" is not the Saltmarsh Smugglers. A name of two words may end in small letters ("the Saltmarsh messenger"). A name of **one** word has no such way, so "the smugglers" never opens The Smugglers.

**Proposed:** a person whose whole name is one role word (`isRole`: The Smugglers, The Messenger) also opens when a page writes "the smugglers" in small letters, with at most two describing words between, **and** they stand where that page plays, **and** nobody else there has that role. The same number only: "the smuggler" does not open The Smugglers.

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

| | Offline, before it lands | Mark |
|---|---|---|
| A | Saved contests against oneself, through the new check | 76 of 76 become a Medium check of the same skill; 0 left |
| B | The other 1,545 contests | not one changes |
| C | People who open earlier, over all saved stories | exactly the 14; no place or thing; none who stands elsewhere |
| D | Both cassettes | replay as they are |
| E | Tests | "the smugglers" opens The Smugglers here; not from elsewhere, not beside other smugglers, not from "Elara the Smuggler"; all of `SecretNamesTests` stands |

| | With the model, about 2 minutes | Mark |
|---|---|---|
| F | The 10 pages of rule 2, three times each: where the act has an opponent or a target, it is the smugglers, not a hero, a dead man or a bystander | at least 8 of 10 by majority, and pages 21, 22 and 24 of the hunt's story among them |

If C or D fails, rule 1 lands alone: it is the bigger half and does not touch what the players know.
