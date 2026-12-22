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
4. 18 answers on frozen lines (`frozen.fsx`): 11 go from refused to allowed, all on words about a foe's weapon, none on a
   line labelled a refusal.
5. No fact is refused.

Both cassettes replay without a miss, so nothing was recorded again.

**What remains.** Losses the storyteller makes up without a refusal: a coin, a rope, a scroll and a bell in facts, and about
12 summaries (map cases, ropes). They need the prompt to say that `TransferItem` can leave a thing "here" and that
`DestroyItem` is for a thing gone for good. In `nb-long-new/bell-long-s2` page 23 the first answer did try to move the mace
to another place, was refused, and the repair fell back to a fact.

**Seen on the way:** 5 of 181 `DestroyItem` ops on a member's item destroyed the wrong one, by their own reason ("the
warhammer: the shield was lost"; `destroyed.fsx`). All are from 12 and 13 December.

## Left out

The same check refuses clothes and bags ("Mira has no cloak", "Pip has no satchel": about 90), which the sheet does not
list. Whether these are assumed, like food, is Ryan's choice (`docs/rules-cuts.md`).
