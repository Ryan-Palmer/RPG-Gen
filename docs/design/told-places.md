# What a person tells about a place is not there when the party comes (#498)

25 December 2026. Counted on saved stories, no GPU. Nothing is built; section 4 waits for an answer.

**In short:** the party went where it was told on about half of the tellings. The told thing was then missing without a word on 6 of 35 (about 1 in 6), and searched for and not found on 3 more. It was never contradicted. Things that the story had stored
were never silently dropped (0 of 17), even though they were not tied to the place. What went missing had not been stored. **So the cure is to keep the words, not to move them to the place.**

**No parked record says that a cure for this was tried and failed.** Two are near: #426's sentence reaches only places the story does not have yet, and did not lower this count (`local-names.md` sections 9 to 11). #499 found that storing more does not
help when a look at the thing fails (`finds-kept.md`, branch `claude/finds-499`). That is the other fault in section 2.

## 1. The count

95 stories of 12 to 25 turns (1,424 pages), on v2 or on builds that landed since people speak on the page (#379). One reader for each story found what people or writings tell of a place. Two blind judges read up to four pages from the arrival on, and
agreed on all but one of 45 cases.

| | Cases |
|---|---|
| Told | 87, in about 40 of the 95 stories |
| Followed, says the finder; the judges agree that they got there | 45; 40 |
| Of those, somebody who comes there would notice it or miss it | 35 (36 for one judge) |
| **There, or a clear sign of it** | **26** |
| **Silent** | **6** (7 for one judge) |
| Looked for and not found | 3 |
| Contradicted | 0 |

In 11 of the 35 the spot is right beside the heroes (the canal at the steps). For a place elsewhere it is 24 cases: 18 there, 4 silent, 2 not found.

- **The judges were kind.** The ticket's own case counts as there: a page after the landing, a scratch on the wall. #481's readers called it forgotten. In about half of the 24 the sign is on the arrival page itself, by the judges' page numbers.
- **All six silent ones are warnings or half-seen things:** a shadow that took a boot, debt collectors at the docks, something in the water that reaches, a light under the foam, a cave that kills, frightening men at the market.

## 2. The cause

Both writers read every line of lore and every fact on every page (the storyteller's without what is hidden). So whatever is stored is in front of them on arrival, but in a list of its own and not with the place. Only 1 of the 45 stood in the place's
own description. I sorted the cases before I saw a verdict:

| The told thing is | There | Not found | Silent |
|---|---|---|---|
| stored: lore, a fact or a thing | 15 | 2 | **0** |
| only hinted at in the page's one-line summary | 5 | 0 | 2 |
| nowhere, once the page is no longer the last one | 6 | 1 | 4 |

1. **It was never stored.** The Resolver may store what is told and does so on about half (21 of 45). After one more page the person's words are gone. This is the ticket's title, and all 6 silent cases.
2. **The dice took it away.** On all 3 "not found" the party searched for that very thing and the roll failed, so by #382's rule the page finds nothing. The purse, the barge and the scrap of parchment were then not there. The ticket's own case is of this kind
   too: Kaelen was in the lore, and both looks on the stair failed. This is #499's fault, where wording failed twice and no more tries are wanted. **I would leave it there,** and add these cases to it.

## 3. Why not write it with the place

- Stored loose, it was never silently dropped. There is nothing left for the move to gain that these cases show.
- The told spot is often no place in the state (the first landing, a refuse pile, the dark below). Making such places is what #426 failed at.
- Someone would have to decide which words tell of which place: a new model question on every page of talk, or a change to the Resolver's request.

## 4. The smallest cure (proposed)

**Both writers get what people have told the party, in their own words.** Code already has each person's line (it stands in the page's beat). A short list, after the lore: `Tibb, page 3: "..."`. The latest 12, without the last page's, which both read whole. For
the storyteller a line that names something hidden is left out, by the rule that lore has. No model call, no new field in the log, no question, nothing for the Resolver to decide.

- **Reach:** 4 of the 6 silent cases are in such a line, and 48 of the 87 tellings. What a page only retells ("he muttered of collectors") is not.
- **Size:** 21 words a line. The talk stories have 5 to 11 lines, so at most about 450 tokens; 56 of the 95 stories have none, and their requests do not change.
- **The danger** is a page that says the old lines again: "the same images" is already the worst fault readers mark (#481).

**The test.** 24 spots from saved stories: a person's line tells something of a place, it was not stored, the party has not been there, and at least one page has passed. A fresh author writes the line that goes there, from the pages alone. Two pages each, played
twice on each build. Two blind readers, this count's brief.

| # | Mark, both readers, of 48 plays | Needed |
|---|---|---|
| T1 | silent about the told thing, where one would notice it | at most half of today's. If today has fewer than 10, the test says nothing and nothing lands |
| T2 | contradicts it | no more than today, plus 1 |
| T3 | a page that says an old line again, nearly word for word | at most 2 more than today |
| T4 | tells a secret | at most 1, and no more than today |
| T5 | 24 ordinary pages of talk, in pairs: prefers today's page | at most 14 of 24 |

T1 or T4 fails: it does not land, and there is no second wording. T2, T3 or T5: the coordinator decides.

**GPU:** 192 pages and 48 ordinary ones at about 12 s: 48 minutes with one build at a time, **about 30 in eval mode** with both side by side. Then the cassettes, if their requests change. **My guess that all marks hold: 2 in 5.**

## 5. What this count cannot say

- The numbers are small, and cases from one story hang together: the 35 come from about 20 stories, 4 of them from the ticket's own.
- One finder for each story, so tellings may have been missed. I sorted what was stored alone; that table is a strong hint and no proof.
- The player's lines were written beforehand or by the bot. Ryan follows such words up more often, and #469 will send the heroes after them, so a player meets this more than our stories do.

Scripts, briefs and the judges' sheets: `spikes/told-places-498/`. The found lines quote saved stories, so they stay in `.run/told498/` of the worktree.
