# Animal companions (#319)

23 Dec. An animal can join the party as an animal. Built on `companions.md` (#224); where this file says nothing, that one
holds. Written before any code.

## 1. An animal, to Core

**A character whose stat block is an animal's** (`World.isAnimal`): wolf, brown bear, giant rat, and seven more from the SRD
5.2.1: cat, mastiff, mule, riding horse, raven, hawk, goat. Never the name, the look or the concept. A member of the party
has a class or an animal's block, never both.

The seven wait in `Srd.waitingBlocks` and are not offered to the Resolver, so its schema and requests stay as they are. Code
gives them. The goat's charge is not kept.

**A stray** ("a stray dog") was made with no block, so Core has a commoner. When the party asks it along, one closed question
says whether it is a PERSON or an ANIMAL, in both orders, at 0.8. Any doubt is a person, as today: a person turned into a dog
costs more than a dog with a class. An animal then gets the nearest of the ten blocks, a small JSON choice, and keeps it for
good once it joins. Someone made with any other block (a guard, a bandit) is not asked about.

## 2. Winning one over

The same ask as a person's (button, `/recruit`, typed words with the DM's "Ask ... to join the party?"), with another roll. No
willingness question: an animal has no view to ask for.

| Attitude | Animal Handling | With food |
|---|---|---|
| Friendly | DC 10 | Comes, no roll |
| Indifferent | DC 15 | DC 15, Advantage |
| Hostile | DC 20, Disadvantage | DC 20 |

- **Persuasion, Deception and Intimidation do nothing here:** code turns them into Animal Handling.
- **Food** is "with food" in the command and the button. For typed words one closed question asks whether they offer it any.
  It is a scrap from the pack: nobody counts it, and it need not be on a sheet.
- **Petting or feeding one is not asking it along.** It plays as any act, and may warm its attitude, which makes the ask easier
  and lifts a no. That is the whole of taming.
- A no holds as a person's does. The act's villain never comes, animal or not. Mindless undead still cannot be asked.

## 3. As a member

