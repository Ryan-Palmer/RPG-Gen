# The first secret: the plan knows the cause, and code sends only the sign (#380)

30 December 2026. **Closed on 31 December: names in the plan did not reach the page (see the end). The code is out.** It follows `first-mystery.md` (a cause written by one more call: good plans, failed in play) and `first-mystery-next.md` (somebody who knows it: stopped).

## The count

286 new plans in the saved runs since 27 December (`spikes/first-secret-380/now.fsx`; a fork counts once; the player's own files are left out). Two blind readers with December's sheet; a row holds what both say.

| The first secret | Plans | Only a sign | Says who or what | Says why too | They differ |
|---|---|---|---|---|---|
| **A copy of an event's lead** (all tales, lands and campaign files, most scripts) | 213 | **194** | 11 | 0 | 8 |
| of these: tales | 135 | 129 | 3 | 0 | 3 |
| of these: our lands | 22 | 17 | 3 | 0 | 2 |
| of these: campaign files | 3 | 3 | 0 | 0 | 0 |
| Written by the notebook step itself (scripted hunts, some scripts) | 73 | 9 | 25 | 37 | 2 |
| *The event behind the 213 leads* | *213* | *97* | *96* | *14* | *6* |

**So it is not mended:** 91% are only a sign, against 88% of all first secrets in December. The campaign files' `Truth` goes to the Resolver by another way and is not in their secret.

**Does the plan know?** 90 plans, both readers; in 80 of them the secret is only a sign.

| Of these 80 | Says nothing | Who | Why too | They differ |
|---|---|---|---|---|
| The event alone | 18 | 43 | 4 | 15 |
| **The whole plan** | **2** | **23** | **43** | 12 |

The readers' quotes for it come from the event or from who it needs in 50 and 59 of the 80. The rest come from elsewhere in the plan.

**The first ten pages:** 27 long new stories, cut at page 24, two readers for each. They listed 101 and 102 mysteries.

| | One reader | The other |
|---|---|---|
| A page tells who or what by page 24 | 24 | 28 |
| A page tells why | 15 | 17 |
| **No page answers it** | **77** | **74** |
| The notebook's secrets alone hold who or what | 23 | 20 |
| The whole plan holds who or what | 64 | 59 |
| The plan holds the full cause, and no page tells it | 29 | 26 |
| The plan holds nothing on it (drag marks, lights, tracks that the pages made up) | 16 | 18 |
| The story's first mystery is told, of 27 | 7 | 6 |

Limits: all readers are one model; 27 stories are few; a mystery may be answered after page 24.

## The design

1. **No new call, question, field or prompt.** The arc stays as it is planned, and the lead stays the secret's key and the pointer to the place.
2. **Code adds who is there.** Where a truth is written out for the model, it is now the lead, its place (as today), and then the living beings that the event needs, each with their role and aim from the cast: "There: {name}, {role}; wants {aim}."
3. **It claims no more than the plan does.** It never says "behind it": the being may be the one who did it, or the one it happened to.
4. **It leaves out the event itself.** That has not happened yet, and the party is to meet it at its place.
5. **Only an earned truth.** Until its clues are found nothing changes, and no page is sent any of it. After that nothing presses the player: it waits until they ask, as today (#507).
6. **One function in Core** (beside `StoryArc.withPlace`), used by the four places that write out an earned truth: the Resolver's note, the question to a person, the told check and the lore. The told check gets stricter by itself: a page that tells only the smell again no longer counts as told.
7. **`Notebook.waiting` must test the lore against the whole text.** Today a smell in the lore ends the wait.
8. **Reach:** 131 of the 213 events (61%) need a person or a creature: 77 of 135 tales, 20 of 22 lands, 3 of 3 campaign files. The others stay as they are, and so do side quests with nobody in them, secrets that are never earned, and the signs that pages make up.
9. **Risks:** the one named is a bystander, and the page makes them the cause; a role gives away more than this secret (#444); in a campaign file a role may hold the heart of its secret, so files stay out until that is read.
10. **It can be judged on saved stories,** since no plan changes: the same page, old and new.

## As built (the coordinator's yes to points 1 to 10, 30 December)

`StoryArc.earnedTruth` writes the text; `StoryArc.untold` says which truths wait. Two changes to the points above, both made before any reader saw a text:

- **Point 2, "There: ..." became "It has to do with Kaelen (a dying courier clutching a sealed case; wants to deliver it)."** My own look at the texts showed that an event may need somebody who is only named by it: "There is The Silversmith" stood for a ledger with a payment to them. The new words are true of a doer, a victim and a name in a ledger, and say nothing of where anybody is. So somebody who has left is not said to be there either, and an event without a place gets the words too.
- **What may be hidden never comes along.** The arc writer writes every role in secret, and no field says which role hides something. So code goes by whom the party can know: somebody whom a page has made has only their name, for they may hide the rest; so has whoever is behind an act. Role and aim come only for somebody no page has made yet. Nobody of a campaign file, nobody dead, and no name that the lead says already.

**Real reach:** of 227 plans whose first secret was earned (forks of older stories too), 121 get the words (53%). In many of them the party has met the person by then, so it is a name and no more.

## Step 1: marks, set before any reader saw a text

60 of the 121 as this build writes them, mixed with 60 texts of v2 from other plans. Two new blind readers, `spikes/first-secret-380/step1-sheet.md`. A yes counts when both say it; a fault counts when either says it.

| | Mark | Passes when |
|---|---|---|
| S1 | who or what is clear, by both | at least 45 of 60 |
| S2 | gives the event away before its time, by either | at most 1 of 60 |
| S3 | tells something false, by either | none |

Reported: S1 for v2's texts, S1 for names alone and for names with a role apart, and December's stricter label. My guess: S1 above 50, and few causes.

If S1 fails, #380 closes.

### First reading (30 December): S2 failed

| | Mark | Result |
|---|---|---|
| S1 | at least 45 of 60 | **58** (v2's texts: 1 of 60) |
| S2 | at most 1 of 60 | **2: failed** |
| S3 | none | 0 |

By December's label the 60 are 33 WHAT, 6 CAUSE, 14 SIGN, 7 where the readers differ; v2's are 59 SIGN and 1 WHAT. Both faults, and all 6 causes, are among the 11 texts that had a role and an aim: the plan writes some roles as a picture of the event ("hiding in the reeds"). A name alone gave nothing away in 49 of 49, and was clear in 47.

A fresh reader of the code found the role at fault three times more: it can say what somebody hides, since only a front's owner was held back; `Replies.check` threw away a spoken reply that repeated the role, as the note had asked; and `Truths.withoutLore` dropped a true fact about somebody on the page that brought them in.

### The mend: a name, for everybody

No role and no aim. The Resolver has the roles of those the story may bring in already, in its own note. Two more from that reading: `Truths.withoutLore` looks at the lead alone again, so the fourth place needs no change; and a lead of an act that is over waits no longer (`World.overLeads`), which it did before #380 too.

**Second reading, the same marks**, set down before it: the 60 texts of the reach (120 of 227 now) that no reader has seen, 60 of v2's, two new readers, the same sheet. There is no third set: if a mark fails here, #380 is not joined.

**Result (30 December): S1 60 of 60, S2 0, S3 0: all pass.** v2's texts: 2 of 60 clear. By December's stricter label the 60 are 7 WHAT, 16 SIGN and 37 where the readers differ, no cause. So a player learns who is bound up with the sign, and must still find out what they did and why. A text says a name, so S1 was nearly sure to pass; whether a page tells it, and whether that helps, only play shows.

## Step 2: marks, set before any page was played (31 December)

**The stories:** 24 saved ones from 24 runs since 27 December, picked by chance (`stories.fsx`, seed 3803): each cut at the first page after the earning where the truth still waits in both builds and has somebody to name. No fight, no campaign file. Each plays three pages on: a line that asks who or what is behind the sign, then two lines about something else. The lines are by a fresh agent that saw only the pages. Head is `3c773e47d`; both builds play the same pages and lines. About 150 pages, some 20 GPU minutes in two slots.

Two blind readers, arms mixed, `step2-sheet.md`.

| | Mark | Passes when |
|---|---|---|
| P1 | a page names whom the sign has to do with, by both readers | at least 12 of 24, and at least 8 more than head |
| P2 | the event given away before the party comes upon it, by either | at most 1 more than head |
| P3 | something false said of them, by either | at most 1 more than head |
| P4 | the same sign again: pages 2 and 3, which did not ask, that tell the sign after an earlier page of the three did, the two readers' mean | no more than head |
| P5 | failed turns | no more than head |

Reported: the sign laid at somebody else's door; the truths counted as told by the told check; P1 where somebody besides the party was there. One run each, so P4 has noise of a few pages; the mark stays strict all the same.

If P1 fails, the change does nothing for the player and is not joined. If P4 fails alone, one mend of the return, and one more play of the same size after a yes.

### Result (31 December): P1 and P4 failed, the code is out

Runs `20261231-000520-380-head` and `20261231-000951-380-new`, 24 stories and 72 pages each.

| | Mark | head | new | |
|---|---|---|---|---|
| P1 | new at least 12, and 8 more than head | 5 | 8 | **failed** |
| P2 | at most 1 more | 0 | 0 | passed |
| P3 | at most 1 more | 1 | 1 | passed |
| P4 | no more than head | 9 | 12.5 (11 and 14) | **failed** |
| P5 | no more than head | 0 | 0 | passed |

The sign laid at somebody else's door: 4 and 2 by the two readers, the same in both builds. The told check counted 8 truths told in head and 6 in new, whose check asks for the name as well. Where somebody besides the party was there: 5 and 6 of 16.

**What stands in the way is the page, not the plan.** I read the first page of the 16 stories that did not name anybody. Of the 10 that asked somebody, all but one or two evade: they babble, faint, shake their head or speak of something else. Of the 6 that searched, most find nothing or only more signs. The truth stood in the notes with its name, and the page did not tell it. December's tests of a plan with a whole cause ended the same way (`first-mystery.md`). So a better truth in the plan is not worth another try while pages do not hand over the ones they have.

The code was `2090e37ea` (gate good, run 52864651169); `texts.fsx` and `stories.fsx` need that build. One fault it mended is there without #380 too: an earned lead of an act that is over goes on waiting, since `Notebook.waiting` asks for `World.spentLeads` where `World.overLeads` is meant.
