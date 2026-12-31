# When is the target question needed? A count, nothing built

31 December. The target question ("is this check made against one of these things, ways or people?", `sticky-dcs.md`) costs 0.28 s a page before the first
words. `fewer-rules.md` said that it changes something in 3 of 100 calls. That was too narrow: it left out the ties to people, and the first tie, which stores the difficulty.

Counted on 12,749 pages of whole stories since 24 December, each story once: 14,144 checks that were asked about.

## 1. What the answer does

| The answer | Checks | What it does on this page | What it does later |
|---|---|---|---|
| Nothing | 69% | nothing | nothing |
| A person | 15% | code reads it for talk, tricks and the body: whom a won roll sways, who is tied up, which foe is answered. Not for a check of the mind | nothing |
| A thing, a way, the place | 16% | the stored difficulty holds, if there is one: **303 checks, 2%** | the first one stores its difficulty |

A check **of the mind** is one that acts on nobody: Perception, Insight, Investigation, Arcana, History, Nature, Religion, Medicine, Survival, and plain Intelligence, Wisdom and
Constitution. Core has this list already (`Dangers.isAct`). It is closed: it reads the skill, not the player's words.

## 2. Three rules that need no words

| Rule | Calls gone | Before the first words | What is lost |
|---|---|---|---|
| **A. Ask later.** The first check of its kind at a place is not asked about, when it is of the mind or nobody else is there. When a second one comes there and is tied to a thing, code asks about the first one too | 5,109, less 378 asked afterwards: **33%** | about 0.09 s | 2 of the 303: two heroes tried the same thing on one page. Code could ask when two checks of a kind stand on one page |
| **B. Ask behind the page.** Whenever no difficulty of this kind is stored here, and the check is of the mind or nobody else is there | none: it is asked after the page | **67% of the calls**, about 0.19 s | nothing, but the next turn must wait for it, and a new way into the log is needed for its answer |
| **C. No name, no question.** Nothing here shares a word with the line | 2,316: 16% | about 0.05 s | 16 of the 303, 41 ties to people and 147 that would store. **Not sure.** `sticky-dcs.md` found the same of reading things from words |

Seconds: the share of the calls times 0.28 s. They are not measured.

**Not sure either:** a check of talk with one other person there is against that person in 630 of 930. In 291 the answer was "none", so code may not just fill it in.

## 3. What I advise: A

- It loses almost nothing, and it is the only one that takes calls away.
- No new state: the earlier check stands on its page, with its hero, its words and its difficulty.
- About 40 lines more in Core and `SideQuestions`. So it is **more** code, for 0.09 s a page. That is the price, and the reason to ask first.

What must be right:

1. The first check's own answer is asked with the things as they are now. If the thing has changed since, its difficulty would have been forgotten, so nothing is asked.
2. A road reads the stored difficulty of a way (`Road`), and the difficulty chosen for the story is added to a tied check at the roll, not before it. Both must come out the same for a check that is not asked about.
3. The DM screen shows whom or what a check was against. For a first check it would show nothing.

**Marks, before it is built:** on the replay of these stories, with the saved answers, at least 300 of the 303 stored difficulties still hold; no tie to a person that code reads is
gone; at least 30% fewer calls. The prompts stay the same, but `compass` and `skirmish` ask fewer questions: their replay shows whether they must be recorded again.
