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
