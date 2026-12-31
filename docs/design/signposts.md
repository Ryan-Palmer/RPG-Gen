# Signposts that fit the mouth and the moment (evening 5, find 13)

31 December 2026. A count on saved stories (`spikes/signposts-13/count.fsx`, no model) and a proposal. **Nothing is built.**

When a won look or question tells the way to an event (`way-to-event.md`), code writes the sentence. If a person was pressed and won over, that person says it: "I heard a commotion back at the Splitting Sheds," from a man who stands three days on foot away.

## The count

851 saved stories since 28 December, and the 11 stories played by hand on 31 December.

| | Saved runs | By hand |
|---|---|---|
| Different signposts | 702 | 19 |
| Said by a person, about a place of the same land | 43 | 4 |
| Of these: under an hour away on foot | 34 | 1 |
| an hour or more away, and never there | 9 | 3 |
| no way there that the party knows | 1 (among the 9) | 0 |
| the speaker has stood at that place, by the log | 2 | 0 |
| The player's line asks something (all that a person says: 47 and 4) | 41 | 3 |
| Asked, and under an hour away or been there | 29 of 43 | 0 of 4 |

- **It is rare in runs and worse in play.** The runs mostly stay within ten minutes of the start. A player who travels meets it: 3 of 4 by hand. Four is a small number.
- **The moment is wrong less often than the place.** Seven lines ask nothing by a rough word list. Some of them still want the person to speak ("tries to comfort Oryn and get him to speak"). The clear miss is page 96: people in no state to talk are shouted at, and they tell the way.
- **One mould:** three sentences, and three more for a place the party has been to. 55 of the 145 stories with two or more signposts use one sentence twice (what is seen counted too).

## Proposal: three rules in `WayClue`, no model and no prompt

1. **The mouth.** A person tells of a sound or lights only when the place is under an hour away on foot, or the log has had them there. Farther off, the sentence is hearsay, which is true at any distance: "There has been talk of Upturned Street," or "People who come through here speak of the Splitting Sheds." It says no more than today: not that anything waits there.
2. **The moment.** A person says it only on a page where they were asked something. Else nothing is told and nothing is used up: the next won look or question may tell it. Whether a line asks is the open part: a word list misses "get him to speak". `Truths.pressed` already finds whom the words press; its act's own kind (a question, or a push to do something) would be the better source. To be looked at first.
3. **The mould.** A sentence that this story has used is not used again while another is left (the log has them all). Two more of each kind.

What is seen ("Fresh tracks led back toward ...") has the same fault for a far place, and 655 of 702 are of that kind. How far those places are was not counted here.

**Marks, before any build:** on the same saved stories, no person tells of a sound or lights an hour or more away from a place where they never were (9 and 3 today); no signpost is lost by rule 1 or 3; rule 2 holds back at most 1 in 5. Then two fresh readers over 20 pages, old and new mixed: does this person know this, and is this the moment to say it?
