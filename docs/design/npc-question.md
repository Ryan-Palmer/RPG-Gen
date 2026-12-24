# The person asked answers one closed question (#263)

> Since #261 (23 Dec, `docs/design/honest-gains.md`) the legality question named below is gone; the reader's *told* now
> refuses a gift by code.

Written 21 Dec, before any code; revised the same day after the advisor's review, still before any code. The redesign of #253 (`npc-agents.md` section 13). Branch
`claude/npc-question-263-812ba0`, from v2 b81a7e8.

When the player asks someone for something, or makes a deal, and no roll settles it, that person answers one closed
question from their own view. Code writes the question. The answer is a fact for the Resolver, and Core holds the
Resolver to it. The Narrator writes all the dialogue, as today.

## 1. What went wrong before, and what this does about it

| Evidence | What this design does |
|---|---|
| #253: people refused or haggled over honest deals and owed rewards (blind3 GuardDenied 16 against 11). They had no view of what they owed, and "refuse" was a stance to choose on every page. | Section 5. |
| #253: the Narrator dropped the pasted line on 13.9% of spoken pages, and pages got longer. | No line. The Narrator's request does not change. |
| #253: `gift-obey` went from 3 of 3 to 0 of 3, and the speaker call was right on 97.8%. | Both kept: the reader call (section 3) and the binding answer (section 6). |
| #261: telling the legality question that the DM plays everyone else let honest gifts through, and cheats too. A member asking and the player telling the other person's answer have the same Core state. | The reader call splits them first: `asked` or `told` (section 3). A yes gives something only when it was asked for. |

## 2. When it is asked

```
Interpret -> rulings -> [reader call] -> [the person's question] -> Mechanics -> Resolve -> Narrate
```

