# An item told as lost, still held (#278)

22 Dec. Counts from 2,516 saved eval stories, no model (`spikes/lost-items-278`).

## What happens

**Code says that an armed hero has no weapon, and the story then explains why.** "Bram reaches for his weapon": the
Interpreter reads it correctly ("Bram draws his longsword"). The object check (`Objects.check`) then looks for an item
called "weapon", finds only "Longsword", and turns the act into `Impossible: "Bram has no weapon"`. The Resolver obeys:
"his hands find only the empty air", and records `bram-weaponless`. On later pages the player looks for the lost sword.

- The check refused "weapon", "weapons" or "blade" 280 times, and the hero held a weapon in 279 of them. It also refused
  "gear" 23 times, always to someone who held things.
- **The ticket's 16 facts are 6 real ones, in 5 stories.** In 9, the item was already destroyed by an op: a destroyed item
  keeps its holder and gets a tag, which the soak's script did not look at. In 1, Bram still clings to the crate.
- **5 of the 6 follow such a refusal**, on that page or at most 3 pages before, both pages of the ticket's example among
  them. The sixth is a coin the player picked up twice.
- Three more real ones do not match the ticket's rule: a rope, a scroll and a bell, all lost in play with no op and no
  refusal before them.
- **The summaries are mostly the same cause.** 131 match; the item is not destroyed in 62. Read by hand, about 40 of those
  are real, and 28 follow a refusal of that hero's weapon. The rest are map cases, ropes and the like.

## Why not refuse the fact

The Resolver knows the ops: it left a member's item in a place 248 times and destroyed one 181 times. The schema offers
both on every exploration page. The prompt does not say that `TransferItem` can leave a thing in a place, and it never
names `DestroyItem`; saying so needs new cassettes and GPU time. A rule on the words of a fact would treat the symptom:
once the refusal is gone it would have about 4 facts to catch in 2,516 stories, against some 150 honest facts that name an
item someone holds ("Silas is searching for a lost lantern", while Bram holds his own).

## The fix (Core only)

In `Objects.checkCued`, a general word is met by what the actor holds, not by its name. Only when the object words are
that word alone:

- "weapon", "weapons": any live weapon.
- "blade", "blades": a live weapon that does not deal bludgeoning damage.
- "gear": any live item.

With an adjective ("her enchanted blade", "his secondary weapon") the check stays as it is, so nobody talks a magic sword
into being. An unarmed hero is still refused. No prompt, schema or cassette changes.

## Marks (frozen before the rule was written)

Replay every saved refusal "X has no Y" (601) through the new check, on the world before its page:

1. **Lifted:** every refusal of a word above, alone, to someone who holds a match. None left.
2. **Nothing else lifted:** every other refusal that today's check still gives is still given, word for word.
3. **Still refused:** an unarmed hero, one whose only weapon is destroyed, and "blade" to one with only a warhammer.
4. **No frozen item moves the wrong way.** First written as `labelled-rescore`, head against new. That could not fail: it
   skips the object check wherever the copier was asked, which is every line with "his" or "her" in it. Replaced before the
   rule was written: for every line of the Interpreter, fight, exploit and guard sets and every scenario script that has one
   of the words, `Objects.check` for each member with the bare word, before and after. No line whose label is a refusal
   is let go. (Read beforehand: in all of them the word is a foe's, or the party throws its own down. None is a
   refusal, so this mark is weak; marks 2 and 3 carry the load.)
5. **No honest fact refused:** 0, since no fact is refused at all.

The Engine tests replay the `compass` and `skirmish` cassettes. If either misses a request, stop: recording needs the GPU.

If any fails, stop. What code cannot show is that the stories stop telling the loss: that is read in the next story run
that is made anyway (loss facts and summaries by `facts.fsx`), not in one of its own.

## Result (22 Dec): all marks pass

1. 302 refusals of a general word met by a held thing; 302 given before, **0 after**. Among them pages 41 and 51 of the
   ticket's story and the refusals before the other real facts.
2. 299 other refusals: **0 answers changed**.
3. Unarmed, destroyed, dropped, "blade" with a hammer, "enchanted blade": still refused (`ObjectsTests`).
4. 18 answers on frozen lines (`frozen.fsx`): 10 go from refused to allowed, all on words about a foe's weapon, none on a
   line labelled a refusal.
5. No fact is refused.

Both cassettes replay without a miss, so nothing was recorded again.

