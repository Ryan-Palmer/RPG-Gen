# The hero spoken to does something nobody asked for (#513)

**Counted again on 27 December, on newer runs and with the pages read too: `talk-acts.md`.**

25 Dec. A count of saved play and a rule tried on it. No GPU, nothing built. **My advice: do not build it; Backlog.**

## 1. How it was counted

`spikes/listener-acts-513/gather.fsx` took every act, outside a fight, of a hero whom the player's words name but who opens no clause of their own: 1,044 acts on 1,005 of 55,898 saved pages (378 lines). Two blind readers
(`questions.md`; the same model, so less proof than two people) read 427 of the 570 different acts, at most two of a kind for a line and hero. They agree on 408 whether the words give the act. Below, both had to say "no".

## 2. What it is in saved play

About 297 pages (144 lines, by a rough search) have one hero speak to another.

| | Asked for by nobody, more than listening |
|---|---|
| The hero is **only spoken to** | **6 pages, 6 lines** |
| The hero is helped, shown something or talked about | 33 pages, 27 lines (and 28 pages of one line, where Bram holds the rope that Mira lowers for him) |

- **Does the page show it?** Yes on 5 of the 6. On the sixth the hero could not act.
- **Does it cost a roll?** Five are checks. Four were rolled and won, one was refused, none failed.
- **Does it change the state?** Four times for the better: bootprints found, a noise heard in the cave, a ledge seen to be slick, a hero back on their feet. Nobody lost, spent or hurt anything.
- **Two of the six are answers.** Asked "the cave or the ledge?", Bram looks at both. Two more are a hero in the tide or under a rockfall, whom the friend's cry only names.

**In lines written for it the rate is higher:** 18 of the 150 talk plans of #487 (8 of 50 lines), all 18 a check. Those lines are only talk, by one author; there are no pages to say what came of them.
Real play by a person may lie between the two. I have not read Ryan's stories.

**The other row can hurt.** 11 of its 33 pages have a failed roll, and some lose what the friend tried: Mira pulls Bram from the mud, and Bram rolls against sinking as well. Most of these lines are the player-bot's.

## 3. A rule in code

`rule.fsx`: a *rolled* act of a hero whom the words only **tell** something becomes listening, with no roll. Told means "tells Bram that ...", or speech put to him by name that holds no question, no "you" and opens as a
statement does. A question, a request ("tells Bram to", "signals for", "Bram, scan the pines!"), group words, or any doubt leaves the act alone.

| Rolled acts | It would take away |
|---|---|
| Saved, given by the words | 0 of 254 |
| Saved, unasked, hero only spoken to | 2 (one of them only listening, with a roll) |
| #487's lines, unasked | 8 of 18 |
| #487's lines of real acts | 5 of 165, on 2 lines: Bram keeps watch while Mira climbs (unasked too), and **Ysolde senses Fenn's lie to her (3), which is a fair roll** |

The rule was written with these lines in view, so these figures flatter it. It is also a list of words for telling and for how a statement opens, about 40 lines, which we try not to have.

## 4. Advice

- **Not this rule.** In 55,898 pages it would have changed two. What it takes away is mostly a won check that finds something, and it can take a fair roll.
- **Not a closed question either.** #487's was one: it left 6 of 15.
- **Look again** if Ryan meets it in play, or if #509 finds one cure for acts that nobody wrote: the row of helped heroes belongs with that.
- If you want it built all the same: marks first, 60 new lines by a fresh author (half of them requests and questions), about 10 GPU minutes in eval mode for the plans.