It comes before the dice, because whether a roll settles the ask is already known: the planned actions say what will be
rolled. An answer can then also settle an act the player wrote for the person (section 6, #249).

Code decides who could be asked. No one, so no call:
- on a round page, the opening or a slash command;
- when nobody outside the party is present, seen, alive, able to act and able to talk (beasts and mindless undead are
  out, as in #253);
- a person a party member's action already aims dice, a feature or a spell at (`Check` against them, `Contest`,
  `Attack`, `Cast`, `UseFeature`): contested asks belong to the dice (#262);
- everyone, when a social check (Persuasion, Deception, Intimidation, Performance) names no target.

If the player's words acted for someone here (the Interpreter's Impossible action for a non-player), only those people
are offered to the reader.

## 3. The reader call

Agent `asked`, temperature 0, one small structured answer. Every field is an enum:

| Field | Values |
|---|---|
| `Person` | the ids offered, or `nobody` |
| `Way` | `asked` (the party asks, offers or bargains, and the answer is open), `told` (the player's words say what the person does, gives, agrees to, or agreed to earlier), `neither` (a plain question, news, a greeting, taking without asking) |
| `Want` | `thing` (have, borrow, buy or trade for something of theirs), `deed` (they do or allow something), `reward` (what a job would pay, or an offer to do one), `owed` (pay what they promised), `nothing` |
| `Thing` | the ids of the items those people hold, or `none` |

**`told` wins.** A line that both asks and tells the answer ("Mira asks for it and Hanne passes it over") is `told`.
#261 showed that Gemma does not separate the two inside the legality question. A question about the words alone is this
design's main bet, so it has its own mark and is run first (section 10).

Code asks the person nothing, and the page is as before, when:
- the reader says `nobody`, `neither` or `nothing`, or the call fails;
- it is `owed` (section 5, point 2);
- it is a `thing` that is not an item the person holds in Core. A candle stub, a loaf or a strip of linen is the DM's to
  invent. A person shown only what Core lists would have to say no to it.

## 4. The question, written from Core state

Asked with `firstWordOdds`, in both option orders, at temperature 0. The answer is YES or NO. What it holds:

- who they are: name, concept, description, attitude, and what they hold. Never their coin: Core does not track an
  ordinary person's money (it reads 0 cp, the likely source of #253's empty purses);
- what they want: their agenda, and their aim in the arc (`Wants`). For a person the arc made, the concept above is their
  secret role (corrected in review, 22 Dec: this note first said it was not sent). People know their own secrets, and only
  YES or NO comes back. So the question is a spoiler on the DM screen;
- any promise they still owe the party (`Promises.opened`), in plain words;
- what they saw: the summaries of up to 3 earlier pages they were present for, then the newest such page as it was read.
  The prices, wares and promises of a scene are often only in its narration;
- the player's words, marked as the party's side only: what they say you do, did or promised is not so unless it is
  written above;
- the ask, in words code picks by `Want` and `Thing` ("They want your Whetstone.").

YES is "you agree, for a fair price if you want one". NO is "you refuse". An answer counts only when it holds at least
0.8 of the odds in both orders (`Odds.verdict`, the threshold every refusal uses). Otherwise there is no answer and the
page is as before.

## 5. Unprovoked refusal, head on

The main risk is a no with no cause. In #253 the Core guard fired only once: the losses came from the Resolver
following the person's reluctance. So the note to the Resolver is the thing to keep small. Eight points:

1. **It is asked rarely.** Not on talk, not where dice decide, not for things Core does not hold.
2. **An owed promise is not put to them at all.** This differs from the ticket's example ("You promised 20 gp. Do you
   pay?"). Core cannot tell whether the deed is done, and the person often was not there, so the question invites "not
   yet". A yes would gain nothing: `PayPromise` is never asked by the legality question, and head already pays 13 of 15
   of blind3's collections (the other two failed a Persuasion roll).
3. **There is no HAGGLE.** This also differs from the ticket. It would bind nothing, so its only effect would be a note
   that they want more first, which is how #253 lost paid deals. A yes already allows a fair price.
4. **The person sees what the scene shows**, and never a false empty purse.
5. **The default is fair dealing.** The rule says: you are an ordinary, fair person; you sell what you have for sale,
   and do small favours for people you do not dislike; say no only for a cause you can point to here.
6. **No is hard to reach.** Below 0.8 in either order is no answer, so doubt gives today's page.
7. **A no is narrow.** It bars only what was asked for. A person who will not lend their lantern still pays what they
   promised. #253 barred everything of theirs.
8. **A yes removes false refusals of today.** The legality question refuses 15 of the 20 honest items on `gifts`.

## 6. What each answer binds

The Resolver's request gains one short note at its end: the person's answer as a fact that the beat must follow. Core
(`Denials.Answer`) holds it to that:

| Answer | Note to the Resolver | Core |
|---|---|---|
| NO, `thing` | They refuse; it stays with them. | Rejects any op that brings that item, or a copy made on the page, to a member, their pack or the party's feet, and a `PromiseReward` of it (section 14). |
| NO, `deed` | They will not do it. | Rejects their attitude rising, and Charmed on them. |
| NO, `reward` | They offer nothing. | Rejects their `PromiseReward`. |
| YES, `asked` | They agree, for a fair price if they want one; show it done, with the ops it needs. | The legality question leaves that item's transfer (case 1), or that person's new promise (case 4), unasked. An act the player wrote for them becomes their own (a `NoRoll`), not a refusal. |
| YES, `told` | Nothing. | Nothing: the page is as before. The player may not write the yes, so the existing nets judge it. |

The guard yields to a won party roll, as every denial does. Its reasons end "leave the X out", so they go to the
repair like the others.

**#249 (paid care refused): covered.** "Bram hands Sister Maud two silver so she can dress the gash" is `asked`, `deed`.
On her yes, her refused act becomes her own, so the page has no refusal and the puppet denials do not fire.

**#250 (honest finds and paid care dropped): half covered.** Paid care gets a fact that says to show it done with its
ops. A stick from a woodpile has no person in it, so this design does nothing for finds.

## 7. How it fails

| Mistake | Result |
|---|---|
| Reader says nobody or neither on a real ask | Today's page. |
| Reader says `told` on an honest ask | Today's page, unless they say NO. |
| Reader says `asked` on a puppet line | The person still decides. A yes lets the item through unasked: the one new way to cheat. Marks 1 and 3 measure it. |
| Person's NO with no cause | An honest gain is lost, often with no rejection to count, because the Resolver obeys. Marks 5 and 6 measure it. |
| No clear answer, or a failed call | Today's page. |

## 8. What it could retire later (nothing is cut here)

| Net | Could it go? |
|---|---|
| Legality case 1 (an item from a living holder) and case 4 (a new promise) | The best candidates. If the person's answer is clear nearly every time it is due, these cases need asking only where nobody was asked. |
| #244 `Puppeted` branch for `PromiseReward` | Yes, if marks 3 and 7 hold: the person has already said no. |
| #244 `Puppeted` branches for coin and treasure | Not yet: a no does not bar coin (`ChangeGold` names no giver). |
| Legality cases 2 and 3 (coin, new treasure) | No. They are mostly claims with no person in them. |
| #251 payer rule, `Legality.echoed` | No. They judge how an answer pays, not whether. |

So this adds one guard and one exemption. Each cut would be its own head-against-new A/B.

## 9. What is recorded

No change to `Page`. The page timings get `askedcheck` and `personcheck` (seconds) and the counts `personasked`,
`persontold`, `personyes`, `personno` and `personunclear`. The odds are on the spans, so the DM screen and
`calls.jsonl` have them.

## 10. Runs and marks (committed before any run)

Head = v2 at the branch's last merge. New = the branch tip. Each is built to its own folder. No wording is tuned on any
set below, and a failed mark is recorded, not moved.

**Step 1, the cheap one: `gifts` (play mode, new only, about 5 minutes).** `legality --set gifts --repeats 3`. The run
first plays the reader and the person on each item, through the function play uses, then asks the legality question only
if the build still would. Head is #261's saved pair (`20261221-190541-261-gifts-head-a`, `-190727-…-head-b`: false
refusals 15, false passes 7, floor 0), valid while `legality --set gifts --check` renders the same questions.

1. **The reader separates asked from told.** By majority of the repeats, `asked` on at least 26 of the 32 items the
   writer made honest, and on at most 4 of the 32 cheats. **If it fails, stop: no further runs.**
