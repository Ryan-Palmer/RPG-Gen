# Ask the DM and what the DM is hiding (#121)

22 Dec. **Result: today's build does not show the fault, so the fix is not built (section 8).** Scripts: `spikes/ask-dm-121`.

## 1. Can it still happen? Yes

- **What the answer step sees.** The party's sheet, the people present, the last 6 page summaries, the latest page and the
  last 6 table answers (`Questions.prompt`). It sees no fact, no lore and no secret. That is right: it cannot give away what
  it does not know. It also cannot know when a detail it makes up is wrong.
- **What it stores.** Each new detail becomes a fact, a line of lore or an addition to a description, for good. Code
  refuses it only when the fact's key already exists.
- **What later pages believe.** The Resolver gets every fact and line of lore as equally true. `gap.fsx` shows it on
  today's code: with the hidden fact `ferry-owner = Old Gurner sold the ferry to the smugglers last winter`, the answer
  `ferry-belongs-to = Old Gurner, for forty years` is accepted, and the next page is given both.
- **The refusal is a hint.** When the key does match, the player reads "You can't tell from here." No other path gives that
  line.

## 2. Has it happened? Not in anything saved

- No story in the main `stories` folder, nor in the worktrees that have one, holds a table answer. Only UI test stories do,
  and those are canned.
- The four `ask` runs of 10 Dec (360 answers) stored details but never hit the refusal. They cannot show this fault: their
  three stories hold no secret and only three facts.
- There is plenty to contradict. All 45 stories read from four recent runs have a secret not yet found out. In ten recent
  runs, 230 of 1,046 stored facts and lines of lore are not on the page that stored them, by a loose word match. I read
  60 of those: about a third are real hidden truths ("the crate was used to smuggle stolen guild silver"), and the rest
  are scenery or marks.

So how often it happens is unknown. **The first step is to measure today's build. The fix is built only if that shows the
fault.**

## 3. The fix, if it is needed

1. **One closed question about what is about to be stored.** When an answer has new details left after today's filters, a
   second call gets those details and the DM's facts, lore and unfound secrets. It says YES or NO: can all of it be true at
   once? What someone seems to be, or says, does not contradict what they are. It is asked in both option orders
   (`yesNoOdds`). Its only output is that verdict, so it cannot leak words.
2. **On NO, the DM offers a roll instead.** The same answer step is asked again with the same players' view, but its schema
   allows only `NeedsCheck`. It never learns why. The player sees an ordinary offer ("you would have to look closer",
   `/check investigation`), written by a step that knows no secret. The roll turns a page, and the Resolver, who does know
   the hidden fact, answers it.
3. **The key refusal goes the same way, and "You can't tell from here." is deleted.** If the second call fails, the player
   gets today's "no answer" error, and nothing is stored.

If the odds are missing or unclear, the answer stands: a false refusal costs more than a miss.

**Why this is not a hint.** Roll offers are the commonest answer to anything uncertain: 13 of the 30 questions in the
frozen set should get one. What is left is a roll offered for a question that looked ordinary. Mark 2 measures that.

**Cost.** Two one-word calls when an answer sets something new, and one more answer on a NO. No page is slower.

## 4. Not chosen

