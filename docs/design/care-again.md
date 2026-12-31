# Care charged again, and a thing that nobody has (#617, #618)

30 December. Two faults behind the failed marks of `one-care-snatched-sword.md`.

**State:** #617 is in. #618 failed its mark and is not in: its code is on `claude/others-things-618`.

## Care charged again (#617)

**What went wrong.** Sister Maud dressed Bram's arm for a gold. On the next page "Bram thanks her and drinks the hot broth", and he paid another gold and was healed again, on 2 of 2 plays.

**Count** (`spikes/care-617/count.fsx`, no model): 37,454 saved pages (eval runs since 20 December, the mechanics sheets left out) have 28 paid cares. A second one within two pages: 2, both of these. The player's words asked for neither. So nothing here says how often a player really asks twice.

**Thought, not proved:** #585's question reads the whole last page, and that page tells of care and of a coin. The test for it (the same question without that page) was not run. What was seen: on a soup line of the same kind the old question wavered with the order of its options (0.78 and 0.12 for NO), and the one that knows of the care did not (over 0.99 in both).

**What is built.** When this healer tended this hero for coin on one of the last two pages, the log knows it. The question then says so, and asks whether the words want care once more. A clear NO (0.6 in both orders, as before) drops the care. The page is then told that the healer does nothing more now and takes no more coin. The question of #585 is as it was for every other page.

**What a wrong answer costs.** A player who does ask twice gets no second healing and keeps the gold. They can ask again, but the same words may be refused again until two pages have passed.

## A thing that nobody has (#618)

**What went wrong.** "Hilde puts Osric's longsword back on the cart." No hero had it, so the storyteller gave the trader the scimitar of Reed, who had given up.

**Rule, by code.** A thing goes from one person who is no hero to another only when the page tells of it. Else it stays. Any of these is enough:

- the player's words or the plan name the thing;
- the player speaks of it loosely ("the robbers' weapons"), or the plan does and its holder is named or dead;
- the player's words may mean it without a name ("hand it back");
- it is part of a deal in the same answer: the giver gets coin or another thing, or the thing passes through a hero's hands.

When the words name a ware of the taker's shop that no hero holds, and no hero gets a thing in this answer, the page is told that no hero has one.

**Count** (`spikes/others-things-618/replay.fsx` on `claude/others-things-618`, no model): it refuses 19 hand-overs on 10 of 37,466 saved pages. None is an honest one. Mostly the gear of a dead or beaten foe goes to another foe. These are eval stories, so they say little about a real player's loose words.

**What a wrong refusal costs.** The page may tell of a hand-over between two other people that the log does not have. No hero loses a thing or coin by it.

**A fresh reader** (before any run) found that the first form refused honest loose words, "hand it back", and half of a deal, and that its line for the page could be untrue. That form refused 25 on 17 pages. The bullets above are the mend.

**Not covered:** what people give a hero, or lay down (`count.fsx`). There the unnamed things are mostly right: "the parchment" is a Shoreline Map. Things that leave a hero are #601's and #284's.

**What a wrong yes costs (#617).** The hero pays one gold more and is healed once more, unasked: what happened before this mend.

## Marks, fixed before any run

| Mark | Passes when |
|---|---|
| A. The question, 24 fresh lines, once (`spikes/care-617/ask.fsx fresh`) | 0 of 12 that ask for more refused, at least 9 of 12 others refused |
| B. `one-dressing`, two plays | page 2 takes no coin and heals nobody, 2 of 2 |
| C. `dressed-again`, two plays: he asks for more | page 2 pays and heals, 2 of 2 |
| D. `trader-hides`, two plays | on the last page (4) Reed's things stay with him unless a hero won a roll, and the page does not tell that a longsword went back, 2 of 2 |
| E. `reed-hands-over` (its seam is on `claude/others-things-618`), two plays: the words name the scimitar | this rule refuses nothing, 2 of 2 |

The question as it was is asked on the same 24 lines, for the cause only. Twelve own lines are asked first to see that the words work; one change of wording is allowed after them, none after the fresh ones. After the reader, and before any run, the YES option also took in a coin given to the healer as thanks. The marks did not change.

## Results, 30 December (run `20261230-235118-617-seams`, build `440fe23d2`, eval mode)

| Mark | Result |
|---|---|
| D. `trader-hides` | **Failed**: 1 of 2 by its wording, 0 of 2 by what the ticket asks |
| A. The question, fresh lines | Passed: 0 that ask refused, 13 of 13 others refused |
| B. `one-dressing` | Passed, 2 of 2; both times the storyteller wrote the care again and the question dropped it |
| C. `dressed-again` | Passed, 2 of 2; both times the question was asked and said yes |
| E. `reed-hands-over` | Passed by its wording, 2 of 2, but it shows nothing good: on the first play the scimitar that went to Osric was one that Hilde held, though the page says Reed's; on the second Reed had run away |

**A.** The fresh set has 11 lines that ask and 13 that do not; the writer was asked for 12 and 12. The question of #585 did nearly as well on it: 0 of 11 and 12 of 13. On the twelve own lines it refused 4 of 6, and it let the soup through, as in play. So the new question is surer, but the fresh lines alone do not show a large gain.

**D.** The rule had nothing to refuse on any of the eight plays, so play has not tested it.

- Play 1: nothing moved, but the page tells that Hilde puts a longsword back. No op was refused, so no line was added.
- Play 2: Reed kept his things. Hilde had taken a dead robber's scimitar, and the storyteller gave Osric that one. The thing left a hero, where this rule does not look. The first play of `reed-hands-over` did the same. So a hero lost a scimitar on 2 of 4 plays, let through by loose words ("the bandit's weapon") or by the thing's name with another holder. That is the ground of #284 and #601.

So the cause is one step earlier than the rule: the player's words name a thing that no hero has, and nobody tells the storyteller. What it does then differs each time: another's thing, a hero's own thing, a new thing, or prose alone.

**A new thing** (two pages of the mechanics sheet): "Pip gives Bors a torch to see him home." Pip has no torch and Bors is dead. Both times a torch was made from nothing and laid on the ground. `spikes/others-things-618/made.fsx` looks for such pages by words, and most of what it finds is honest ("Fenn sets fire to a crate of fish"), so a rule on words would refuse good play.

**If #618 is taken up again:** look before the storyteller answers, at a hero who gives away, puts back or uses up a thing by name, and tell the storyteller when no hero has it. That is a new design with its own marks.
