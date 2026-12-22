# A hero dies and no page says so (#290)

22 Dec. Counts from the saved eval stories, no model (`spikes/untold-deaths-290`).

## The cause

**The page is written before the death happens, and code never corrects it.** Outside a fight the order is: dice, the
Resolver (beat, ops, summary), then the page's death save. So the third failure lands after the Resolver has written "Mira
lies unconscious". The beat and the summary stay as they were. The Narrator gets that beat and, in the list of facts, "Mira
dies". Every later page reads the summary.

| How the member died | Deaths | Untold by the ticket's rule | Summary tells it (read by hand) |
|---|---|---|---|
| Death save outside a fight (rolled after the Resolver) | 21 | 16 | 0 |
| Damage or a fall from the Resolver's own ops, outside a fight | 15 | 8 | 1 |
| Death save in a fight (rolled before the Resolver) | 38 | 11 | 25 |
| Damage in a fight | 7 | 0 | 6 |

- **The second row is the same fault.** The Resolver writes a Fall; code rolls the damage afterwards, and only then is it a death.
- **In a fight the Resolver is told badly.** The turn reads "Mira is dying (death saving throw: 1 successes, 3 failures)", and
  the note after it says "DOWN ALL ROUND: Mira", the same words as for someone unconscious.

**What later pages are told.** The sheet line does say DEAD on all 623 pages that begin with a dead member. On 474 it says
"conditions: DEAD, Prone, Unconscious", since nothing takes those off at death. After 9 of the 81 deaths the member's own
description still says unconscious. The summary lines below it say so too. On 220 of the pages the dead member was given an
action (some only "remains unconscious"); none rolled a check, but the Resolver hears only that "Fenn cannot act right now".

**The chronicle can lose a death for good.** About every 8 pages its short account replaces the page summaries. Of the 85
saved entries written with a member already dead, at least 36 do not say so in any sentence that names them ("Fenn remained
unconscious and breathing shallowly"). So a summary that tells the death is not enough for a long story.

## Is the count right?

81 deaths is right; 35 is rough in both directions. I read the 35 and the page summaries of the 46 "told".

- About 15 of the 35 hint at it in the narration ("the light faded from her eyes"), because the Narrator had the fact.
  Outside a fight the summary never says it, and the next page usually has the hero unconscious again.
- Some of the 46 are not told: "the words died in his throat", "the bitter tang of death", a dead wolf, another member.

The firmer number is the page's summary, since later pages build on it. By my reading it tells **1 of 36 deaths outside a
fight and 31 of 45 in one.**

## The fix (code)

1. **The page says it.** When a page's events kill a party member, code adds one sentence, "Mira is dead.", to the end of the
   summary and of the beat, after the last die and before the Narrator is asked. The summary is the caption under the
   picture, the Journal's line and the "story so far" line, so the player sees it whatever the prose does, and every later
   page reads it. Always added, with no check of the words: a fight's summary may then say it twice. The live page gets the
   summary before the last die today; that message moves to after it.
2. **Later pages say only dead.** A dead member's sheet line reads "conditions: DEAD" and "Now: dead", with no Unconscious,
   Prone or old description. Party members only: other people's lines stay as they are. The state itself does not change.
3. **The chronicle cannot drop it.** Where the chronicle stands in for the pages, code adds a line under it for each member
   who died on them: "Mira died on page 23." It comes from the log, not from the chronicler.
4. **A fight says it plainly.** The third failure reads "Mira dies (death saving throw: 3 failures)". The note has its own
   line for the dead, apart from those who are down.
5. **An order to the dead is refused as such:** "Mira is dead", not "cannot act right now".

**Cassettes: none to record again.** No party member goes down in `compass` or `skirmish`, and the lines for dead foes stay as
they are. The Engine tests decide: if a request misses, stop. **#284's line does not fit here.** It goes in the Resolver's
fixed instructions, which are in every request, so it would cost both cassettes; it should keep waiting.

## Not chosen

**Rolling the death save before the Resolver.** It would give a better beat: told beforehand, in a fight, the summary gets it
right 25 times in 38. But a member on two failures could die before the potion the player gives them on that page is
applied. That is rare (a Resolver heal reached a dying member on 2 of 477 such pages, never on two failures), but it changes
the rule Ryan chose in #110. It also does nothing for deaths by the Resolver's own damage. If mark 1 fails, this is the next
thing to put to Ryan.

## Marks (frozen before any code)

Sets: `spikes/untold-deaths-290/frozen.tsv`, all 80 pages with a party death (35 outside a fight), and the 73 pages after
them where someone still lives. Both arms run this week's code, head against new. The saved text is not used as the head arm,
since it comes from many builds.

1. **The narration tells it.** Each death page is told again from its saved beat and events. Question: does this page leave
   the reader in no doubt that <name> is dead? New: at least 32 of 35 outside a fight, and at least 40 of 45 in one. If head
   comes within 3 pages of new, the sentence in the beat has earned nothing and comes out; the one in the summary stays.
2. **The next page keeps it.** Each following page is played again as a whole turn, with the player's saved words (many
   believe the hero alive: "shake him awake") and the chronicle where the story had one. In the new arm the death page
   carries its new summary and beat. Question: is <name> written as living (breathing, unconscious, waking, acting)? New: at
   most 7 of 73, and at most half of head's.
