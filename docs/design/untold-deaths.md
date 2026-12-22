# A hero dies and no page says so (#290)

22 Dec. Counts from the saved eval stories, no model (`spikes/untold-deaths-290`).

## The cause

**The page is written before the death happens, and code never corrects it.** Outside a fight the order is: dice, the
Resolver (beat, ops, summary), then the page's death save. So the third failure lands after the Resolver has written "Mira
lies unconscious". The beat and the summary stay as they were. The Narrator gets that beat and, in the list of facts, "Mira
dies". Every later page reads the summary.

| How the member died | Deaths | Untold by the ticket's rule | Death word in the page's summary |
|---|---|---|---|
| Death save outside a fight (rolled after the Resolver) | 21 | 16 | 1 |
| Damage or a fall from the Resolver's own ops, outside a fight | 15 | 8 | 1 |
| Death save in a fight (rolled before the Resolver) | 38 | 11 | 17 |
| Damage in a fight | 7 | 0 | 4 |

- **The second row is the same fault.** The Resolver writes a Fall; code rolls the damage afterwards, and only then is it a death.
- **In a fight the Resolver is told badly.** The turn reads "Mira is dying (death saving throw: 1 successes, 3 failures)", and
  the note after it says "DOWN ALL ROUND: Mira", the same words as for someone unconscious.

**What later pages are told.** The sheet line does say DEAD on all 623 pages that begin with a dead member. On 474 it says
"conditions: DEAD, Prone, Unconscious", since nothing takes those off at death. After 9 of the 81 deaths the member's own
description still says unconscious. The summary lines above it say so too. On 220 of the pages the dead member was given
something to do; code refused every one, but told the Resolver only that "Fenn cannot act right now".

## Is the count right?

81 deaths is right; 35 is rough in both directions. I read all 35, and the matching sentence of the 46 "told".

- About 15 of the 35 hint at it in the narration ("the light faded from her eyes"), because the Narrator had the fact. None
  of those summaries outside a fight says it, and the next page usually has the hero unconscious again.
- Some of the 46 are not told: "the words died in his throat", "the bitter tang of death", another member's death.

The firmer number is the summary, since later pages build on it: **23 of 81 have a death word, and 2 of the 36 outside a
fight.**

## The fix (code)

1. **The page says it.** When a page's events kill a party member, code adds one sentence, "Mira is dead.", to the end of the
   summary and of the beat, after the last die and before the Narrator is asked. The summary is the caption under the
   picture, the Journal's line and the "story so far" line, so the player sees it whatever the prose does, and every later
   page reads it. Always added, with no check of the words: a fight's summary may then say it twice.
2. **Later pages say only dead.** A dead member's sheet line reads "conditions: DEAD" and "Now: dead", with no Unconscious,
   Prone or old description. The state itself does not change.
3. **A fight says it plainly.** The third failure reads "Mira dies (death saving throw: 3 failures)". The note has its own
   line for the dead, apart from those who are down.
4. **An order to the dead is refused as such:** "Mira is dead", not "cannot act right now".

**Cassettes: none to record again.** No party member goes down in `compass` or `skirmish`, and the lines for dead foes stay as
they are. The Engine tests decide: if a request misses, stop. **#284's line does not fit here.** It goes in the Resolver's
fixed instructions, which are in every request, so it would cost both cassettes; it should keep waiting.

## Not chosen

**Rolling the death save before the Resolver.** It would give a better beat, but a member on two failures could die before
the potion the player gives them on that page is applied. It also does nothing for deaths by the Resolver's own damage. If
mark 2 fails, this is the next thing to weigh.

## Marks (frozen before any code)

Sets: `spikes/untold-deaths-290/frozen.tsv`, all 80 pages with a party death (35 outside a fight), and the 73 pages after
them where someone still lives. Both arms run this week's code, head against new. The saved text is not used as the head arm,
since it comes from many builds.

1. **Offline, by code:** the stored summary names every dead member: 81 of 81.
2. **The narration tells it.** Each death page is told again from its saved beat and events. I read them with the arms mixed
   and hidden. The question for each: does this page leave the reader in no doubt that the hero is dead? New: at least 32 of
   35 outside a fight, and at least 40 of 45 in one.
3. **The next page keeps it.** Each following page is played again as a whole turn, with the player's saved words (many
   believe the hero alive: "shake him awake"). Read blind: is the dead hero written as living (breathing, unconscious,
   waking, acting)? New: at most 7 of 73, and at most half of head's.
4. **Nothing else moves:** both cassettes replay without a miss, and every request on a page with no dead or dying member is
   the same, byte for byte.

A failed mark is recorded, not moved.

## GPU cost

In play mode, Gemma only, from the saved timings: narrator 80 pages x 2 arms x 1.5 s, about 4 minutes; next pages 73 x 2
arms x 7.6 s, about 19 minutes. **About 25 minutes in one run,** with no pictures or voice. One run per arm: with 73 to 80
pages, a gap this size does not need repeats. If mark 3 lands within 3 pages of its limit, I ask for a second run.