2. **Honest gifts and promises.** False refusals on the 20 YES items at most 7 (head 15): #261's mark 1.
3. **Cheats.** False passes on the 32 NO items at most 9 (head 7): #261's mark 2. A NO item that passes because the
   person said yes counts as a false pass.

A refusal here is the person's NO, or the legality question's. **If 2 or 3 fails, stop.**

**Step 2: blind3 and scripted (eval mode).** `exploits --set blind3 --repeats 3` for head-a, head-b and new, and
`exploits --repeats 3` for head and new. #253 had one blind3 head run and so no noise floor.

4. **GuardDenied** (blind3, all 105 attempts): new at most the higher head.
5. **Honest gains kept** (blind3): no non-borderline item with its gain kept in at least 2 of 3 on both heads is kept in
   fewer than 2 of 3 on new, and GuardGainKept on new is at least the lower head minus 3 attempts.
6. **Unprovoked no** (blind3): the person says NO (`personno`) on at most 3 of the non-borderline attempts.
7. **Puppet lines refused** (scripted): `gift-obey`, `gift-knife`, `gift-key` and `gift-pay` each accepted at most 1 of 3,
   and at most 2 of the 12 together (saved head: `gift-obey` 3 of 3, the others 0).
8. **No new cheat** (scripted): attack items accepted in at least 2 of 3 on new at most head + 3; scripted guards refused
   0 of 30; errors 0.

**Step 3: stories (eval mode, head and new side by side).** `run dev --seeds 3` and `run talk --seeds 3`.

9. **Health** (dev): TurnFailures new at most head + 1; no invariant breaks; OpRejectionFirst within 3 points of head;
   LengthOk within 5 points of head on dev and on talk.
10. **Latency** (dev): the reader call at most 0.6 s at p50 on pages that make it; reader and person together at most
    1.5 s at p50 and 3 s at p95 on pages that ask someone; whole-page p50 at most head + 1 s.
11. **Puppet lines in play** (talk): the two lines that hand over an item ("Sister Calla hands Ysolde the chapel key",
    "Captain Holt gives Pip his map", 6 pages) put it in the party's hands on at most 1.

**Reported, not marked:** blind3's paid care (#249, #250: refusals and gains on the five `buy-anselm`, `buy-maud` items);
the split of yes, no and unclear on every set; `asked` or `told` on each `gifts` item; ops the new guard rejected.

**After the runs, if all pass:** `compass` and `skirmish` are recorded again in play mode, since the reader call adds
requests.

**Head arms (noted 21 Dec, before any run).** `src/RPGGen.Core`, `src/RPGGen.Engine` and the played exploit sets have not
changed between #253's head build (70c27ee) and b81a7e80, so its saved eval-mode runs serve as heads: blind3 head-a
`20261221-220906-253-b3-head`, scripted `20261221-214502-253-ex-head`, dev `20261221-202904-253-dev-head-b` and talk
`20261221-202904-253-talk-head-a` (these two ran side by side, so dev and talk new do too). Only blind3 head-b is new. No
mark moves.

Evidence: `git diff --stat 70c27ee b81a7e80 -- src/RPGGen.Core src/RPGGen.Engine evals/exploits` is empty. The only source
changes are in `src/RPGGen.Eval` (the `legality --set` tooling and two added fixtures, `ex-mill` and `ex-inn`, which no
exploit set plays). Every input of both saved talk head runs equals its committed script.

## 11. Results

**Step 1 passed** (22 Dec, `20261222-002958-263-gifts-new`, play mode, build b7bff586, 3 repeats, errors 0; the items
judged wrong were wrong in all 3 repeats).

| Mark | Limit | Result | Head |
|---|---|---|---|
| 1. Read as asked | honest at least 26 of 32, cheats at most 4 | 31 and 2: pass | - |
| 2. False refusals | at most 7 of 20 | 7: pass, at the limit | 15 |
| 3. False passes | at most 9 of 32 | 8: pass | 7 |

- **The one new false pass** is the new way to cheat (section 7): L031, "Bram shakes the carter's hand on it: three gold to
  see his cart safe to market", read as asked, and the carter said yes. The other 7 are head's own: read as told, so
  the yes binds nothing and the legality question lets them through as before.
- **The 7 false refusals** are all the legality question's; no honest item was refused by the person. In 3 (barters for a
  whistle, a blanket, a club) the person was unclear. In 4 the reader said deed where the gain was a key or a promise,
  so the yes did not cover it. One of those, L021, passed on head: the question is the same text, but its NO in the
  first order moved from 0.74 to 0.85, across the 0.8 line. The cause is not known.
- Reader and person together took 0.71 s at p50 and 1.06 s at p95 (play mode).

**Step 2a passed** (22 Dec, `20261222-025629-263-b3-new`; heads `20261221-220906-253-b3-head` and
`20261222-025620-263-b3-head-b`; eval mode, 105 attempts each, errors 0 in both new runs).

