# What code knows, code says at the table (31 December)

From a third evening by hand, find 8. `/ask` called a job open that was done and paid, named only the people here for "who have we met", and left out spell slots and a skill.

## 1. Why the DM was wrong

The DM had it in front of them. On that page the prompt said "completed (success)" for the job, and a few lines lower repeated an earlier answer of their own: "you have the quest ... for 5 gold". More text in the prompt was tried for the sheets and taken out (`dm-knows.md` section 3). So code answers, and the prompt does not change.

The three questions of that evening each asked three things at once. Code answered whole questions only, so it answered none of them.

## 2. What code does now (`Core/AskKnown.fs`)

- A question is read in parts, cut at "?", ";" and before the next question word.
- Code answers a part when it knows every word of it. Any doubt is the DM's.

| Asked about | Said | From |
|---|---|---|
| jobs, quests, their pay | open, done, failed or offered; the pay of an open job; what was paid and is still owed for that job, never another debt of theirs | quests, `JobOffer.heard`, promises |
| who we have met, where somebody is | here, last seen elsewhere (with the place), dead | the page's own list of people, so nobody unknown is named |
| a hero's skills, "good at healing" | the bonus, and trained or not; for healing also the healing spells they have ready | the sheet |
| hit points, slots, spells, powers | as before (`Ask.answer`), now also as one part of a question | the sheet |

- The DM is asked the parts that are left, in the player's words. Only that is stored as the aside: what code says goes stale, and the DM would read it again later.
- Who asked for a job, or paid for it, is named only when the page's list has them or they are of the party. The same holds for the jobs in the DM's prompt.
- What an earlier answer described is no longer repeated to the DM beside that answer: the event holds everything ever written of the person.
- When a part that is left leans on an answered one ("and is she kind?"), a lone hero's name is put in. Otherwise, or when the part has lost its noun ("and how many does the wolf have?"), the question goes to the DM whole.
- After a reload the page shows only the DM's part of a mixed answer, as it never kept code's answers.

A question typed without `/ask` (branch `claude/ask-in-line`) comes through the same route. A call before it ("Hey DM, wait, ...") is no part of the question.

## 3. Numbers

- The DM's prompt grows by nothing. Its rules are as they were; it loses the line of an earlier description, and the name of an asker nobody has named. No frozen story has a told job or an earlier answer, so the frozen prompts are the same. No cassette holds a call to the DM, so none changes.
- Of the 88 frozen questions to the DM (`ask`, `ask-secrets`, `ask-sheets`) code takes none, so every one is asked as before.
- The 128 questions in the older tests get the same answer as before, or none, to the letter.
- On a story of 61 pages code takes about 0.1 s for a question.
- 33 fresh questions on the evening's story: no wrong answer read. About half still go to the DM, among them "any work left for us to do?" and "are we still owed anything by ...?".

## 4. Left as it is

- **A pay talked up in words is not in the log.** The asker said six and the party shook on it; the log held five, and five was paid. Code says five, the pay that the job holds; the quest's notes also hold a line with the six. So the player still hears five after a page that said six. The fault is in the bargain, not in the answer (`jobs-in-play.md` section 4e, play-test point 3).
- Coin that the asker gave ahead of the end is not in the sum of what they paid.
- **Who holds a thing.** The page said that the asker had the letters and the log did not. Left to the DM.
- A question about jobs in words that code does not know goes to the DM, who may still repeat an old answer.
