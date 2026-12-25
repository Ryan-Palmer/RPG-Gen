# What a person tells about a place is not there when the party comes (#498)

25 December 2026. Counted on saved stories, no GPU. Nothing is built; section 4 waits for an answer.

**In short:** the party went where it was told on about half of the tellings. On the page where it arrives, the told thing is missing in **18 of 33** cases. It is never contradicted. **Storing it does not help:** 7 of 14 stored things were missing, and 11 of
19 of the rest. Both writers had the stored ones in front of them. So the cure is not where the words are kept. The arrival page has to be told: this was said of this place, show a sign of it.

**No parked record says that this was tried and failed.** Three are near:

- **#426** (`local-names.md`): a sentence that makes the told place, only for places the story does not have. It did not lower this count.
- **#499** (`finds-kept.md`, branch `claude/finds-499`): storing more does not save a find from a failed look. This count says the same of told things. Two wordings failed there, and no more are wanted.
- **#31** (`retrieval.md`): old pages brought back for the Resolver by likeness. Deleted after two failed gates.

## 1. The count

95 stories of 12 to 25 pages (1,424 pages), on v2 or on builds that landed since people speak on the page (#379). One reader for each story found what people or writings tell of a place. Then two pairs of blind judges, each with 45 cases: one pair saw the
arrival page alone, the other up to four pages. They agreed on every verdict that counts here.

| | On the arrival page | Within four pages |
|---|---|---|
| Told | 87, in 42 stories | |
| Followed, says the finder; got there, by the four-page judges | 45; 40 | |
| Of those, one would notice it or miss it | 33, in 20 stories | 35 |
| There, or a clear sign of it | 15 | 26 |
| **Silent** | **10** | 6 |
| **Looked for and not found** | **8** | 3 |
| Contradicted | 0 | 0 |

The later pages make up for half of it, when the party stays and asks on. The ticket's own case is one: nothing on the landing, then a scratch on the wall when Pip looks for marks. In about a third of the cases the spot is right beside the heroes (the canal at the steps).

## 2. What the writers had before them

Both writers read every line of lore and every fact on every page (the storyteller's without what is hidden), in a list of its own and not with the place. The person's words are read whole on the next page and are then gone. I sorted the cases before I saw a verdict:

| The told thing is | There | Silent | Not found | Missing |
|---|---|---|---|---|
| stored: lore, a fact or a thing | 7 | 2 | 5 | 7 of 14 |
| only hinted at in the page's one-line summary | 3 | 5 | 0 | 5 of 8 |
| nowhere, once the page is no longer the last one | 5 | 3 | 3 | 6 of 11 |

About half of what is told is stored (21 of 45), and only once in the place's own description: the black-sailed barge. That one was missing too.

**Two causes, about equal:**

1. **Nobody tells the page that this is the moment (8 of 18, no failed look).** The words are gone, or are one line among many.
2. **A look fails (10 of 18).** By #382's rule the writers are then told FOUND NOTHING and to hint at nothing. So what a person had told is searched for and is not there: the purse, the barge, the men at the market. The ticket's case is here too: Kaelen was in the
   lore, and both looks on the stair failed. A failed look is not the whole story: 6 of the 16 arrivals with one still show the thing, against 9 of 17 without.

## 3. Your guess, and mine before this

- **"Write it with the place":** the stored ones show no gain to build on, and the one that did stand with the place was missing. A told spot is often no place in the state (the first landing, a refuse pile).
- **My first idea, a list of what people said, for both writers on every page:** no gain to expect either. It is one more list, and it cleanly reaches 4 of the 18.

## 4. The smallest cure that fits the cause (proposed)

**On the arrival page, and only there, code tells both writers what was said of it.** v2 does this already for the place of a side job (`JobVisit.inSight`, #334): "which the party has seen already and still sees". It was one of the changes with which that run passed.

1. **Which line?** When the player sets out or searches, one closed question picks from what the story already holds: people's own lines (code has them in the beats), lore and facts, at most 12, without the last page's. "Which of these is about where they go
   or what they look for?" A line or NONE, in two orders; if they differ, none. No question when there is no such line.
2. **The note,** at the end of both requests: *Told before, by Osric: "...". This page shows one sign of it, or says plainly that it is not so.* On a failed look: *They cannot tell what it means or get at it yet, but it is there.*

Nothing new is stored, no op changes, and pages without a pick stay as they are. A line that names something hidden is never offered. **Reach:** 15 of the 18 missing ones stand in a person's own line, the lore or the facts.

**It touches a rule of Ryan's:** "a failed search gives no clue" (#382). I read a told thing as no new clue: the players have it already. If that is wrong, the second half of the note goes, and the cure reaches 6 of the 18.

### Marks

**Step 1, the question alone.** The 40 followed cases and 40 ordinary pages with old lines, so only for tuning, one wording. Then 24 new spots and 24 ordinary pages, once.

| # | Mark | Needed |
|---|---|---|
| Q1 | picks the right line | 17 of 24 |
| Q2 | picks a line on an ordinary page | at most 2 of 24 |

**Step 2, the page.** The 24 spots, one page each, played twice on each build, 96 pages; a fresh author writes the lines that go there. And the 24 ordinary pages, once on each build. Two blind readers, the arrival brief of this count.

| # | Mark, both readers, of 48 plays | Needed |
|---|---|---|
| T1 | the told thing is missing | at most half of today's. If today has fewer than 12, the test says nothing and nothing lands |
| T2 | contradicts what was told, without saying why | at most 1 |
| T3 | gives a clue that nobody had told, on a failed look | no more than today |
| T4 | tells a secret | at most 1, and no more than today |
| T5 | says the person's words again, five in a row | at most 3 more than today |
| T6 | prefers today's page, of the pairs | at most 24 of 48 |

Q1, Q2, T1, T3 or T4 fails: it does not land, and there is no second wording. T2, T5 or T6: the coordinator decides.

**GPU:** step 1 about 5 minutes; step 2 144 pages of about 12 s, 29 minutes one after another, **about 18 in eval mode**. Then the cassettes, if their requests change. **My guess that all marks hold: 1 in 3.** Q2 and T3 are the weakest.

## 5. What this count cannot say

- It is small, and cases from one story hang together: four of the 33 come from the ticket's own story.
- One finder for each story, so tellings may have been missed. I alone sorted what was stored.
- At the customs house in one story (five cases) the two pairs of judges disagree on whether the party got there at all. Those are left out. With them it is 20 missing of 37.
- The line between "silent" and "not found" is thin; the judges say so themselves. The sum of the two is firm.
- The player's lines were written beforehand or by the bot. Ryan follows such words up more often, and #469 will send the heroes after them.

Scripts, briefs and the judges' sheets: `spikes/told-places-498/`. The found lines quote saved stories, so they stay in `.run/told498/` of the worktree.
