# What each act is for, and how many events it has (#579, #580)

**Neither landed** (results below). The code for the counts is kept on branch `claude/event-counts-580`; the words are its commit `cb65a0570`, reverted there.

30 December 2026. Ryan: "I think your act instructions are too explicit and will lead to repetitive stories", and acts "tend to be paced differently in films … so it wouldn't be the same prompt for each writer".

## What changes

- **#580, the count.** A full story has 3, 4 and 2 smaller events in its acts, where each had 3. A short one has 2, 3 and 2, a campaign 5, 6 and 4. Act 1 keeps its count at every length, so it ends as it did.
- **All but one** of an act's smaller events still come before its turning point, counted from the act as it was written. So a saved story keeps its own.
- **#579, the words.** One line for each act says what it is for: setup, confrontation, resolution. It names no kind of scene, no example, no length and no clock.
- The planner's own request (all three acts in one line each) does not change.

## Marks, fixed before any plan is written

Twelve worlds: ten of our lands and two of the tales. Each has one spine, written once, and every arm writes its three acts from that same spine. Three other worlds are for tuning the words.

| Arm | Count | Words |
|---|---|---|
| `head` | 3, 3, 3 | today's |
| `count` | 3, 4, 2 | today's |
| `both` | 3, 4, 2 | new |

Act 1 is asked for in the same words in `head` and `count`. So the difference between those two act 1s is noise, and no smaller difference counts.

**The count lands if**
1. Every act is written with a turning point and at least two smaller events, in as many stories as `head`, or one fewer.
2. The events of act 2 do not repeat each other: likeness within the act no higher than `head`'s by more than the noise.
3. Act 1 can still end: its count and its need are today's (a Core test), and `count` has no more act 1s left unwritten.

**The words land if**, against `count`:
1. All acts are written, as above.
2. The plans are no more alike, by code (two events of each act, and the turning points) and by readers, beyond the noise.
3. Readers do better at telling which act two of its smaller events are from. If they do no better, today's words stay (#579).

**Readers** are blind to the arm and are asked for differences only, never a grade. Two for each question. They see two smaller events of an act and not how many it has, nor its turning point, since those tell its number today.

They read two sheets (`plans.fsx sheets`, written before any gate plan was read):
- *Which act.* 36 acts, every world once, half of the worlds from `count` and half from `both`; a second sheet has the other halves. The score is acts named right out of 36 for each arm and reader.
- *Alike.* For each act, the twelve stories of every arm as a set. The reader lists the pairs that are the same story in other clothes. `head` against `count` in act 1 is the noise.

The words were frozen on 30 December after one reading of the three tuning worlds; nothing in them was changed.

**Not measured here:** how long an act takes in play. Plans cannot show it.

## Results, 30 December

**Mark 1 of the count failed.** Stories with all three acts complete: `head` 12 of 12, `count` 10, `both` 11. The mark allows one fewer.

- Two acts (`count` act 2, `both` act 1) had an event with fewer than three usable routes, so the act was refused. Play asks for such an act again on the next page (`ArcStep.before`); the plan writer here asks once.
- One act (`count` act 3) lost an event that happened in another act's land. Of two events, one was left.

**One repeat, its rule fixed before it runs:** `head` and `count` are each written once more from the same twelve spines. Over both runs (24 stories each), `count` may have at most two fewer complete stories than `head`. The failed mark above stays reported, whatever the repeat says.

**The words failed mark 2, so today's words stay (#579).** They showed no clear gain, and possible harm in act 2. Two blind readers listed the pairs of stories that are the same story in other clothes:

| Pairs, acts 1 / 2 / 3 | `head` | `count` | `both` |
|---|---|---|---|
| Reader 1 | 3 / 1 / 3 | 3 / 1 / 3 | 4 / 4 / 4 |
| Reader 2 | 2 / 1 / 2 | 2 / 2 / 3 | 3 / 3 / 3 |

- The mark is against `count`: 12 pairs to 7, and 9 to 7. `head` and `count` were level in act 1 for both readers (the noise).
- One pair of `both` in act 1, for both readers, rests on an act that was never written. Without it act 1 is level with `count` (3 and 2), and the difference is nearly all in act 2, where two of reader 1's four pairs were marked weak.
- Reader 1 said that the differences are about the size of their own close calls. `both` was also set P on every sheet by the draw; reader 2 was told to read it last.
- By code: likeness showed no difference. Words of somebody unmasked are in 11 events of `both`, 4 of `count` and 5 of `head`.

**Mark 3 was not clear either.** Acts named right: `both` 50 of 70, `count` 42 of 70. One reader of each sheet gave 22 against 22, the other 28 against 20. Act 3, the act that needed it, was 15 of 24 in both.

**The repeat of the count failed too, so 3, 3 and 3 stays (#580).** Complete stories over both runs: `head` 24 of 24, `count` 21; the rule allowed two fewer. In the repeat one act 2 was refused, again for an event with two usable routes.

- Two of the three were refused acts. More events in an act are more routes that must all be right, and one that is short refuses the whole act. Play would ask again on the next page, so there it is likely a late act and not a lost one; that was not measured.
- The third is an act 3 left with one event. An act of two has none to spare.
- With so few stories the difference could still be chance (0 against 3 of 24).
- The other two marks passed: act 2's events were no more alike within the act (0.012 and 0.004; `head` 0.011 and 0.006), and every act 1 was written.
- Plans show no gain from the counts, only that they do no harm to likeness. Whether act 2 feels longer needs play.
- `acts-of-campaigns.md` had already found no clear support: books lean to a bulky middle in 9 of 16, and the one computer game does the opposite.

**To take it up again:** first let an event that is short of routes be asked for alone, and an act 3 that loses an event ask for another. Then the same marks on new worlds.

**What the readers saw in all three arms:** a messenger or a dying person names the next town at the end of acts 1 and 2, and something central cracks or bursts in act 3. The first follows from the "way on" that #365 asks for. That sameness is there today, and neither change touched it.

**Evidence:** the plans, sheets, key and the readers' answers are in `evals/runs/20261230-act-shapes-579/` of the main checkout (ignored).
