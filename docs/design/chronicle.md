# The chronicle: added to, never written again (#29, #269, #292, #395)

Every eight pages the chronicler reads the new pages and writes them twice: an account (two to four sentences) and one
sentence for when they are old. Code puts the whole story together (`TablePrompts.wholeStory`): the newest two accounts in
full, every older one as its one sentence. No old text is written again: when it was, the model joined events, turned them
round and kept its own mistakes (`docs/design/long-story-reading.md`; the choice: `docs/design/facts-that-end.md` section 2).

- An entry from before #395 has no one-sentence form. Its whole story, as written then, stands for every page up to it.
- Nothing is cut (#152): the chronicler has 800 tokens and is asked once (#292).
- An answer that cannot be read is replaced by code with the page summaries (#269).
- A death is told by code under the chronicle (#290).

A one-sentence form that is false stays for good: nothing reads it again.

## Measured, first version: failed (24 Dec)

The study's 27 stories, written again by this chronicler (build 3fa17273), against the entries they hold. Marks: `facts-that-end.md`
section 2. Quiz runs `20261224-011453-395-quiz-head` and `20261224-011709-395-quiz-new`.

| | Today | New | Mark | |
|---|---|---|---|---|
| Quiz from page 8 | 423/507 (83.4%) | 392/507 (77.3%) | at most 5 points under | **failed** (6.1) |
| Characters shown, pages 40 to 60 | 1,277 | 1,336 (1.05) | at most 1.25 times | passed |
| Answers code had to write | not counted | 0 of 143 | no more than today | passed |
| False sentences | | | at most half | not counted |

- The one-sentence forms leave out place names ("an innkeeper" for The Salty Gull). Two questions about places, each asked
  at seven checkpoints, are 13 of the lost answers; "has the party been to X" lost 17 and won none where the answer is yes.
- In 14 of the 27 stories the saved chronicle has a gap of more than nine pages, so the quiz read page summaries there
  instead. The loss is 7.1 points in those (365 questions) and 3.6 in the others (142). This does not change the result.
- QuestDone is one quest asked eleven times, by its title alone: 1/11 on both sides.

## The second version (written before it ran)

- Code reads the log for the places the party reached and the people it met on an entry's pages, and adds the names the entry
  leaves out ("Places reached: The Salty Gull."). A person counts only once a page has given the name. The model's own text is
  stored as it was written; code adds the names when it puts the whole story together. The prompt asks for them too.
- It is adjusted on the study's 27 stories, which are seen now, and judged once on the 22 stories in
  `spikes/chronicle-395/fresh.txt`: every saved story of 45 pages or more that shares no pages with the study's or with another
  in the list. All are eval stories. The marks are those of `facts-that-end.md` section 2, against the entries the stories hold.
- Two blind readers count false sentences in both versions, only if the quiz mark passes. One-sentence forms are reported apart
  from full accounts. A pass on the quiz without that count is not a pass: the quiz asks about names, which code now supplies.
- Reported beside the marks: the quiz without QuestDone, and stories whose saved entries have a gap of more than nine pages.

On the 27 seen stories (`20261224-032219-395b-seen-quiz-new`, build 5c6b1c99): quiz from page 8 432/507 (85.2%), today 83.4%;
1.14 times the characters on pages 40 to 60; code wrote 0 of 143 entries and added names to the whole story on 100. Nothing was
changed after this run.

On the 22 fresh stories, once (`20261224-395c-fresh-{head,new}`, quizzes `20261224-070133-395c-fresh-quiz-head` and
`20261224-070340-395c-fresh-quiz-new`, same code):

| | Today | New | Mark | |
|---|---|---|---|---|
| Quiz from page 8 | 381/434 (87.8%) | 423/434 (97.5%) | at most 5 points under | passed |
| Characters shown, pages 40 to 60 | 1,140.1 | 1,429.8 (1.254) | at most 1.25 times | **failed**, by 5 characters |
| Answers code had to write | not counted | 0 of 132 | no more than today | passed |

- Without QuestDone: 355/406 today, 397/406 new. QuestDone is four quests asked 28 times: 26 on both sides.
- Saved entries with a gap of more than nine pages (12 stories): 172/215 today, 210/215 new. The other ten: 209/219, 213/219.
  Most of the gain is that the saved stories miss entries. They were all played before #269 (22 Dec), which made sure
  an entry is always written, so play has that part already.

The count of false sentences, settled before anyone read: `spikes/chronicle-395/packets.mjs` makes the packets and `brief.md` is
the brief. Each reader judges both arms of all 22 stories, under letters that change from story to story. The mark is on the number
of false sentences, not their share, and must hold for each of the two readers alone. Sentences marked unsure do not count and are
reported. Shares by form (one-sentence form, full account, names added by code) are reported beside it.

### The readers' count: the second version fails

Counted by `count.mjs` from `readers/` (key opened after all six parts were in). Entries: 281 sentences today, 304 new.

| False sentences in the last entries | Today | New | Mark | |
|---|---|---|---|---|
| Reader A | 2 (0.7%) | 10 (3.3%) | at most half of today's | **failed** |
| Reader B | 4 (1.4%) | 11 (3.6%) | at most half of today's | **failed** |
| Unsure, A and B | 17, 17 | 19, 19 | reported | |

- By form (A, B): one-sentence forms 7 and 9 of 176, full accounts 3 and 2 of 93, names added by code 0 and 0 of 35. All of today's
  are in its one form, the whole story told again.
- Both readers marked the same nine new sentences false, and the same two of today's.
- The usual fault of a one-sentence form is that eight pages are put in one place: "At the Echoing Stair, ..." for what happened on
  the Rune Landing (F03, F06, F10, F14). The prompt's order to name the places asks for exactly that. Others put events in the
  wrong order (F04, F17).
- What this set does not show: the study found 16 false sentences in its 27 stories, and today's entries here have 2 to 4 in 22. The
  numbers come from different readers and briefs, so they are not a rate that fell. But retelling is not shown to be the main cause.
- Today's entries reach a later page in some stories and an earlier one in others; each was judged to its own page.

Decision: not built into play. Two versions have failed, and the second is worse on the very thing it was for. The quiz passed because
code supplied the names and because the new run missed no entry; it cannot see a false sentence.