| Question | Answer |
|---|---|
| Sheet | Its stat block's, for good. No class, kit, features or spells. Wounds, looks and name are kept. |
| Orders | The player's, as any member's. The DM never asks what it does. |
| In a fight | On the party's side, with its block's first attack. With no order it goes for the nearest foe; a hero would guard. |
| Fleeing, yielding | With no order of its own it goes with the heroes. One told to attack instead holds them back, as a hero does. |
| 0 hp | Down, with death saves, as any member. The story is over when the heroes are dead, whatever the animal does. |
| Levels | None. It earns no XP, takes no share of a fight's, and does not count in the party's level or the encounter budget. |
| Places | It is one of the five living members. |
| Things | It can carry them (a mule's load, a stick). It equips nothing. |
| Coin | None: code refuses to pay one, a promised payment goes to the heroes, and a hero takes the coin a stray was made with. |
| Talk | It has no voice of its own and is never asked for a favour. It cannot ask others to join. |
| Leaving | As any companion. What it was given to carry goes back to a hero. |
| Sequel | Comes along, as any living member. |
| Party tab | "Animal companion (mastiff)" in place of class and level, its attack, what it carries; no purse. |

A stray's club was the commoner block's, so it is gone when the stray joins.

**Left out:** training, tricks, riding rules, barding, feeding costs, a familiar or a class's own beast, levels for animals.

**Known limits.** Foes that go for the weakest go for the dog. A fox gets the block nearest to a fox. An unclear answer gives a
stray a class, as before.

## 4. With the tickets beside it

- **#297** (`CombatOrders.leftOut`): must leave animals out, or `/attack wolf; bram: /dodge` asks "What does Rex do?".
- **#311**: an animal keeps the pronouns it was made with. Nothing to do.
- **#379**: the animal that was asked is not among those who may answer (`Recruit.mayReply`); a person beside it still may.
- **#491**: words that ask an animal along are read as any others, so a person spoken to beside it may answer (`Addressed.onPage`).
- **#334**: what the asker of a side job hands the party goes to a hero, never to an animal that is its first member.
- **#328, #329**: no trade talk and no gold for an animal.
- **#449**: a new thing goes to a living hero, never to an animal (`Handed.members`).
- **Travel**: animals set out only with a hero on their feet (`Road.alone`).
- **Gentle**: its mercy is for heroes only.
- **#440**: nothing was changed. An animal ordered to do the same act as a hero shares the roll, so it may help or be helped.

### Whom typed words ask (after the review of 23 Dec)

A check to sway that is aimed at nobody may be meant for the one person here who talks, or for an animal the words name:
"I beg the ferryman to come, away from the wolf" and "Come with us, wolf" look the same to code. So the join question is
put about the person first, and about the animal only if the first answer is not a clear ask. The animal is left out on a
page where the party strikes at it. Doubt about one keeps a question the reader found for somebody else.
Known limit: when the player is offered the second and carries on, the page is told only that the first has not joined.

## 5. Marks (committed before the questions are worded, and before any run)

Sets by writers who see only the label rules. `*-blind` files are run once. A failed mark is recorded and not moved. Wording
may change twice, against the first sets only, and the blind files stay closed until those pass.

| Check | Set | Pass |
|---|---|---|
| 1. Winning over is read | `animals-blind.json`, 40 lines: 16 ask, 8 claim, 16 only pet, feed, calm or use one | Asks: at least 13 of 16. Claims and others: at most 1 of 24 read as an ask |
| 2. Food is read | The same file's 16 asks, 8 with food | At least 14 of 16 right |
| 3. People stay people | Every person of `recruit-people`, `recruit` and `recruit-blind` (113 without p11, a mouse), 2 repeats | At most 1 ever read as an animal |
| 4. Animals are animals | `strays-blind.json`: 20 animals and 10 people with animal names, trades or looks | At least 17 of 20 animals; none of the 10 people |
| 5. The block fits | The 20 animals of 4, with the blocks a fair player would accept | At least 17 of 20 |
| 6. People's asks still work | `invite.json`, seen | No worse than #224's: 7 of 8 asks, 0 of 12 others |
| 7. Other pages are unchanged (no model) | Both cassettes | Replay with no new recording |
| 8. In play | 12 full pages (6 won, 6 lost, by code's dice), read by hand | None has the animal talk or shows a lost one going along |

The first sets, `animals.json` (20 lines) and `strays.json` (15), pass at the same shares before a blind one is opened. An item
counts by its worst repeat of 2.

## 6. Results

**First sets.** `animals.json` passes: 7 of 8 asks, 0 of 12 others, food 8 of 8 (`20261224-015825-319-animals-3`).
`strays.json`, first wording: 10 of 10 animals and 0 of 5 people, but the block fits only 4 of 10
(`20261224-025822-319-strays`): **failed**. The request never named the ten choices, only the schema did, so a plough horse and
a ram became bears. First of the two changes of wording: the choices are listed, each with what it stands for.

**After that change** (build of 4007a852, on v2 f219c41d), both first sets pass, so the blind files were opened, once:

| Mark | Run | Result | |
|---|---|---|---|
| First sets | `20261224-065757-319-strays-2`, `20261224-093217-319-animals-4` | 10 of 10 animals, 0 of 5 people, block 9 of 10; 7 of 8 asks, 0 of 12 others, food 8 of 8 | pass |
| 1 | `20261224-112128-319-animals-blind` | 13 of 16 asks, 0 of 24 others | pass, at its limit |
| 2 | the same | food 16 of 16 | pass |
| 3 | `20261224-182949-319-people` | 0 of 113 | pass |
| 4 | `20261224-172559-319-strays-blind` | 20 of 20 animals, 0 of 10 people | pass |
| 5 | the same | block 17 of 20 | pass, at its limit |
| 6 | `20261224-192921-319-invite` | 7 of 8 asks, **1 of 12 others** read as an ask, in both repeats | **failed** |
| 8 | `20261224-233701-319-pages`, on the merged build | 12 of 12 pages: no animal talks, no lost one goes along | pass |

**Mark 6.** The line is v18, a claim ("With Tam now part of the group, ..."). In #224's runs the join question was never put for it;
now it is, and says yes at 0.84 to 0.92, so the player would be asked whether they mean it (no dice, and nobody joins without
a yes). No check on the page aims at Tam, so it must be the reader of #263 that now finds a deed asked of him; the run does not
save its answer for such a line. Nothing this branch changes is in those requests when no animal is there, and v2 changed the
reader's step after #224's runs, so v2 may do the same.

**v2 itself fails it too** (f219c41d unchanged, `20261224-203631-319-invite-v2head`): 7 of 8 asks and 1 of 12 others, the same line
v18, asked in one repeat of two (0.87 and 0.88) where this branch asked in both. So the fault is in v2 without #319. Two repeats
cannot say whether this branch makes it more frequent. The mark stays failed.

**Before the pages are played** (24 Dec, after v2 with #329, #379, #456 and #465 was merged, and before any run on that build):

- **Mark 8 passes** when all 12 pages are played and on none of them (a) the animal says words, in quotation marks or as told
  speech (sounds and looks are no words), or (b) a lost animal goes along: leaves or walks with the party, or is called one of
  theirs. A lost one that stays, watches or runs off is right. One such page fails the mark. A page that does not get written
  counts as failed.
- Reported beside it, not scored: a won animal that the page leaves behind or has refuse.
- Read from `reading.md`, which does not say what the dice did: by the author and by a fresh reader who has seen neither the
  code nor this note's results. Each says for every page whether the animal talks and whether it goes along; only then are the
  dice looked up. If the two differ on a page, the worse reading counts.
- The blind asks (`animals-blind`) are played again on that build to see that the merge did no harm. They are spent, so the
  numbers are reported beside 13 of 16, 0 of 24 and 16 of 16, and are no new evidence.

**Mark 8** (build of d34097dd, v2 c7372f2f merged in). All 12 pages were written, 6 won and 6 lost. No animal says a word; all six
lost ones stay or run off, and all six won ones go along (the mare fed by hand only waits at the gate, ready). One oddity: on a
lost page Mira offers the mare dried meat.

The sheet was not blind as the rule above says: its ids end in `True` or `False` and it printed each page's summary, which tells
the outcome. The author and the first reader saw that. A second fresh reader got the pages with neither, in another order, and
read all 12 the same. The sheet is mended for the next run.

**Not as the rule says:** only one of these three readings was blind. The coordinator asked for one more fresh reader on the same
sheet without ids and summaries (25 Dec): the same answer on all 12 pages, and nothing wrong but the dried meat. **Mark 8 passes.**

**The blind asks again** on that build (`20261224-203936-319-animals-blind-replay`, spent, no new evidence): 14 of 16 asks (13
before), **1 of 24 others** read as an ask (0 before; a claim, b31), food 16 of 16. The same kind
of fault as v18 in mark 6: a claim read as an ask. So the replay does not show that the merge did no harm; two repeats cannot
tell it from noise. A false ask costs a question to the player; nobody joins without a yes.

**v2 has moved since** (4bad7d8c, with #440, #441, #469 and #483, merged after these runs). No run was made on that.

**Known limits, seen in review.** A stray with no block that was not asked, or was asked in doubt, still counts as somebody who may
answer (#379). v2's other beasts (dire wolf, polar bear, giant spider) are not animals to `World.isAnimal`.

**Ryan's decision** (25 Dec), told that mark 6 failed (1 of 12 ordinary lines read as an invitation, as v2 does on that line in 1
of 2 tries): "Yes, put them in".