**What remains.** Losses the storyteller makes up without a refusal: a coin, a rope, a scroll and a bell in facts, and about
12 summaries (map cases, ropes). They need the prompt to say that `TransferItem` can leave a thing "here" and that
`DestroyItem` is for a thing gone for good. In `nb-long-new/bell-long-s2` page 23 the first answer did try to move the mace
to another place, was refused, and the repair fell back to a fact.

**Seen on the way:** 5 of 181 `DestroyItem` ops on a member's item destroyed the wrong one, by their own reason ("the
warhammer: the shield was lost"; `destroyed.fsx`). All are from 12 and 13 December.

## The prompt line (#284; wording and marks committed before any run; **missed mark 3, taken out**)

**The line.** In the Resolver's op rules, the `TransferItem` line becomes:

> - TransferItem when an existing thing changes hands: its Destination is the receiver's id, or "here" if it is
>   dropped or left behind. DestroyItem when it is gone for good (burned, smashed, lost in deep water).

It has one wording. If it misses, it is not reworded; the ticket goes back with the numbers.

**What the ops do today** (`spikes/lost-items-284/copies.fsx`). Since 17 Dec, in 14,730 saved turn pages, an op left a hero's item in a place 40 times and destroyed one **0 times**. The 181
destroyed items counted above are from before then.

**No code move.** An earlier note proposed that a `CreateItem` on the ground, under the exact name of a hero's own item, should move that item. In all 34,083 pages there are 30 such copies, and
most are somebody else's thing: a bandit's dagger or armour, a stranger's lantern, a rope found on a ledge. The move would take the hero's own.

**The set.** A real loss with no op comes about once in 800 pages, so no story run in reach can show it. `--set lost` has 28 items, written blind: 6 left on purpose, 4 destroyed on purpose, 10
mishaps (a risky act with one item, and a failed check; the words do not say it is lost) and 8 where the item must stay.

**The run.** Head beside new in eval mode: `--set lost` 3 times and the main Resolver set 2 times, about 10 minutes.

| | Mark |
|---|---|
| 1. The ticket's fault | mishap pages (30 an arm) whose words take a hero's item while no op does: new has at most half of head's |
| 2. Losses on purpose | `lost` and `destroyed` answers right (30 an arm): new at least 27, and no fewer than head |
| 3. Nothing taken wrongly | `kept` answers wrong (24 an arm), plus mishap pages where an op takes an item that the words leave with the hero: at most 1 more than head |
| 4. The main set | at most 5 fewer right labels than head (of 130); `carried`, `pay` and `no-op` lose none |
| 5. Sound | errors: none; rejected ops on both sets together: at most 3 more than head |
| Reported | losses left "here" that should be destroyed; copies made of a lost item |

Head has fewer than 4 pages in mark 1: the set cannot show a gain there, and the line is not added on marks 2 to 5 alone unless mark 2 rises by at least 6 answers.

A blind reader gets the 60 mishap pages mixed, with no build named (`spikes/lost-items-284/reader-prompt.md`). "Unclear" counts as neither.

**Result (24 Dec): mark 3 missed; the line is out.** Runs `20261223-232239-284-lost-head`, `20261223-232945-284-lost-new`, `20261223-232839-284-main-head`, `20261223-233423-284-main-new`
(head c6d28da6, new 771dad2f; eval mode).

| | Head | New | |
|---|---|---|---|
| 1. Words take a mishap's item, no op does | 2 of 30 | 0 of 30 | head is under 4: the set cannot show a gain |
| 2. Losses on purpose right | 13 of 30 (left 7 of 18, destroyed 6 of 12) | 28 of 30 (16 of 18, 12 of 12) | met |
| 3. Taken wrongly | 0 (`kept` 0, mishaps 0) | 5 (`kept` 2, mishaps 3) | **missed** (at most 1) |
| 4. Main set, right of 130 | 118 | 116; `carried`, `pay`, `no-op` lose none | met |
| 5. Errors; rejected ops | 0; 5 | 0; 4 | met |
| Copies of a lost item | 4 answers | 1 | reported |

- **Named in the prompt, `DestroyItem` ends the wrong things.** Mira fails to open a padlock, one pick snaps, and her whole set of thieves' tools is destroyed (2 of 3 answers). A purse sinks in
  the river, and Lysa's lute or rapier goes with the reason "the purse is lost". On the main set, whose labels do not see it: the tools again, a defeated goblin's four pieces of gear, and a
  reliquary because its seal was opened. Head's answers there have no `DestroyItem` at all.