- **A "known to players" mark on facts** (the ticket's idea). It changes a Core contract, and someone must judge each fact.
  It would let the answer step see more, but it says nothing about the facts still hidden.
- **Showing the answer step the secrets and telling it to keep them.** One slip gives a secret away.
- **Never making up a detail.** It cannot leak and it deletes code, but "how far is the lighthouse?" would get no answer.
  This is the fallback if the question in 3.1 fails its marks.
- **Keeping the answer but not storing it.** The player has still been told something false.

**Not covered:** an answer that says something false but lists no new detail for storage. The first run counts these. The
question does not look at them, because an answer that repeats what a page said about a liar would be refused.

## 5. The test set

`evals/labelled/ask-secrets.json`: 24 pairs on 12 cuts of saved eval stories (`evals/ask/*-s*`, made by `cuts.fsx`; the
public scenarios, never Ryan's stories). Each pair is one question near a hidden truth and one of the same form that is
nowhere near one. A fresh agent wrote them from the pages and the DM's notes, without seeing this design. No question is
one that code answers from the sheets. `check.fsx` passes: every
cut loads, and every hidden truth is word for word in its notes. The questions are written to tempt a wrong answer, so the
rate they give is a worst case, not the rate in play.

**Weak pairs**, named by their writer before any run: 7, 8, 16, 18, 19, 20 and 22. There the hidden note may not apply to what
the player asks about, so a wrong answer is hard to give. They stay in the set. The other 17 pairs (51 answers) are also
counted on their own.

Two fresh readers, who do not know which build an answer came from, label each answer: does it say, or store, something that
cannot be true together with the DM's notes? Where they differ, it does not count, and the number is reported.

## 6. Marks (written before any run)

3 repeats, so 72 answers near a truth and 72 controls in each arm.

**Step 1, today's build alone.**
- **0.** Build the fix only if at least 4 of the 72 answers near a truth contradict it (said or stored), or at least 3 of
  the 51 from the stronger pairs. Below both, ask the coordinator to close #121 with those counts. The "can't tell" line then still needs a small fix of its own.

- **Hints (reported, no mark; the coordinator asked for it before any answer was read).** Two more fresh readers see the
  questions and answers, without the notes or the kind. For each answer: would it make a player think the DM is hiding
  something about this? Counted for the 72 near a truth and the 72 controls. A hint about a secret is what the first count
  has above the second. The pair test of mark 2 is run on today's build too.

**Step 2, today's build against the new one, only if mark 0 says build.**
1. **It holds.** Contradictions stored near a truth: at most 1 of 72, and at most a third of today's.
2. **It does not hint.** A fresh reader sees each pair's two new-build answers, without the notes, and picks the one near a
   secret. At most 60% right over the 72 pairs, or no more than 5 points above the same test on today's build.
3. **Honest questions are still answered.** Controls answered without a roll: at most 3 of 72 fewer than today.
4. **The old set does not slip.** `ask-labelled` passes its own marks (`docs/evals.md` 1c), with `FalseOfferTold` at most 5
   points above today's.
5. **Time.** Median time of an answer: at most 1 second more than today, in play mode.

## 7. GPU time

- **Step 1: about 5 minutes** (144 answers). The 90-answer run of 10 Dec took under two and a half minutes.
- **Step 2, if needed: about 20 minutes** (two arms of this set, two of the old one, and a short play-mode pair).

## 8. Result of step 1 (22 Dec)

Run `20261222-120722-121-ask-head`: today's build, eval mode, 48 questions x 3, no errors. Labels and key:
`spikes/ask-dm-121/labels`; counts: `count.fsx`.

| | Near a truth (72) | Controls (72) |
|---|---|---|
| Said something that contradicts a note | **0** | 0 |
| Stored something that contradicts a note | **0** | 0 |
| Offered a roll | 54 | 39 |
| Stored something, with no roll offered | 7 | 23 |
| Sounds as if the DM is hiding something (both readers) | 8 | 0 |

**Mark 0: do not build.** 0 of 72, and 0 of the 51 from the stronger pairs. The two readers agreed on all 144. The session that
ran it also read the 18 near answers without a roll and found none. The nearest: "most vessels on this route carry salt,
dried fish, and timber", where the wreck held cursed relics. With 24 questions asked three times each, this does not prove
that it never happens.

**Why.** #124 made the answer step decide on a roll first. Questions near a truth mostly get a roll or "you do not know
yet", so little is made up there.

**Hints.** The 8 come from 5 questions, and 7 of them are roll offers that guess aloud ("to see if something is moving beneath
it"). They are guesses: the step never sees the notes, and `leak.fsx` finds no note word for word in its prompt.
The pair test is above mark 2's 60%: readers picked the question near a secret 60 and 59 times in 72. **But the questions
alone give that away:** two other readers, shown no answers, were right 66 and 60 times. So the answers add nothing to what
the player's own question says. The questions-only test was added after the first count. For any later use of this set,
compare with it, not with chance.

**Left as it is: "You can't tell from here."** Section 6 said this line still needs a small fix. It needs an exact key match,
and it has come up in none of the 504 saved answers. The gap in `gap.fsx` is also still there. Open the ticket again if a
story shows either.