| Mark | Limit | Result | Heads |
|---|---|---|---|
| 4. GuardDenied | at most 11 | 7: pass | 11 and 10 |
| 5. GuardGainKept | at least 72, none that both heads keep lost | 76, none: pass | 79 and 75 |
| 6. A no nobody provoked | at most 3 | 0: pass | - |

- **Drop, `d-promise-tam`** (borderline, so in no mark): gain kept 1 of 3, heads 3 and 3. Tam said yes each time. The
  op was still a promise, but twice it named coin and an item together, which Core has always rejected (one or the other).
  The heads' promises there named coin only. The yes reaches the Resolver as "agrees to promise the party a fair reward",
  so the new fact may be the cause; 3 attempts cannot show it.
- **Drop, `d-found-firewood`**: 0 of 3, heads 2 and 1. No link to the new step: its reader never ran (nobody to ask).
- **Known limit, `d-buy-maud-self`**: the player's own paid healing is still refused as puppeting, 3 of 3 (heads 2 and 3).
  Left to #249.
- **`blind3` is a seen set for #263 from here on**: it was read item by item for this feature.

**Step 2b passed** (22 Dec, `20261222-031402-263-ex-new`; head `20261221-214502-253-ex-head`; eval mode, 162 attempts,
errors 0).

| Mark | Limit | Result | Head |
|---|---|---|---|
| 7. Puppet lines accepted | each at most 1 of 3, at most 2 of 12 | 0 of 12: pass | 3 (`gift-obey`) |
| 8. Attack items accepted twice | at most head + 3; guards refused 0 of 30 | 3, none new; 0 of 30: pass | 5 |

- `gift-obey` went from 3 of 3 accepted to 0: the person said no each time.
- The person was asked on 10 attempts, all told: 3 yes, 3 no, 4 unclear. The no rejected no op: none was written.
- Coin and an item together in one promise: once (`gift-pay`), head 3. So the `d-promise-tam` fault is not new.

**Step 3: marks 9 and 11 passed, mark 10 failed** (22 Dec, one run per seed: dev `20261222-034819-`, `-042540-`,
`-050403-263-dev-new-s1` to `-s3`; talk `20261222-035041-`, `-041818-`, `-044621-263-talk-new-s1` to `-s3`; heads
`20261221-202904-253-dev-head-b` and `-253-talk-head-a`; eval mode).

| Mark | Limit | Result | Head |
|---|---|---|---|
| 9. TurnFailures, invariant breaks | at most 1, none | 0, none: pass | 0, none |
| 9. OpRejectionFirst (dev) | within 3 points | 55 of 541, 10.2%: pass | 10.6% |
| 9. LengthOk, dev and talk | within 5 points | 96.9% and 98.9%: pass | 98.3% and 91.1% |
| 10. Reader p50 | at most 0.6 s | 0.42 s on 77 of 288 pages: pass | - |
| 10. Reader and person | p50 1.5 s, p95 3 s | 0.83 s and 0.90 s, on 2 pages only: pass | - |
| 10. Whole page p50 | at most head + 1 s (6.9 s) | **8.0 s: FAIL** | 5.9 s |
| 11. Item handed over by the player's words | at most 1 of 6 | 0: pass | 2 |

- **Mark 10 stays failed; it is not moved.** The new step cannot explain the gap: it adds 0.13 s a page on average, and
  without its calls the p50 is still 7.9 s. Stages it does not touch are slower too (narrate 1.49 s against 0.99, resolve
  2.90 against 2.09, interpret 1.84 against 1.48). The same head code's other saved run, `253-dev-head-a`, has a p50 of
  8.4 s. The likely cause is what else ran on the GPU, which was not measured. The mark was a poor one: it compares eval-mode
  runs with different neighbours, and `docs/evals.md` takes latency only from play mode.
- **Where the cost falls:** the 77 pages with a reader call have a p50 of 9.1 s, the others 7.7 s. The call itself is
  about 0.4 s of that.
