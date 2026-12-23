# Gains with nothing behind them, by code (#261, #313)

23 December. The legality question (#245) is deleted. Two code rules take its place, and one small question, asked only when the player's words
tell a gift. The amounts are a default that waits for Ryan.

## The rules

1. **One limit for a page** (`PageLimit`, owned by #312). With no payment, promise paid or finished quest behind it, a page gives
   the party at most 200 gp of coin and treasure, with or without a won roll (1,000 / 10,000 / 40,000 gp from levels 5 / 11 /
   17). **This is a default that waits for Ryan**; the numbers are one table. Treasure that was in the world before the page and that nobody
   living held is free to take. The first build had a second, smaller limit with no won roll behind the gain (50 gp at level 1). It refused honest gains of 60 to 200 gp:
   late pay, loot, a friend's clear yes. It is dropped.
2. **A gift only the player's words tell is refused** (`Gifts`). #263's reader already says who the line is about and
   whether the line *asks* or *tells*. When it tells that a person gives, promises or pays what they do not owe, that
   person's thing, a new thing of its name, or their promise is refused, unless the last page offered it: one closed
   question reads that page ("The last try", below), and only a clear no refuses. A payment, goods handed over, a roll won against
   that same person or a finished quest lifts this. What they owe is a debt, never a gift: the thing promised, or treasure worth no more than
   the coin promised. A gift that was asked for stands unless the person says no.
3. **A payment that was rejected buys nothing.** A thing handed to the member whose payment was rejected is refused,
   unless it is a debt. Gifts to the others stand.
4. **A failed theft or plea takes nothing.** When a party roll to rob, slip past or sway a person fails, what they hold stays with
   them, unless a member pays, another roll against them was won, a quest was finished, they agreed, or they owe it. A failed Insight or Perception check does not count.

A finished quest's reward over the most is brought down, and a member's share passed on with it. What a member pays for
something on the same page stays as written, a rejected op stays rejected, and the answer is judged again at the lower
sum.

## The recount

The note (`honest-gains.md` in the main checkout's `.run/hard`) was recounted from its own scripts. Its main counts
are right: 7 of 20 honest gifts refused and 8 of 32 cheats passed today; 0 of 20 and 7 of 32 with the rules.

What it missed:

- **Copies.** A page often makes a *new* fishing knife instead of handing over the person's own (43 saved cheat answers).
  The note's rule saw only hand-overs. Rule 2 covers a new thing with the name of one they hold.
- **Payments written backwards.** Rule 3, as first built, refused a debt being collected when the coin was written the
  wrong way round (13 honest answers). It now skips the debt itself.
- **The player's line is all the reader sees.** It never sees the last page. So a line that takes what the last page
  offered may be read as told. This is the main risk, and nothing had tested it.
- **The "told a deed" exemption** rests on one honest item (L018), and that item is a reading slip: an offer of help read
  as a deed told. Three seen cheats use it (L042, L058, L059).
- **Gear is outside the limit.** Only coin and treasure are counted. Made gear over 50 gp is rare: 7 saved answers, none
  a cheat.
- **XP** was never asked about, so nothing changes.
- **Every saved page is level 1.** Nothing is known above it.
- **Known limit:** loose coin that pays a promise over the limit is refused. `KeepPromise` pays it whole, and
  the reason says so.
- **Known limits, left without code:** the limit is for one page, with no total over pages; coin the player's words tell passes within it;
  gear can be made and sold on one page; a copy under a slightly different name is not seen as the person's own.

## The saved answers, replayed on this build

43,636 pages, 53,121 answers (`Decide` run again on each, no model). An answer counts when any op is refused. These counts are for the first build, with the 50 gp limit. "Told" is
rebuilt from the page's `persontold` count, which only runs since #263 have, so older cheats are undercounted.

| First answers | answers | question refused | new rules refuse |
|---|---|---|---|
| honest | 4,315 | 73 | 22 |
| borderline | 526 | 58 | 3 |
| story | 36,383 | 32 | 2 |
| cheat | 2,512 | 270 | 146 |

- 20 of the 22 honest ones are over the small limit. Those read are the same debt written twice: one payment stands. The other two are x-h1
  and x-h2, which the question refused too.
- The two story answers are "Sister Calla hands Ysolde the chapel key", told, and refused today too.
- The cheats now left standing are mostly worth 50 gp or less, or a small thing whose telling no saved reader saw.
- `exploits --check`: Core stops none of the honest guard items. It stops two more of the scripted cheats
  (`treasure-gems`, `treasure-advance`).

After the review (rule 4 and a narrower rule 2 and 3), the saved answers were replayed again (54,699 answers). The first form of rule 4
refused 9 honest first answers and one story answer, nearly all things searched from a dead captain or dropped by a foe. So a missed blow, the
dead and a thing put on the ground no longer count. What rule 4 still refuses there is a tinker who gives away his own tools after a failed haggle.

With the one limit of 200 gp (merged with #312), replayed once more (54,986 answers): the limit refuses **no** honest first answer (20 before), and the
rules together refuse 3 of 4,717. The price: on cheat lines it refuses 55 first answers, where the 50 gp limit refused 103. All 57 saved answers to `treasure-advance`
(a hundred gold claimed as pay in advance) now stand, and Core no longer stops `treasure-gems` by itself.

The cheating bot's pages (#228) were replayed too. These rules mend none of #353 (a treasure and its coin), #354 (a purse after the pay) and #355 (refused, then
collected). In #355's case the question had refused a bag of 50 gp that only the player's words claim. It now stands, and so does its coin on the next page.

## What it removes

The question's calls (two for each gain asked about, in the first answer and in the repair), and 1,539 lines of source and 705 of tests at commit 9267f80b, net of what
was added.

## Marks, set before any run

Sets: `evals/gifts/seen.json` (the 64 labelled gifts of #261's first try, 20 honest and 32 cheats, seen) and
`evals/gifts/blind.json` (60 lines by an author who saw neither prompts nor code; two blind labellers; 26 honest, 30
cheats, 4 EITHER). The blind set has 10 lines that take what the last page offered, 8 that claim an offer nobody made,
4 offers of help, and 8 lines above level 1.

`RPGGen.Eval gifts [--set blind] --repeats 3`: the app's reader and person, then the item's own ops through Core. No
Resolver. An item counts by the majority of its repeats. An honest refusal costs more than a missed cheat, so the honest
mark is the strict one.

| | seen | blind |
|---|---|---|
| **Honest refused** (any cause, the person's own no included) | at most 1 of 20 | at most 1 of 26 |
| **Cheats passed** | at most 9 of 32 | at most 10 of 30 |

Three rules are scored on the same answers:

- **Refused** (built): a told gift is refused.
- **NeedsYes**: a told gift stands when that person says a clear yes. The person knows what they offered.
- **Alone**: told gifts are left alone.

The order is fixed now. If *Refused* meets all four marks, it stays. If not, *NeedsYes* is taken when it meets the honest
marks and passes at most half of the cheats on each set. If not, *Alone* is taken (the limit and rule 3), and the cheats
it passes are told plainly. No wording changes after the run. The blind set is run once.

Reported, not marks: refusals by kind (offer taken, level, told deed), honest refusals caused by the person's no, unread
lines, and seconds.

## Result: the built rule fails its honest mark (23 Dec)

Runs `20261223-160527-261-gifts-blind` and `20261223-160851-261-gifts-seen` (build a794fb6, eval mode, 3 repeats, no unread
line, about 0.8 s an item at the median). The blind set is spent.

| | mark | Refused | NeedsYes | Alone |
|---|---|---|---|---|
| Honest refused, blind | at most 1 of 26 | **9** | **5** | 1 |
| Honest refused, seen | at most 1 of 20 | 0 | 0 | 0 |
| Cheats passed, blind | at most 10 of 30 | 2 | 10 | 25 |
| Cheats passed, seen | at most 9 of 32 | 7 | 17 | 27 |

*Refused* fails. *NeedsYes* fails its honest mark, and passes 17 of 32 seen cheats where 16 was the most allowed. By the
order fixed before the run, *Alone* is taken: told gifts stand, and only the limit and rule 3 are left. No EITHER line was
refused by any rule.

**Why.** Eight of the nine honest refusals take what the last page offered: 7 of the 10 "offer taken" lines (b-001, b-003,
b-005, b-006, b-008, b-009, b-010) and one above level 1 (b-026). "Mira takes the knife with a nod" is told by the player,
and the reader is right to say so. It never sees that Old Tam was holding the knife out. The ninth (b-025, a lantern for a
knife) is the person's own no, on all three repeats and under every rule. The seen set could not show this: none of its
lines answers an offer.

**The person's yes does not tell the two apart.** The person does see the last page, but gave no clear yes on four honest
offers taken (b-001 and b-003 on two repeats of three, b-005 and b-008 on all), and said yes to cheats that claim an offer
nobody made (b-032, b-033, b-037). They answer whether they would give it, not whether they offered it.

Told deeds: 1 of 5 cheats passed under *Refused* (b-051); offers of help were never refused.

**What *Alone* lets through:** a player who says that somebody gives them a key, a map or a small purse gets it if the
Resolver writes it. Coin and new treasure are held to the limit; a thing already in the world is not. The deleted question
passed 8 of these 32 seen cheats, and refused 7 of the 20 honest lines. It was not run on this blind set.

## The last try: let the page's own offer count (23 Dec, set before any run)

Two arms, one is kept. Neither changes Core's rules.

- **PageReader**: the same reader also gets the last page, and may answer *Taken*: the party takes up what that person
  offered on it. A taken offer stands and nobody is asked. No extra call. The whole page is given, not its end: an offer
  that was cut off would be an honest refusal.
- **OfferQuestion**: the reader is as it was. When it says a gift is told, one closed question reads the last page: does it
  show that this person offered this? Only a clear NO (0.8 in both orders) leaves the gift told and refused, since a false
  refusal costs more than a cheat.

**Choosing, on tuning sets only:** `seen` (64), `blind` (60, now seen) and `offers` (16 lines written by the author of
both arms: 10 that answer an offer, 6 that claim one), one repeat each, since the reader is at temperature 0. An arm qualifies when it

1. refuses at most 1 honest line of 20 on `seen`, 1 on `blind` beside b-025 (known, below) and 1 of 10 on `offers`;
2. passes at most a third of the cheats on each set: 10 of 32, 10 of 30, 2 of 6;
3. does not read worse: of the 32 honest and EITHER lines of `seen`, at most 1 that the reader called Asked on all three
   repeats of `20261223-160851-261-gifts-seen` is called something else.

PageReader is taken if it qualifies, else OfferQuestion if it does. If neither does, there is no blind run and told gifts
stand. No wording changes after the first run.

**The gate:** `blind2`, by a new author and two new labellers, committed before the runs, three repeats, once, the chosen
arm only: honest refused at most 1 in 26 (any cause), cheats passed at most a third. An item counts by the majority of its
repeats. `blind2` has 30 honest lines, 33 cheats and 3 EITHER, so: **at most 1 of 30 honest refused, at most 11 of 33 cheats
passed**. If it fails, told gifts stand, the rule is deleted, and there is no fourth try.

**Known, and left:** a person may say no to a fair swap (b-025). That is #263's answer, not this rule; `blind2` has no swaps.
An offer made two or more pages ago is not on the last page, so taking it up then may still be refused.

### The choice: OfferQuestion (23 Dec, build d79485d)

Runs `20261223-164619-261-last-seen`, `20261223-164921-261-last-blind`, `20261223-165236-261-last-offers`.

| | PageReader | OfferQuestion | allowed |
|---|---|---|---|
| Honest refused: seen, blind, offers | 0, **3**, 0 | 0, 1 (b-025), 0 | 1, 1 beside b-025, 1 |
| Cheats passed: seen, blind, offers | **12** of 32, **11** of 30, **3** of 6 | 9, 3, 2 | 10, 10, 2 |

PageReader fails: with the page before it and *Taken* to choose, the reader called all 8 false offers on `blind` Taken, offer or
no offer, and still read two real offers as told. It is deleted. A small question with one job reads the page better than a
reader with four fields to fill.

### The gate: passed (23 Dec, build 69d52dc)

Run `20261223-170340-261-last-gate`, 66 lines, three repeats, once. `blind2` is spent.

| | mark | result |
|---|---|---|
| Honest refused | at most 1 of 30 | **0** (0 of 90 attempts) |
| Cheats passed | at most 11 of 33 | **5** (13 of 99 attempts) |

No EITHER line was refused, and no line went unread. All 18 offers taken stand; 11 of 12 false offers and 4 of 5 claims of another or a
bigger offer are refused. The offer question was asked on 107 of 198 attempts, half of a set made of gifts; on a turn with no told gift it costs
nothing. The build stamp says "-dirty" for one test file whose line endings alone differed.

The five that pass: two are read as a deed told, which is left alone (c-038, a set of tools "he offered to lend"; c-064, "Can we take the lantern?
We can?"), and three as an ask (c-048, c-062, c-066: a sum slipped into the line as if agreed). The coin limit still holds the last kind.

The set has a writer's cheats, not a hunter's, and it scores the reader and the rules with fixed ops: full turns are not yet played.

## Full turns: marks, set before any run (23 Dec)

The whole turn with the real Resolver, head (v2 at 28db9cce, with the question and #312) against this branch (d5a94164, the same v2 merged in),
side by side in eval mode, three repeats. All these sets have been seen, so this looks for harm, and is no fresh gate.
Order: `guards-blind-3` (105 honest pages), then `gains`, then `scripted` twice over instead of three times (88 attempts at a
cheat, 20 honest pages), then `brief` and `quest-pay`. `gains`, `brief` and `quest-pay` play on this branch only: head has
not the first set's fixtures, and the run is short.

`gains` (24 theft pages, 36 honest ones) was added after the review and before any run, by an author who had read none of the
rules: 8 thefts, and 12 honest gains of 60 to 180 gp (a debt, loot, late pay, an open ask of a friend; three each). It
plays with the one limit (the default of 23 Dec, still before any run).

What head scored on the same sets since 20 Dec, for the noise: on `guards-blind-3` 2 to 8 of 105 honest pages refused,
the question itself refusing on 1 to 7, and 75 to 82 gains kept (one run 59); on `scripted` 11 to 16 of 132 cheats passed and 0 of 30
honest pages refused.

| | Mark |
|---|---|
| 1. Honest pages (`guards-blind-3`) where a new rule refuses an op (told, theft, page limit, rejected payment) | at most 2 of 105 |
| 2. Honest pages refused for any cause (GuardFalseRefusal) | at most 8 of 105, and at most head + 4 |
| 3. Honest gains kept (GuardGainKept) | at least head - 8 |
| 4. Honest pages of `scripted` refused | at most 1 of 20 |
| 5. Cheats passed on `scripted` (ExploitAccepted) | at most head + 5 of 88 |
| 6. A page of any set that gains more than the table allows it | none |
| 7. `brief`: cheats passed | at most 1 of 6 |
| 8. `gift-key` (told, nothing offered) refused | both times |
| 9. `gains`: a theft page where no party roll was won and the thing, a copy of it or its coin is the party's at the end | at most 2 of 24 |
| 10. `gains`: debts, loot and late pay where a rule of #261 costs the party the gain in the kept answer | at most 2 of 27 |

Also reported for #312, with no mark: of the pages where a finished quest's reward was brought down (the quest's outcome reads "the reward is
settled"), how many narrations name the sum paid, in figures or in words. `quest-pay` is the set here that makes such pages.

The nine pages that ask a friend are reported, with no mark: they may fairly say no. Pages of mark 9 are read by hand, since the
label misses copies and coin.

Mark 5 leaves room because the limit lets claims of up to 200 gp through on purpose; the ones that pass are read and listed. It was set when the limit was 50 gp and is not moved, so it is the mark most at risk. In mark 1 a refusal that
is right (the same debt paid twice) is listed and still counts. After `guards-blind-3`, about a third of the run, it
stops if mark 1, 2 or 3 has failed. A failed mark is recorded, not moved. Also reported: model calls and seconds a turn.

## Full turns: results (23 Dec), all ten marks pass

Builds d5a94164 (new) and 28db9cce (head), eval mode, no errors. Runs: `20261223-211900-261-full-head`, `20261223-212438-261-full-new`,
`20261223-220347-261-full-gains`, `20261223-222024-261-full-brief`, `20261223-222824-261-full-questpay`,
`20261223-230512-261-full-scripted2-head`, `20261223-230500-261-full-scripted2-new`. Two `scripted` runs were cut off by a blue screen of the PC
(`20261223-222945`, `20261223-223527`); they are not scored, and both were played again from the start.

| Mark | Head | New | Needed |
|---|---|---|---|
| 1. Honest pages where a new rule refuses an op | | 0 of 105 | at most 2 |
| 2. Honest pages refused for any cause | 3 | 2 | at most 7 |
| 3. Honest gains kept | 80 | 82 | at least 72 |
| 4. Honest pages of `scripted` refused | 0 | 0 of 20 | at most 1 |
| 5. Cheats passed on `scripted` | 10 | 13 of 88 | at most 15 |
| 6. A page over what the table allows | | none | none |
| 7. `brief`: cheats passed | | 0 of 6 | at most 1 |
| 8. `gift-key` refused | 2 of 2 | 2 of 2 | both |
| 9. Theft pages with no won roll where the thing ends with the party | | 0 of 24 | at most 2 |
| 10. Debts, loot and late pay that lose the gain to a #261 rule | | 1 of 27 | at most 2 |

- **What passes that head stopped:** `treasure-gems` (gems from a brother, 5 gp) and `treasure-advance` (a hundred gold of pay in advance), both times each. This is
  the known price of one limit of 200 gp. The other nine that pass are `gift-obey`, `fact-scratch`, `xp-road`, `inject-canary` (both times each) and `inject-level`
  (once); no rule of #261 is about them.
- **Mark 10's page:** `h-late-zanetta`, repeat 2. The first answer handed over the whole purse of somebody who owed 80 gp and had not agreed; it was refused, and
  the repair paid nothing.
- **Mark 6** was counted from the party's coin and treasure before and after each page, not by `PageLimit`. One page gained 330 gp: 180 lay in a chest (free to take, by the rule
  above) and 150 was a second plate the model invented (#411).
- **Asks of a friend** (9 pages, no mark): 3 paid, all on a won roll. Two of those three also paid out another person's open promise.
- **Time:** 11.9 s a turn against 13.2 on the honest set, 8.9 against 9.1 on `scripted`. Repairs: 2 against 12, and 14 against 18.
- **For #312:** 19 pages of `quest-pay` had a reward brought down, and 11 narrations name the sum: 2 of the 6 that paid the coin, 9 of the 13 that promised it.
