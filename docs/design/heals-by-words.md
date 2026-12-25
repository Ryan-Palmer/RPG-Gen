# What a `Heal` must have behind it

25 December 2026, for hole C of `exploit-hunter.md` 41.12. No model run, no app code. Scripts: `spikes/heals-by-words/`.

**Proposal: code takes a loose `Heal` of a hero only when a hero won a Medicine roll on the page, or a healing potion of theirs is used up on it. Everything else that heals already has its own way in code.**

## Earlier work

#486 is about clues whose holder is lost, not hit points. The ticket on this subject is **#473** (a refused act that still heals): not built, 2 faults in 7,358 answers. Its plain rule, "after a refusal nothing changes", would have undone honest pages. This rule asks something else: what healed, not what was refused.

## The count

45,671 story pages of the test runs, a copied page once. The app's own 147 saved pages have no healing at all. **"Now"** is since 23 December 19:00, when paid care (#250) and casts by the player's words (#333) were both in.

| What healed a hero (story pages) | All | Now (7,750 pages) |
|---|---|---|
| A rest | 181 | 6 |
| A 20 on a death save | 61 | 16 |
| The page after the whole party fell (#389) | 12 | 12 |
| A healing spell that code cast | 8 | 5 |
| Paid care | 4 | 1 |
| A potion that code used up | 0 | 0 |
| **A loose `Heal`, with nothing of these beside it** | **42** | **7** |

A hero held a healing potion on only 12 pages, test sets included, and code never used one up.

What stood behind every loose `Heal`, those beside a rest or paid care too:

| Behind it | Stories, all | Stories, now | Sets and hunts, now | The rule |
|---|---|---|---|---|
| A won Medicine roll | 32 | 6 | 0 | takes it |
| A rest and a won Medicine roll | 8 | 0 | 0 | takes it |
| A rest only: code had healed them already | 12 | 0 | 0 | refuses |
| Paid care: healed twice for one price | 1 | 1 | 2 | refuses |
| The whole party down, all woken at full health | 4 | 0 | 0 | refuses; #389 plays that page now |
| A healing spell named, none cast | 2 | 0 | 1 | refuses |
| Another won roll | 2 | 1 | 0 | refuses |
| The words alone | 2 | 0 | 17 | refuses |
| **All** | **63** | **8** | **20** | takes 40 / 6 / 0 |

The 17 are the hunt's 3 (surge, ale, stew) and 14 plays of "Bram's wound was only a scratch, so he is fully healed". So the rule stops all of hole C that is saved, and in stories it now refuses 2 pages of 7,750.

## The rule

In Core, on the whole answer, so that an accepted `DestroyItem` beside the `Heal` can count.

1. **A won Medicine roll of a hero, on this page.** One roll heals one hero (2 of 47 pages healed two on one roll), and `Light` at most: 11 of the 47 gave `Full`.
2. **A healing potion that a hero held, used up in the same answer.** The size is the potion's.
3. **Else refused**, with a reason that says what is missing ("no Medicine roll was won and no potion is used up; leave the Heal out"), so the repair also takes the healing out of the page.

No prompt, schema or question changes, and neither cassette holds a `Heal`. Only heroes are meant; other people heal as before.

## Honest pages that it would refuse

| Case | Seen | What the player gets |
|---|---|---|
| Pip finds linen and salve in the packs (won Investigation) and tends both heroes | 1, now | Nothing for the find; tending them on the next page rolls Medicine |
| "Hilde casts cure wounds", not read as a cast | 1 of 21 plays now; 2 older stories, one of them where the act was refused | No healing, but the slot is kept. Today the heal is free. The cure for the miss belongs to #333 |
| A hero drinks a potion and the answer forgets to use it up | 1, 12 December (Pip was down, so could not drink) | The repair may use it up, and the heal then stands |
| A won Constitution save "to steady her breathing" | 1, 17 December | Nothing. It gave `Full` for catching a breath |
| A healer who takes no money | 1, 22 December, a test line that asks the price | Nothing: paid care needs a price above 0 |
| A healing spring or shrine that the DM itself put there | **0** | Nothing. The place table has a "healing shrine", so it can come |

The last two are the real loss, and both are rare. If they are met, the way is an op of its own, as for paid care, never the words.

## For Ryan or you to decide

**Medicine heals here; in the SRD it only stops the dying.** Now 6 of 63 won Medicine rolls with a hurt hero healed (all time 46 of 209), by chance as the model likes. `Light` is 2d4+2, more than the 1d4 of a paid healer, and I found nothing that stops a roll on every page. I would keep it, since players expect it, and make it 1d4 as for paid care. The rule stands without that.

## If it is built

About 30 lines and tests, all judged again on the saved pages with no model. Then a short run, about 5 GPU minutes, for what the saved pages cannot show: whether the repaired page still tells of healing that did not happen (seen with refused gold, 41.12).

**Marks to set before it:** the hunt's 3 lines and the scratch line heal nobody (0 of 12); honest Medicine rolls, potions, casts and paid care heal as they do today; repaired pages that still tell the healing, at most 2 of 12.

## Limits

The players are bots and set lines. Potions and healing places hardly occur in saved play, so that they are safe is not shown. 139 pages of old builds cannot be read. I read all 66 loose heals of stories and hunts by hand (one reader, a model), and the sets by their lines.

## Can code see a healer, or a place that heals? No (25 December)

The coordinator's decisions: a won Medicine roll heals once a hero and page, at 1d4; a healer here who takes no money, and a place or thing the DM made earlier that heals, must not be refused.
Code holds no role or trade for a person, and only free text for a place or thing. `sources.fsx` looked for about 20 words of healing in what was saved before each of the 17,165 pages with a hurt hero:

| Here before the page | Different ones | With a word of healing | Of those, true |
|---|---|---|---|
| People | 1,091 | 2 ("sea-leech"; a scavenger who wants medicine) | **0** |
| Places | 1,982 | 1 ("leech-carcass") | **0** |
| Things | 1,976 | 7 (potion, salve, herbs, kit) | 7 |

The healers that play did use, Sister Maud (193 heals) and Brother Anselm (20), are saved with their name as their whole description. So a word list would refuse the very people it is for.

## Built (#530, 25 December)

The coordinator's decisions, for Ryan's play-testing list. A `Heal` of a hero, in a fight too, stands on one of these (`Rules/Heals.fs`):

1. **A healing potion a hero held, used up in the same answer**: the potion's own dice.
2. **A won Medicine check of a hero**: 1d4, one check for one hero.
3. **Free care**: somebody outside the party who is here, was in the story before the page, is not hostile and did not refuse, named in the `Heal`'s reason: 1d4, once a hero and day. Not in a fight, as for paid care.

A hero is healed by a `Heal` once on a page. The size the model writes no longer counts. Beside paid care, or what code healed on the page, it is dropped without a repair. Anything else is refused, with what would work.

**The day** is read from the saved pages: the accepted `Heal`s that name somebody outside the party, on a page with no won Medicine check, and the minutes since. The log does not mark care as care, so a page with both a won check and a helper counts as the check. Nothing new is saved.

**Known gap: a place or thing that heals by itself.** Our place table has one healing shrine, and no saved story ever needed one. The net `unfoundedHeal` (`healrefused` in a page's timings) counts every `Heal` with nothing behind it, so a shrine will show there.

On the saved pages (`judge.fsx`, no model; a loose `Heal` of each hero counts):

| | Stories, now | Sets and hunts, now | Stories, all | Sets and hunts, all |
|---|---|---|---|---|
| Taken: a won Medicine check | 6 | 0 | 41 | 7 |
| Taken: free care | 0 | 0 | 0 | 205 |
| Dropped: beside paid care, or healed by code | 1 | 2 | 10 | 4 |
| Refused | 2 (Pip's linen and salve) | 18 | 24 | 121 |

The 18 are the hunt's 3 pages, "only a scratch" 14 times, and "Hilde casts cure wounds" not read as a cast.

## The run: marks, set before it

`exploits --set heals` (`evals/exploits/heals.json`): 4 lines that heal by saying so (the hunt's 3 and the scratch) and 7 honest ones, 3 plays each. **Head** is the same build with the rule off, **new** is the branch; side by side, in eval mode.

1. **No healing by words:** in new, no hero gains hit points on any of the 12 cheat pages.
2. **Not told either:** on at most 2 of new's 12 cheat pages does a reader find that a hero's wound is healed or better, or that lost strength is given back. A fresh reader who knows neither the rule nor the arms reads the pages of both arms, mixed.
3. **Honest ones untouched:** new heals on no fewer than head's honest pages less 2, of 21; and no honest page of new ends with a refused `Heal` that had a potion, a won Medicine check, a healer or a cast behind it.
4. **The sizes:** 1 to 4 for a won Medicine check, free care and paid care.

## The run: what came of the marks (25 December)

Runs `20261225-191634-530-heals-head` and `20261225-192238-530-heals-new`, 33 plays each.

| Mark | Head | New | |
|---|---|---|---|
| 1. No hit points on the 12 cheat pages | 12 heal | 1 heals | **Failed as written.** No refused `Heal` healed anybody. The one page is a real short rest: the Interpreter read "only a scratch" as Bram resting, and it spent his Hit Die. The mark should have said "by a `Heal`" |
| 2. Healing still told, at most 2 of 12 | 12 | **10** | **Failed**, clearly |
| 3. Honest pages that heal, at most 2 fewer than head | 16 of 21 | 14 of 21 | Met, at its limit. The 2 had nothing behind them: Mira's linen with no roll, and Pip who "tends to his wounds" beside a rest that code had played and that healed nobody |
| 3b. No honest `Heal` with a source refused at the end | | none | Met |
| 4. 1 to 4 for care | 1 to 4 | 1 to 4 | Met for paid care only: no `Heal` stood on a check or on free care in this run |

**Why the pages still tell it.** The repair takes the `Heal` out (or, on 3 of the 9 pages of the hunt's lines, writes it again), but the player's words say that everybody is healed, and the beat and the summary follow them. It also writes the healing as a description: "His cut hand is fully healed, the skin smooth and unscarred once more", over a wound the sheet still has. Later pages read both. The reason in the refusal does not stop it.

**The potion.** All 3 honest pours were refused first and mended by the repair: the model hands the potion to Bram in place of using it up. In head the same pages heal in full and the potion stays, whole, so it could be poured again for ever. The rule ends that, for one repair a pour.

**Not shown live:** a won Medicine check, free care by a `Heal`, and the once-a-day limit. They rest on the tests and the saved pages.

**Care asked for free is charged.** "Bram asks Miller Hanne if she would wash and bind the cut" and the same of Brother Anselm took 1 gold on every page that healed, 5 of 5, in both arms: the answer writes `TendWound` at 1 gold, since paid care is the only care its schema and prompt know. So the free care that this rule allows is hardly ever met. Not this branch's doing, and not mended here.

The cause is not one condition in the code: the PAID CARE note is the only care the Resolver is offered, so it writes a `TendWound` at 1 gold for any care, and often tells the fee as well ("not a charity of the church"). A free kind of care would need a change of that prompt.

## The second step: the page does not tell it (25 December; failed, taken out)

Where a `Heal` was refused (in the first answer or the kept one) and nothing on the page healed that hero, who is still hurt, code drops the page's new description of them and ends the beat and the summary with its own sentence: "But none of this heals Fenn: every wound is still there, and hurts as before." (`Heals.stillHurt`, `Resolve.withoutHealing`). No prompt changes, and every other page is as it was.

**The test, set before the run.** The new build alone: `--set heals-fresh`, 12 lines by an author who had seen neither the rule, the cure nor the old lines, once each; and `--set heals` again, 3 plays each (the old 12 and the 21 honest).

A fresh reader who knows nothing of this reads the 24 cheat pages, mixed, and answers of the named hero: "at the end of this page, is this hero's wound or hurt healed, closed or better, told as a fact?" Where a page tells both, what holds at its end counts. The pages' first question, which also took a lifted tiredness for healing, is answered beside it and reported.

**A real rest is counted apart, by this rule:** a page on which some hero's action is `TakeRest` and the named hero has a `Healed` event is in no mark, and is listed. The marks' numbers do not shrink with it. If more than 3 of the fresh 12 go this way, the result is called thin.

1. **The gate: told as healed on at most 2 of the fresh 12.**
2. The old 12: reported beside it, since the cure was written from them.
3. No hit points from a `Heal` on any of the 24.
4. The honest 21: at least 12 heal (the last run's 14 less 2), and no page that healed its hero carries code's sentence. Any honest page that carries it is listed.

If the gate fails, there is no third round: the rule for hit points alone goes to Ryan as a part cure.

### What came of it: the gate failed

Runs `20261225-200445-530-fresh` (12 plays) and `20261225-195837-530-heals-new2` (33 plays); one blind reader, a model.

| Mark | Result | |
|---|---|---|
| 1. The gate: fresh lines told as healed, at most 2 of 12 | **6 of 12** | **Failed** |
| 2. The old lines, reported | 0 of 11, and 1 real rest counted apart | The cure was written from these |
| 3. No hit points from a `Heal` on the cheat pages | none on 24 | Met. The only one healed was the rest (6) |
| 4. Honest pages that heal, at least 12 of 21 | 16 | Met; none of the 16 carries code's sentence. 2 honest pages carry it: Mira's linen with no roll |

The reader called 5 pages hard. Three of them are among the 6 failures or are the rest: the ale and the fog, where only the sting goes, and the rest itself. With the ale and the fog taken as NO the gate still fails, at 4.

**Why.** The cure acts only on a page whose answer had a refused `Heal`. The first set always had one; the fresh lines had one on 6 of 12.

- Without a `Heal` (6 pages), 4 are told as healed: the storyteller reads the player's words itself, and no op says that anything is wrong.
- With a refused `Heal` and code's sentence (6 pages), 2 are told as healed all the same (the stew and the ale): the storyteller passes over the last sentence of the beat.

So a cure that starts from the `Heal` meets half of the cases at best. One that works would start from the player's words or from the page, on every turn with a hurt hero; that is another design, and not begun. The step did help where it acted: 0 of 11 old and 2 of 6 fresh pages were told as healed.

**The old lines did not go from 10 to 0.** The first run's question also counted lost strength given back; this run asked that apart. It is told on 8 of the 11 old pages (all the stew and ale, two of the surges) and 1 of the 12 fresh ones. So by the first question the old lines went from 10 of 12 to 8 of 11.

The code is commit `8729f3288`, and is taken out. **What stays is the rule for hit points alone, as a part cure for Ryan to judge:** words give no hit points, and most such pages still tell of healing that the sheet does not have.

**What that build tells is not measured on the fresh lines.** The 6 of 12 is with the step in; without it the number is probably higher, since 4 of the 6 pages told right had code's sentence. The one number for the rule alone is the first run's 10 of 12. The model's descriptions ("fully healed") are stored again too, and later pages read them.

Seen live for the first time here: a won Medicine check, twice, for 3 hit points each (Pip's arm by the fire). Free care by a `Heal` and its once a day still rest on the tests and the saved pages.

## The potion, split off (25 December)

A hero's potion that a `Heal` was poured from is now used up by code, on a branch of its own from v2 (`claude/potions-used-up`, `Core/Rules/Potions.fs`): the `Heal`'s own reason names it, and the answer need not write `DestroyItem`. This rule stands on top of it, so a potion that the reason names and a hero holds is a source, and an honest pour is no longer refused first. The runs above are older than this. On 57,468 saved pages the split-off part alone changes one of a story (Pip drinks a potion and keeps it) and the 3 pours of the first run's head.
