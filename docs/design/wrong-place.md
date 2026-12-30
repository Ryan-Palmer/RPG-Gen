# People in the wrong place (#493, #496, #572; fault 11 of the third rehearsal)

30 December 2026. From saved stories first (no model), then one short question run.

## Which causes make the cases

Fault 11: in 7 of 18 stories somebody is left behind or is in two places. Each case read beside its log:

| Cause | Cases | Who mends it |
|---|---|---|
| Somebody goes or is taken away on the page and the log keeps them beside the party | bell-36 seeds 2, 6, 7 | #589: a field of the Resolver's answer says who has gone. Nothing here |
| The page has somebody with the heroes, the log has them elsewhere, and `Beside` (#573) **is not asked**: the page calls them by a part of their name ("Silas" for Silas the Sullen), or only the plan names them ("the trembling man" on the page, Vane in the plan) | compass-36 seed 1, bell-36 seed 3 | **here** |
| The page describes a man the log has, and names nobody | bell-36 seed 5 | one-off |
| The next place's page begins with somebody left at the last | compass-36 seed 5 | `Beside` does it today |

`Beside` asks only when the page has the **whole** name. It is the second cause, and a hole in a rule that works.

## The mend

`Beside.asked` also asks about somebody whom

1. the page calls by the part of their name that means them alone: `PlayersView.opens`, the rule that already says whether a page gives a name (#432); or
2. only the plan names (whole, or by that rule); the question then reads the plan before the page.

The question, its two orders, its bar (0.95 in both) and every exclusion (a fight, the dead, the held, foes, shared names) stay as #573 froze them. No new word list, no prompt changed.
A wrong "not asked" leaves things as they are.

## Marks, before the run

The people of all saved turn pages since 27 December whom the new rule adds: 176 (76 by a short name, 100 by the plan alone). Nothing is tuned on them, so all are the gate. A reader who does not see the answers reads every scene that the question would move, mixed with as many that it would not.

| Mark | Passes when |
|---|---|
| W1 right | at least 9 in 10 of those moved are with the heroes, by the reader |
| W2 never a wrong meeting | at most 1 in 20 of those moved is plainly elsewhere |
| W3 worth its place | at least 10 are moved rightly; for each of the two parts at least 4, or that part goes out |

## Result

176 asked, 46 moved; one blind reader over 92 mixed scenes.

| Mark | Result | |
|---|---|---|
| W1 right | 45 of 46 | passes |
| W2 plainly elsewhere | 1 of 46: a merchant on the road, left behind as the heroes climb on | passes (2 allowed) |
| W3 worth its place | 29 by a short name, 16 by the plan alone | passes |

- The 46 come from about 20 stories: in a saved log nobody is moved, so the same person is asked about page after page (nine times for one group). In play the first move ends that.
- Of the 46 that were not moved, the reader has 7 with the heroes: misses, which leave things as they are.
- **A slip of the run:** the 29 short names were first asked in one order only. Play asks both, and both must be sure, so the second order can only move fewer. Asked since: all 29 are sure in both orders, so none is taken back.

## After the review: the plan's part is out

An outside review of the joined batch found that the second part can unmask somebody: the page says "a hooded man", the plan says he is Vane, and the move has the people list name him as here. The players know only what their characters know. Code cannot tell whether a page keeps somebody unknown, so part 2 is out for now. **The cost:** the 16 moves of 46 that it made, bell-36 seed 3 ("the trembling man") among them; those people stay where the log has them, as before #493. **To bring it back:** a fourth answer to that question, "there, but the page does not let the heroes know them", which moves nobody, with new marks and unseen pages.

The review also found that a title alone ("The Iron Warden", "The Captain") was matched in "Warden Brannoch". A title before a capitalised word no longer counts, and neither does a title that somebody else in the log bears.

## A fresh reader of the code

Asked for honest play that the change breaks. Mended: "Captain Silas" beside the heroes no longer opens Silas the Sullen far away (a part of a name counts only when nobody else, dead or alive, has the word); whom the page names is asked before whom the plan names (three are asked at most).
Left: "the ferryman" in small letters does not mean The Old Ferryman (it may be any); if the plan brings somebody whom the page leaves out, they may be moved untold (none seen in the 16).

## Left alone

- **#493** (arrives again): both cures failed their marks (`arrives-again.md`), and it is rare on ordinary pages (1 of 135 read). What is left needs a changed prompt.
- **#496** (in the heroes' boat): one case. The log had the person there and no page had told of them; no rule of code can tell that from an honest first meeting.
- **#572** (the event is here, its person is not): the rule failed (`event-without.md`). The part that came from a log behind the page is #573's and this one's. The rest is the plan's.