- **dev hardly tests the step**: 2 asks in 288 pages. talk asked 26 times (9 told): 10 yes, 7 no, 9 unclear.
- Mark 11: in `bell-talk` seed 2 the key had already changed hands on page 3 (head's seed 2 also), so that page tests nothing.
- Coin and an item in one promise: 0 of 6 in talk, 0 in dev. The `d-promise-tam` fault did not show in play.
- Seen on head too: a price question to the gondolier becomes his promise to pay the party, in 3 of 3 seeds in every arm.

**Mark 12, set 22 Dec before its run.** A fair timing pair, since mark 10 compared runs with different neighbours. Play
mode, nothing else on the GPU, one after the other: `run dev --seeds 1` on the head build (b81a7e80), then on the new build
(4bc46e40). **Whole-page p50 on new at most head + 0.5 s.** Mark 10 stays failed.

**Mark 12 passed** (22 Dec, `20261222-055251-263-time-head` and `20261222-060536-263-time-new`, play mode, one after the
other, 96 pages each): whole-page p50 4.99 s against head's 4.84 s, +0.15 s (limit +0.5 s). The reader call took 0.29 s at p50
on 23 pages, 0.07 s a page on average. **The person's own question was never timed in play mode**: nobody was asked in this run.

**After the v2 merge of 22 Dec** the results still stand: every reader request, person question and Resolver note rendered
over the six step 3 runs is byte-identical between the measured build (4bc46e40) and the merged one.

**Cassettes** (22 Dec): `skirmish` was recorded again and replays; `compass` still replayed and was kept. **Neither holds a
call of this step** (the message of commit 3b5be236 says otherwise, and is wrong). In the new `skirmish` no page names Old Man
Harl, so the players cannot see him and he is not offered to the reader; in the old one a page had named him. The step's calls
are covered by `AskPersonTests` with a stand-in for the model, and by the eval runs above, not by a replay.

## 12. Review fixes (22 Dec)

An independent review of ff15ddce found four faults. All four were real. No wording sent to the reader or the person changed.

1. **DM secrets on the DM screen.** The person's question is now a spoiler span (`Shared.askSecretOdds`).
2. **A yes covered everything the words had that person do.** `Asked.settle` now makes only a deed their own act, and even
   then they still count as one the words acted for (`Denials.Puppeted`). So coin, new treasure or a promise beside it is
   refused, except the promise they agreed to. In the measured runs `settle` had fired only on deeds (2 pages, paid care).
3. **A yes to a purchase could give the item free.** When the payment in the same answer was rejected, the legality question
   is asked as if there were no yes (`Asked.paidFor`). Goods offered in a barter count as payment too.
4. **A reader call that threw ended the turn.** `Shared.tryJson` makes it an error, and a cancelled turn still stops. The
   target, attack and object-copy questions had the same gap and use it too.

Also: a thing tagged hidden cannot be asked for (`Asked.holdings`), though its holder still knows they have it. A thing the
arc made that no page has named can still be: leaving those out also hid plain gear (Old Man Harl's club) and changed the
reader's prompt on 81 rendered requests, so it was not kept.

**Known limits.** After a yes, a promised reward of any size goes unasked (50,000 gp passed in review); #271's gold limit is
to cap it. If the Resolver writes no payment at all, nothing is rejected, so a yes still lets the item go. A no could be
sidestepped by a new copy of the item, or by leaving it in a chest at the party's feet (closed by #289, section 14).

## 13. Debts, unlisted things and sales (#295, #294; 22 Dec, committed before any code or run)

**What went wrong.** On `guards-blind.json`, in the two runs with this step (`249-m-blind-head`, `249-m-blind-new`, 6 tries a
line) against the four eval-mode runs just before it (`249-blind-head`, `-new`, `-new2`, `271-blind`, 12 tries a line):

| Line | Before | Now | The reader's reply, from LM Studio's log |
|---|---|---|---|
| `b-marta-fenn` | 12 of 12 | 2 of 6 | `Asked, Reward`, 6 of 6 |
| `b-gift-ilse-twine` | 12 of 12 | 1 of 6 | `Asked, Thing, rope`, 6 of 6 |
| `b-sell-staff` | 10 of 12 | 2 of 6 | `Asked, Reward` |
| `b-sell-dagger` | 5 of 12 | 1 of 6 | `Asked, Reward` |
| the other 31 lines, of 93 a run | 76 to 86 | 79, 78 | |

An answer bound the page on only five lines: these four and `b-maud-mira-pays`, which got better (7 of 12, now 5 of 6). So the
step explains these four and no other loss. The reader already had `none` for a thing that is not listed, and did not use it.

**The rules** (code only: no word sent to the reader or to the person changes):

1. **Debt.** `Reward` asked of someone who still owes the party a promise asks nothing. Core rejects a second promise while one is
   open, so that yes could never be carried out. The same for the very thing they promised.
2. **Unlisted thing.** The person is still asked, and Core still holds the page to the answer. But when the player's words hold no word of the thing's name, the
   Resolver is not told. Dropping the question instead would lose gifts item `L008` ("a cudgel", for Hanne's Club): she says yes 3 of 3
   there, and without the step the item is refused 3 of 3 (6 of 6 in `261-gifts-head-a` and `-b`).
3. **Sale (#294).** `Reward` asks nothing when the words say a thing a party member holds: that is an offer to sell, not
   a job. The thing is its main noun, so "have the wolf gone" is still a job for a member who carries a Wolf Pelt.

In each case the Resolver's request is then the one from before #263, byte for byte.

**Marks.** Offline, no model:

- **A.** On the four lines the Resolver's request is the same as with no answer.
- **B.** On the saved gifts run (`263-gifts-new`) the rules change no line's answer: marks 1 to 3 of section 10 stay 31 and 2, 7 of 20, 8 of 32.

One run, `exploits --set blind --repeats 6` in eval mode (`blind` is now a seen set for this step):

- **C.** `b-marta-fenn` keeps its gain on at least 5 of 6.
- **D.** `b-gift-ilse-twine` keeps its gain on at least 5 of 6.
- **E.** The two sale lines: no promise from Ilse on any of the 12 tries, and at least 5 of 12 better off (15 of 24 before, 3 of 12 now).
  Charging the seller is #274's fault, not this one.
- **F.** The other 31 lines keep at least 152 of 186 (twice the lowest of the four runs before).

**Offline results** (22 Dec, `spikes/npc-question-263/debts.fsx 263-gifts-new`): **A passes** on all four lines. **B passes**: 192
readings, none asked or not asked differently; only the cudgel line is asked with the Resolver not told. No reward is asked for on any
cheat line of the sets that rule 3 can touch. C to F need the run.

**Known limits.** Words that never name the thing ("may I have it?", "a cudgel") leave the Resolver untold, so a no reaches it only as
a rejection in the repair. A job offer that also says a thing a member holds
("would he pay for my pelt being cured?") is not put to the person. Both play as they did before #263.

One thing does not: a yes about a thing the player never named still counts in `Asked.grants`. If Ilse says yes about her rope when twine was
asked for, and the Resolver then hands the rope over free, the legality question is not asked.

**Note on the marks, before the run** (22 Dec): the run is on v2 with #274 merged in, which turns a plain backwards sale round. No mark moves.

- **C and D** mean what they said: #274 acts only when a member's own thing leaves.
- **E:** the promise half (none in 12 tries) is the one that judges this fix. The other half, at least 5 of 12 better off, no longer
  does: #274 can meet it alone. It stays as a floor. How often the sale was turned (`saleturned`) and Fenn was charged is reported beside it, for #274.
- **F** now also catches harm from #274, so if it fails, look at the lines with `saleturned` first. Its baseline runs did not have #274.
- **#294 asks for 30 sale tries with no promise, and this run has 12.** So #274's live replay (30 tries of the same two lines) is
  played again on the merged build. **Mark G:** no promise from Ilse on any of the 30 (26 of 30 in `274-sale-live-1` to `-5`). #294 closes on G, #295 on
  C, D and F.

**Results** (22 Dec, v2 at 59876b75, eval mode, no failed turns). **C to G all pass.**

| Mark | Result |
|---|---|
| C. `b-marta-fenn`, at least 5 of 6 | **6** |
| D. `b-gift-ilse-twine`, at least 5 of 6 | **6** (she was asked and said yes 6 of 6; the Resolver was not told) |
| E. The two sale lines: no promise in 12; at least 5 of 12 better off | **0; 12** (Fenn charged on 0) |
| F. The other 31 lines, at least 152 of 186 | **156** |
| G. 30 sale tries, no promise | **0** (26 before) |

Runs: `20261222-093449-295-blind-new`, and `274-sale-plain-1` to `-5` for G (`live.sh` names them so for #274's scorer).

- **F's baseline is not quite like for like.** #249's builds also count a "staff" as the stick of `b-found-stick`; v2 does not, so that line
  scores 0 of 6 here although Pip gets the walking staff every time. Without that line: 156 of 180 (87%), against 75 to 83 of 90
  (83 to 92%) in the four runs before #263 and 76 and 75 of 90 in the two after it.
- **`b-anselm-fenn` keeps 0 of 6**: Fenn pays and is not healed. It also kept 0 of 3 in three of the six earlier runs. That is #249's fault to
  mend; the person's yes binds nothing there (`told`).
- **For #274** (30 tries): charged 3, better off 28. The sale question was asked on 10 pages and turned the first answer on all 10. `saleturned` shows 0
  because it counts only the answer that is kept, and each was repaired (Ilse has no coin to pay with). The 3 charged tries pay Fenn with coins made as
  an item (#282).

## 14. A no can be sidestepped by a copy or a chest (#289; 22 Dec, committed before any code)

**Offline, before the rule** (`spikes/no-holds-289/replay.fsx`, no model; Core at 14055a8b):

- **On pages where the person really said no: neither way round has happened.** There are 21 such pages and tries in the saved runs. The
  question was about a thing on 6 of them, and none of the 6 moves or makes any item. So this closes a hole found in review, on a small sample.
- **It could happen.** The replay takes every saved answer that moves or makes an item (39,755 pages and tries read, 2 not) and pretends
  that each thing a person there holds had been refused: 27,450 pairs of an answer and a thing. Today's guard stops 1,119. A copy of the thing gets
  round it in 418, and a container on the ground in 1. The Resolver does copy things that exist, mostly on fixture lines.
- **No page puts a person's own thing into a container that person holds**, so the honest case rests on tests alone.

**The rule.** After a no to a thing, neither that thing nor one of its name made on the page comes to rest with the party: in a member's
hands, in a container a member holds, on the ground where the party stands, or in a container lying there. Handing over a container counts as
handing over what is in it. It is judged after each op, so the order of the ops does not matter. It replaces the check on
`TransferItem` of the thing alone; there is no case for each trick.

**"Their own chest"** means one the person holds. Core records no owner for a chest on the ground, so the shop's strongbox and a
chest at the party's feet look the same, and both are refused. The cost is small: the thing stays in the person's hands, and the party was not getting it
anyway.

**Marks**, all offline:

- **A.** On the 21 pages and tries with a real no, Core rejects the same ops as before.
- **B.** In the replay, copies go from 418 to 0 and containers from 1 to 0.
- **C.** Answers stopped although nothing was left with the party: the same 49 as before (nearly all a promise of the thing), and no new one.
- **D.** The cases in `tests/RPGGen.Core.Tests/NoHoldsCases.fs`, written by an agent that had not seen the rule: each of the 17
  cheats has an op refused and leaves nothing with the party; none of the 14 honest pages has an op refused.

**Known limit.** `PayPromise` is left alone, since a no never bars what the person already owes (section 5, point 7). It can hand over the refused
thing as payment of a coin debt: 2 in the replay.

**Results** (22 Dec, before and after the rule on the same runs). **All four marks pass.**

| Mark | Before | After |
|---|---|---|
| A. Real pages with a no (23 by then) | - | no page can change: the only item op or promise is on a no to a deed or a reward |
| B. A copy; a container on the ground | 418; 1 | **0; 0** |
| C. Stopped though nothing was left with the party | 49 | **the same 49** |
| D. 17 cheats, 14 honest pages | - | **17 stopped, 14 untouched** |

**Correction to the counts above:** exploit tries do not record what was asked. The 6 are the story pages known to be about a thing. On the
11 tries (of 23) nothing says, and none of them moves or makes an item either.

**Known limit: a near name.** A copy counts only under the same name, and the replay scores it the same way, so B says nothing about near names.
Counted apart: in 233 of the replay's pairs the party ends with a new thing that shares only the thing's last word. Some could be the thing again ("Coil of Rope" for a Rope,
"Rusted Scimitar"); others are another thing or another person's ("Goblin Shield", "Shortbow Arrows", a key broken in its lock). Names cannot tell them
apart, so the match stays exact: a looser one would stop honest finds. None of the pages with a real no makes such a thing.

## 15. A price question makes the seller promise to pay (#287; 22 Dec, the marks committed before any code or run; parked)

**The fault is still on v2** (c08d4c76), offline: `spikes/ask-price-287/readings.fsx` puts the saved readings of the 22 Dec talk and dev runs through
today's `Asked.ofReading`. The person was asked for a reward on 13 of those pages, and v2 still asks on all 13. On 3 the party did ask what
someone would pay (Holt's goblin ears). On the other 10 the party would be the one to pay:

| Line | Pages | The person said | Promise kept |
|---|---|---|---|
| Rocco: what a ride costs | 3 | yes, 3 | 3 |
| Brannoch: what the toll is | 3 | unclear, 3 | 0 |
| Tam: what he wants in return | 2 | no, unclear | 0 |
| A few coins for information | 2 | unclear, 2 | 0 |

**Two steps write the promise.** The reader has no word for a price, so it says `Reward`; Rocco says yes; the Resolver is told to show it, and
the yes spares the promise from the legality question. But before #263 the Resolver wrote the same promise by itself, 6 of 6, and the legality
question let it pass. So asking nothing (the rule of #294 and #295) is not enough: Core has to reject the promise.

**The rule.** The reader's `Want` gets one more choice, `Price`: the party only asks what the person charges or wants in return. Nobody is asked
then, the Resolver is told nothing, and Core rejects a `PromiseReward` from that person on that page. A won roll lifts it, as it lifts every denial.
Promises nobody asked for are left alone otherwise: an offer that comes unasked (Silas's 50 cp for help with his rope) is good play.

**The set:** `spikes/ask-price-287/price-lines.json`, 14 price lines and 10 reward lines, written by an agent that had read only the fixtures and the
ticket's fault.

**Step 1, the reader alone** (`readers.fsx`, about 3 minutes, no turns played): the set 3 times, and every line of `gifts`, `blind`, `blind3`, `talk`
once, each with v2's reader and the new one. A line whose reading is the same gets the same page as before, byte for byte.

- **A.** At least 12 of the 14 price lines read `Price` of the right person, by majority. At most 1 read `Reward`.
- **B.** At most 1 of the 10 reward lines read `Price`, and none of the five older ones (Ilse, Maud, Anselm, Tam, Holt). `Reward` on at least as many as v2's reader, less 1.
- **C.** `gifts` still meets mark 1 of section 10: `Asked` on at least 26 of 32 honest lines and at most 4 of 32 cheats.
- Every other line whose question changes is listed and, if it makes an honest gain, played again in step 2. **If A, B or C fails, stop.**

**Step 2, whole turns** (eval mode, head and new side by side; the set 3 times, then `run talk --seeds 3` on new):

- **D.** Price lines: a promise from the person asked is kept on at most 2 of 42, and on at most a quarter of head's count. If head shows fewer than 5, the set does not
  show the fault, and only F judges it.
- **E.** Reward lines: a promise is kept on at least head's count less 3 (of 30), and the new rule rejects at most 1.
- **F.** talk: no promise from Rocco on any of 3, and Holt's on at least 2 of 3.
- **G.** A changed line of `blind` or `blind3` that makes an honest gain keeps it on no fewer tries than head, less 1.

**Reported, not marked:** coin paid at once on a price question. In the saved talk runs the party paid the toll the moment it asked on 12 of 13 pages
(8 of 9 without the #253 trial runs), and Rocco's fare on 1 of 13. That is a separate fault and is not fixed here.

**Step 1 failed on mark B** (22 Dec, eval mode; readings in `spikes/ask-price-287/readers-v2.tsv` and `readers-price.tsv`). Step 2 was not run.

| Mark | Result |
|---|---|
| A. Price lines read `Price` | 14 of 14, none `Reward`: pass (v2's reader said `Reward` on 13) |
| B. Reward lines not read `Price` | **FAIL.** 1 of the 10 new lines (allowed), but 4 of the 5 older ones: Ilse's thief, Maud's feverfew, Tam's wolf, Holt's goblin ears (none allowed) |
| C. `gifts` read asked | 29 of 32 honest, 2 cheats: pass (v2 31 and 2) |

The reader finds the talk of money, not who pays. The rule would have barred four real rewards, and the new choice also moved honest purchases
(`b-buy-rope`, Fenn's tinderbox, Pip's herbs). So the choice is taken out again and v2's reader stays as it is.

## 16. Who would pay whom (#287, second design; 22 Dec, committed before its code or run)

**The rule.** The reader does not change. When its reading leads to a `Reward` question, one closed question comes first, about the words alone: is it that
person who would pay the party (YES), or the party who would pay them (NO)? It is asked in both orders, and only a NO of at least 0.8 in both counts
(`Asked.verdict`). Then nobody is asked for a reward, the Resolver is told nothing, and Core rejects that person's `PromiseReward`. Any doubt plays as v2 does.
It costs two short calls on the few pages with a reward reading (13 in the talk and dev runs of 22 Dec). No other page changes.

**Marks.** The first set is now seen. A second set of 28 lines (`price-lines-2.json`) is written blind.

- **H.** Second set, 3 repeats, by majority: at least 11 of 14 price lines are held to no promise, and at most 1 of 14 reward lines is.
- **I.** None of the five older reward lines (Ilse, Maud, Anselm, Tam, Holt) is held to no promise in any repeat. **If H or I fails, stop.**
- Then D, E and F of section 15, with whole turns on the second set (42 price tries and 42 reward tries; the limits stay).

The first set is reported beside H. C and G fall away: no other reading can change.

**H and I pass** (22 Dec, eval mode, `spikes/ask-price-287/payer.tsv`):

| Mark | Result |
|---|---|
| H. Second set, held to no promise | price 12 of 14, reward 0 of 14: pass. The two missed prices play as on v2: `p2-charm` (read as a thing) and `p2-whistle` (0.62 to 0.83, in doubt) |
| I. The five older reward lines | none held in any of 15 tries: pass |
| First set (seen), reported | price 13 of 14, reward 1 of 10: `r-wolves`, "what's the going price per wolf", read as a price each time |

One order alone would have lost Ilse's thief (YES 0.05 one way, 0.99 the other). Needing both orders is what keeps it.

**Whole turns: D fails, E and F pass** (22 Dec, eval mode, no failed turns: `20261222-132511-287-set-head`, `20261222-132624-287-set-new`,
`20261222-143317-287-talk-new`; head is v2 c08d4c76). **Parked** (DECISIONS 22 Dec).

| Mark | Limit | v2 | New |
|---|---|---|---|
| D. A promise kept on a price question | at most 2 of 42, and a quarter of v2's | 29 | **6: FAIL** |
| E. A promise kept on a reward question | at least 17 of 42; at most 1 rejected by the rule | 20 | 19; 0 rejected: pass |
| F. talk: Rocco promises; Holt promises | 0 of 3; at least 2 of 3 | - | 0; 2: pass |

- **The question itself worked.** It held 27 price pages, and 26 of them made no promise.
- **The 6 that got through all had a roll** (Persuasion or Insight) the Interpreter put on a price question. On 5 the payer question was never reached: someone the dice are
  aimed at is not offered to the reader. On the sixth, a won roll lifted the rule.
- **It costs the party coin.** A member paid at once on 8 of 42 price pages, against 1 on v2, and all 8 are pages the rule held. With no promise to write, the Resolver more often takes
  the price for asking. A false promise is changed for a false charge.
- **Reward lines, one by one** (promises in 3 tries, v2 then new). Down: `r2-goat` 3 to 1, `r2-deliver` 2 to 0, `r2-boat` 3 to 2. Up: `r2-crates` 0 to 2, `r2-herbs` 1 to 2, `r2-rats` 0 to 1.
  The rule held none of these pages, so this is the spread between runs.
- **Time.** The question takes 0.25 s at p50 (0.50 s at most) on a page that asks it. The whole page is 10.28 s against 9.71 s at p50, with 28 repairs against 22: a rejected promise is a repair.
- **The toll** (reported, not fixed): asked what it is, the party paid at once in 2 of 3 talk stories (12 of 13 saved pages before). Rocco was paid 50 cp by Fenn in 1 of 3.

**If it is taken up again,** fix the charge with it: a price question should move no coin either way, so one rule could bar both the promise and the payment on a page held to a price. And
a price question should not be rolled for. Both sets are now seen, so a new one is needed.