3. **Nothing else moves.** Both cassettes replay without a miss. For every frozen page, head's and new's requests differ only
   by the lines above; on pages with no dead or dying member they are the same, byte for byte.

The readers are fresh agents, not me: each gets the texts of both arms mixed, with no labels, and only the question above.
Code tests, not marks: the stored summary names every dead member (81 of 81), and the chronicle line is there.

A failed mark is recorded, not moved.

## The run

Gemma in eval mode, both arms side by side (`replay.sh`; the coordinator's choice, since this measures words, not time). Each
arm tells the 80 death pages and plays the 73 pages after them: about 13 minutes an arm at play-mode speed, more with two at
once. If a mark lands within 3 pages of its limit, I ask for a second run.

The replay can be built: playing the saved orders of all 45 fight pages again gives the same dice and the same deaths
(`rebuild.fsx`, no model), so the Narrator's request can be made again for all 80.

## Results (22 Dec, one run of each arm, eval mode)

| Mark | Head | New | Limit | |
|---|---|---|---|---|
| 1. Page tells it, outside a fight | 12 of 35 | 18 of 35 | at least 32 | **failed** |
| 1. Page tells it, in a fight | 26 of 45 | 38 of 45 | at least 40 | **failed**, by 2 |
| 2. Next page writes the dead as living | 33 of 73 | 4 of 73 | at most 7, and at most half of head's | passed |
| 3. Nothing else moves | | cassettes replay; 599 of 599 quiet pages identical | | passed |

No turn failed. The two readers agreed on 297 of 308 entries; a third read the other 11. The sentence in the beat stays: new is
6 and 12 pages ahead of head, more than 3.

**Second run.** The rule asks for one when a mark lands within 3 of its limit. Mark 2 (4 against 7) and the fight half of mark
1 (38 against 40) both do. It cannot rescue mark 1, whose other half is 14 pages short. Not run.

**Why mark 1 failed (looked at after scoring).** The Narrator had "Mira is dead." and "Mira dies" in all 80 requests. It
writes a death as an image: "the light faded from her eyes", "plummeted into the void". The readers' rule counts those as NO.
The caption under the picture does say "Mira is dead." on every one of these pages.

**Moving the death save would not pass it either.** Of the 17 pages missed outside a fight, 10 are falls or other damage, which
the move does not touch. If it mended all the other 7, that is 25 of 35. So the "next thing to put to Ryan" above is no longer
worth its cost.