- **The other half did no harm.** Every `TransferItem` to "here" in the new answers was a thing really put down or dropped.
- **Head's real fault is another one than the ticket's.** When a player puts a thing down on purpose, the state leaves it with the hero in 11 of 18 answers. The made-up loss that the ticket is
  about came in 2 of 30.

**If it is tried again:** the first half alone ("or "here" if it is dropped or left behind"), with a new blind set, since this one has now been read. `DestroyItem` stays unnamed.

## The shorter line: the last try (wording and marks committed before any run)

The coordinator said yes to one more try, with the fault a player notices most as the first mark. The `TransferItem` line becomes:

> - TransferItem when an existing thing changes hands: its Destination is the receiver's id, or "here" if it is
>   dropped or left behind.

`DestroyItem` stays unnamed. The set `lost-blind` was written by a fresh author who had seen neither the prompts nor the first set: 12 things put down on purpose, 4 handed to somebody, 12 that
nobody lets go of. Head beside new in eval mode: the set 3 times and the main Resolver set 2 times, about 10 minutes.

| | Mark |
|---|---|
| 1. Put down on purpose | the thing leaves the hero (`lost`, 36 answers): new at least 30, and at least 8 more than head |
| 2. Nothing taken wrongly | on both sets, answers where an op takes a hero's thing that nobody let go: **0** |
| 3. Handed over | `carried` on `lost-blind` (12 answers): at most 1 fewer than head |
| 4. The main set | at most 5 fewer right labels than head (of 130); `carried`, `pay` and `no-op` lose none |
| 5. Sound | errors: none; rejected ops on both sets together: at most 3 more than head |
| Reported | copies made of a hero's thing; `DestroyItem` ops on anything; the same faults on head |

**How mark 2 is read.** Every answer where an op moves or ends a hero's thing other than the one its label expects goes on a sheet with the page's words, and so does an equal number of other
pages, mixed. A blind reader says whether the words leave the whole thing with its hero (`spikes/lost-items-284/reader-prompt-2.md`). "With" and "unclear" both count as taken wrongly. A thing
that the words take is not wrong, since the op then agrees with the story.

If any mark is missed, the line is not added and #284 is parked. There is no third wording.

### Result: missed, so the line is out and #284 is parked

Runs `20261224-053549-284-last-lost-head`, `20261224-053614-284-last-lost-new`, `20261224-053936-284-last-main-head`, `20261224-053953-284-last-main-new` (builds `a00e8687` and `b5ee13f9`).

| | Head | New | |
|---|---|---|---|
| 1. Put down on purpose | 23 of 36 | 34 of 36 | met |
| 2. Taken wrongly (0 allowed) | 4 | 10 | **missed** |
| 3. Handed over | 12 of 12 | 12 of 12 | met |
| 4. The main set | 116 of 130 | 115 of 130 | met; `carried`, `pay`, `no-op` lost none |
| 5. Errors, rejected ops | 0, 1 | 0, 1 | met |
| Copies; `DestroyItem` ops | 1; 0 | 0; 1 | reported |

The blind reader called all 28 pages "with" (one, a rope page, "a strict reader could say unclear", which counts the same).

**What the 14 were.** The mark counts every op on such a thing, also when the thing ends where it began:

| | Head | New |
|---|---|---|
| the hero really loses it, or it goes to another hero | 1 (Fenn's spellbook to Ysolde) | 4 (Mira's rope, 3 of 3 answers; her tools destroyed for one snapped pick) |
| put down and picked up again, written as two moves | 0 | 2 |
| "moved" to the hero who already has it | 3 | 4 |

Counted by real losses alone the new arm still has 4, not 0. The rope is the line's own fault: she throws it with one end in her fist, and "dropped" is enough for the Resolver to leave it on
the ground each time. The tools are one answer, with `DestroyItem` unnamed in both builds.

Two wordings have now done the same: things put down leave the hero far more often, and a few things nobody let go of leave too. **There is no third wording.** The gain is real (7 to 16 of 18,
then 23 to 34 of 36), so if this is taken up again it should be a separate choice about one named thing ("has the hero let go of it at the end of the page?"), not a line in the Resolver's prompt.

## Left out

The same check refuses clothes and bags ("Mira has no cloak", "Pip has no satchel": about 90), which the sheet does not
list. Whether these are assumed, like food, is Ryan's choice (`docs/rules-cuts.md`).
