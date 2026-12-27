# A hero gets out of the way and is still hit (#547)

27 December. **Decided (the coordinating session): way A, in the wide form. Built; marks 1, 3 and 4 hold, mark 2 fails (see Result).** The list: `spikes/dodged-547/list.fsx`; each line with its label: `labels.tsv` beside it.

## The count

The bug hunt counted 4 of 7. By reading, **one of its four is this fault**:

| Case | What it is |
|---|---|
| `161437-hunt-bot` p16, Pip rolls away from the skeleton's blade | **The fault.** Won with 23, then hit for 8 by that skeleton |
| `123110-509-play-new` p31, Mira sidesteps to find an opening | Not the fault. She got the opening. A second foe hit her, already with Disadvantage |
| `173725-286-b-new-s2` p13, Mira scrambles to her feet | She stands up. The build was older than the edges (#398) |
| `154046-286-b-new` p4, Ysolde explains to avoid trouble | Talk, not a dodge |

So I read all won Acrobatics and Dexterity tries since 22 December that gave no edge: 82, in 73 wordings. One reader (this session), not blind. Copies of one line count once.

| What the hero does | Lines | Struck at after the win | Hit |
|---|---|---|---|
| Dodges a blow | 4 | 2 | 2 |
| Backs off, gets out of reach or behind cover | 19 | 13 | 6 |

On 2 of these 15 lines the foe already had Disadvantage for another reason. On the other 13 the blow was rolled as if the hero had done nothing. Tries by Athletics are not in the table; a few are the same ("rushes for the crate to use it for cover").

## The cause

1. **On the first page of a fight there is no Dodge.** That page is planned by the exploration Interpreter, and its schema hides Dodge (`Turn.fs`). So a dodge becomes a check, mostly at DC 15. Orders whose words speak of dodging:

   | | Dodge | Check or contest | Other |
   |---|---|---|---|
   | First page of the fight | 0 | 18 | 4 |
   | Later pages | 14 | 6 | 1 |

   (A loose word match, so a few are not dodges; replays of one line are counted each time. Code itself gives Dodge on first pages, to a hero with no order.) On a later page the same words cost no roll and always work.
2. **The edge question has no answer for it.** It asks what the act does *to the foe*. For Pip: OTHER, 0.93 and 1.00. That is right.
3. **The won-tries question does not offer it, and comes too late.** Its list is sees, breath, wound bound, footing, beside a friend, thing in hand. For Pip: footing, 0.96 and 0.79. It is asked after the whole round, and no answer but the thing in hand changes the state.

## Which edge fits

**The Dodge that Core has, as the monk's Patient Defense keeps it** (`Dodging`). Attacks on the hero have Disadvantage and their Dexterity saves have Advantage, until their next turn begins. It goes over to the next page, so it also helps when the foe struck first in this round. The page's facts already have words for it: "Pip is on guard, hard to hit".

Not Hidden: that also gives the hero's next attack Advantage. Not Hindered either: it puts Disadvantage on all that foe's attacks, on anyone, for four rounds. Both are stronger than a Dodge.

## The rule

**A won try to get out of the way gives the Dodge. A lost one gives nothing.** The Dodge action gives the same with no roll, so a hero who does this every round never does better than one who dodges every round. The simulation marks of #398 do not need a new run.

- **A second act gives no Dodge on top** (decided 27 December, before any run): "dodges the strike and snatches the silk" is OTHER, if the question can tell it surely. What becomes of the silk is judged as today.
- **How wide:** the ticket is about the 4 dodges. The 19 lines that back off or take cover are the same wish in other words, so they count too.

Something must tell such a try from standing up or running to a friend. **This is not only code:**

| Way | For | Against |
|---|---|---|
| **A. A question of its own, only after OTHER (recommended)** | Asked before the dice, and only for Acrobatics, Athletics, Dexterity and Strength. The edge question and its marks (#398) stay as they are | A new question: about 3 GPU minutes, and about 0.3 s on roughly one round page in five |
| B. A fifth answer in the edge question | No new call | Changes a question that passed its marks; its blind set is spent |
| C. Code only: every won Acrobatics or Dexterity try with a clear OTHER | No GPU | Only 23 of the 73 wordings are this. "Scrambles toward the brass dials to disrupt the machinery" would also be a Dodge |

The question of A, in both orders:

> If {hero} succeeds, is {hero} harder to hit?
> CLEAR: {hero} dodges a blow, backs away or runs from the enemy, gets out of its reach or gets behind cover
> OTHER: {hero} gets up, finds their footing, goes to a friend, a thing or a better place to strike from, also strikes or takes something, or does something else

Gemma writes both words as one token (`tokens.fsx`, #417). CLEAR at 0.8 or more in both orders gives the Dodge. Any doubt, or a failed call, gives nothing, as today. When CLEAR is won, code's own line tells it and the won-tries question is not asked.

**Left open:** 4 of the 22 dodges on first pages were ordered as an attack, a save or an impossible act; this does not reach them. And a dodge on the first page still needs a roll, and a lost one gives nothing. To give it with no roll, as later pages do, code could turn CLEAR into the Dodge action before the dice. That is a change of its own.

## Marks, before any run

**Tuning:** the 73 lines of `labels.tsv` (DODGE and OFF are CLEAR, NO is OTHER, DODGE+ is a second act). The wording may change here only.

**Gate:** 65 new lines by another writer, committed unread and run once, three times each: 30 that get away, 30 that do not (standing up, footing, to a friend, to a thing, round the foe), and 5 with a second act, reported apart with no mark. Each line goes through the edge question first and then, as in play, through the new one only after a clear OTHER. A line counts by most of its three answers.

1. Of the 30 that do not, at most 2 get the Dodge.
2. Of the 30 that get away, at least 24 get the Dodge. Those that the edge question takes (an opening, a hindrance) count as missed, and are listed.
3. By tests: after a won CLEAR the foe's roll is the same as after `/dodge`, whether the foe acts later in this round or first in the next. A lost roll, a held hero and a failed call give nothing.
4. Compass and skirmish replay with no new recording.

If mark 1 fails, it is not built. If only mark 2 fails, the coordinator decides: a missed line is as today.

## Result

About 2 GPU minutes. The sets are `evals/dodges/seen.json` and `blind.json` (now spent); the command is `dodges`. A second reader who had not seen the writer's labels agreed on all 80 lines written; the first of each kind, in a shuffled order, were taken.

**Tuning**, two wordings, once each. The one with fewer mistakes was kept:

| Wording | Gets away: Dodge, of 22 | Does not: Dodge, of 50 |
|---|---|---|
| "gets out of the enemy's reach" (`20261227-190715-547-tune1`) | 16 | 0 |
| **"backs away or runs from the enemy" too** (`20261227-190803-547-tune2`) | **21** | **2** |

**Gate** (`20261227-190857-547-gate`, commit `33ef344e9`, run once):

| Mark | Result |
|---|---|
| 1. Lines that do not get away: at most 2 of 30 get the Dodge | **Holds: 0** |
| 2. Lines that get away: at least 24 of 30 get the Dodge | **Fails: 19** |
| 3. By tests, the same blow as after `/dodge` | Holds |
| 4. Compass and skirmish replay | Holds: no new recording |
| No mark: lines with a second act | 0 of 5 get the Dodge |

**Why mark 2 fails.** The new question was right on every line that reached it (19 of 19). The other 11 never reached it, because the edge question had not said a clear OTHER: 4 times a clear WEAK, 7 times unclear odds, which hinder the foe by the rule of #398. So those heroes are not left with nothing: the foe's blows have Disadvantage, as before this change. That is more than a Dodge, and not new.

**Not done:** to ask the new question after unclear odds too. It would give the plain Dodge to some of those 7, in place of the longer hindrance. It needs a new blind set.
