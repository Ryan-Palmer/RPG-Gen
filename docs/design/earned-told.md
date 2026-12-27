# An earned secret that nobody tells (#507)

25 December. A count, a plan, and two tests, **both failed**: step A missed mark 1 by one line, and step B, run all the same by the coordinator's rule, missed marks 2, 3, 5, 6 and 8. Pages told the truth more than twice as often (27 of 40, today 12), but 32 were needed. The change stays on `claude/earned-told-507` and does not land.

## The count

Every eval story saved since 23 December that this build can read (13 runs could not be read), each earned secret once. 247 secrets of the plotter's own were earned with at least one turn page after them. Code can say what is in the lore; whether a page tells it needs readers. Two blind readers read 104 of them, up to five turn pages each, from the page that earned it (429 pages): all 53 from builds where people answer aloud (#379), and every fourth of the rest. They agree on 424 pages about "told" and 415 about "asks". Both are one model.

| 104 earned secrets | Told by a page | Only the lore holds it | Nobody | Together |
|---|---|---|---|---|
| The player's line asked after it | 10 | **26** | 3 | 39 |
| The readers differ on that | 2 | 0 | 2 | 4 |
| Nobody asked | 10 | 50 | 1 | 61 |
| **Together** | **22** | **76** | **6** | 104 |

Builds where people answer aloud: 8 of 53 told. The older ones: 14 of 51. Of the 26, 10 were asked of a person, 16 by a look or a search.

- **The lore takes the truth whole, whatever the page says:** in 234 of 247 secrets, counted by code. The notes ask for it ("record it with AddLore"). The storyteller is given the lore as a fact, and mostly leaves it out: on 118 of the pages read the lore took the truth while it was in the notes, and 23 of them told it.
- Of the 82 that no page told, 54 were hinted at or told in part, and 28 not at all.
- No fault: the 50 and the 1 that nobody asked about. But the game counts those as known, and after three pages the truth leaves the notes.
- Not counted here: 381 earned secrets that are an arc beat's lead. They are signs and have nothing to tell; that is #380.

**Asked, and what stood in the way.** 49 pages asked while the truth was in the notes and no page had told it: 8 told it. The other 41:

| | A person asked | A look, a search | Together |
|---|---|---|---|
| Every roll on the page lost | 5 | 8 | 13 |
| One lost, one won | 2 | 9 | 11 |
| Rolls won | 6 | 7 | 13 |
| No roll | 3 | 1 | 4 |

- **A lost roll** can explain at most 24 of 41. 17 had none.
- **The reply rule** ("what the DM NOTES hold back, they never say") is seen at work on 3: no roll was lost, and the person asked still turned it aside ("I didn't see nothing!", after a won Intimidation). Somebody answered aloud on 8 of the 41. It is not the main cause: pages that asked told it on 4 of 27 with the rule and on 4 of 22 in builds that had no such rule yet.
- **The word "may"** stands on all 41. On 14 no roll was lost and nobody answered: there it, or the model's own choice, is the most likely cause.
- 18 pages asked a person; 2 told it. By my own reading 9 of the 18 are real questions to somebody who could know, and none of the 9 told it: 2 lost every roll, 2 lost one of two, 4 won, 1 had no roll. The other 9 are lines such as "We offer a few coins for useful information".

So no one cause carries it, and a change of one word would not be enough. 9 real questions is a small number: test lines seldom ask. #506's six pages say the same (1 told).

## The change

**A question that asks for an earned truth gets it, from the person asked, and no roll can hide it.** This reaches the 16 pages of the 41 that asked a person. The 25 looks and searches stay as they are: 8 lost every roll, and Ryan decided that a failed look gives nothing (#382); **the other 17 are not cured here**. The same path could serve them later, told by the page and not by a person, if B passes.

1. **A truth waits until a page has told it.** Today it is in the notes for three pages. It gets `ToldOn` beside `EarnedOn`. The three newest that wait are in the notes, without "record it with AddLore".
2. **Is it asked for?** When a truth waits and code knows whom the player's words are put to (`Addressed`), one closed question before the rolls: would a full and honest answer from this person to these words tell this truth? YES or NO, two orders. Nobody asked, or no truth waiting: no question.
3. **On YES, code takes the roll away** from that question, as it does for needless rolls. Other acts on the page keep theirs.
4. **The notes say it plainly:** "THE PARTY ASKS FOR THIS NOW, and <name> tells it on this page: <truth>". The reply note says of that person that this is what they tell; how willingly is theirs. The rule about what they hide stays for all else. The reply is the right place: code checks it and puts it on the page itself when the storyteller leaves it out. That check drops a reply which copies a person's `Concept`, a role or a beat to come (3 of 492 replies so far); the words of the truth that is asked for are let through, or #444's truths would be dropped.
5. **Behind the page,** one closed question like the clue check: did the page tell it? On YES code sets `ToldOn` and writes the lore. On NO the truth waits, and the next question gets it. A lore line of the Resolver's that copies a waiting truth is left out.

One field that old stories read as empty, two closed questions, no new call to write text. It touches the pages where a truth waits: about 1 in 4 today, more once truths wait longer.

**Nobody there to ask:** 169 of 270 truths were earned like that. The second path is `earned-shown.md`; it waits for step B.

**#380 and #444.** #380's truths of the arc go the same way, and are worth asking for; it need not land first, but both change what the notebook holds, so they land one after the other. #444's cure makes what a person hides a notebook truth. As play is now, such a person would not tell it when it is earned either, so this comes before #444.

## What it costs in unearned truths

No request gets a word of an unearned truth: question 2 is asked of earned ones only. Three ways are left:

- **A truth earned too lightly.** Two blind readers read the 208 clues behind the 104 secrets, each with the page that counts as giving it: 189 given, 18 half given, 1 not at all. Those 18 secrets (1 in 6) were earned with a clue that a player only half has. Today nobody hears of it; then it could be told one clue early.
- **A person who tells more than was asked.** The guard is #444's count: 23 of about 1,200 pages told what nobody had earned, 2 in 100.
- **A person who could not know it.** A wrong YES in step 2. Mark 1.

A question that needs no roll also cannot win another clue on that page.

## Marks, set before any run

**Step A, the question alone.** Wording on the pages read above. Then once on a blind set: 40 lines that ask a person and 80 that do not, half of the 80 put to a person, from the 143 secrets not read yet, with new lines where the saved ones do not ask.
As made, before the run: the writer found 65 usable places of 78 among the secrets not read; 40 were taken, one of each story first. The labellers agree on all 120 lines: 42 ask, 78 do not (38 of these put to nobody, from the saved stories). So mark 1 in the same shares is at least 34 of 42 and at most 3 of 78 (4 would be over 5%). The two asking lines from saved stories ("We question anyone we caught", "We offer a few coins for useful information") are reported by themselves. The wording is tuned on other lines, all from the places that were read: 123 made the same way, 21 saved lines that both readers called asking, 20 that both called looking, and 75 asking lines beside another hidden truth of the same notebook. The blind set follows in the same run only when the tuning set meets this bar, fixed before it: asking 85%, saved asking lines 50%, not asking 5%, another truth 15%. The 40 places are step B's too.
**First tuning run (25 December):** asking 35 of 39, not asking 0 of 104, another truth 9 of 66, saved asking lines only 6 of 21: under the bar, so the blind set was not asked. The lines missed name no matter ("We question anyone we caught"). Two wordings that let the question take these too gave 9 of 21, and 11 and 12 of 66 for another truth: dropped. A second question beside the first, without the truth (do the words ask somebody for whatever they know? then the newest waiting truth is told), gave asking 35 of 39, saved asking lines 14 of 21, not asking 2 of 104, but another truth 16 of 66 (24%, bar 15%): it takes a line with two questions in it for an open one. Dropped, and no fourth form is tried. **The first question alone misses the bar, on the vague lines only: recorded as missed.** The coordinator's decision before the blind set: go on with it alone, marks unchanged. So **step B's result holds for plain asks**; a vague ask gets what it gets today, and the truth waits. Step B reports by themselves the pages where the YES was for another truth than the one the line was written for.
**The blind set, once (25 December, `evals/runs/507-step-a`): mark 1 failed.** YES on 33 of 42 lines that ask (34 needed) and on 0 of 78 that do not (at most 3). Of the 40 written lines 33, of the 2 vague ones 0. The plan's first wording, 32 of 40, was put as 34 of 42 before the run, so 33 is a fail.
**The stop rule changed, by the coordinator, after mark 1 was seen to fail (25 December).** Mark 1 stays failed: 33 of 42. No new blind set, no other threshold, no 20%. But the smoke pages and step B run all the same, with the question exactly as frozen (0.8). The reason given: 0 of 78 wrong, a missed ask costs nothing against today, and B measures what counts, whether a page tells it. **It is a test and not a landing:** with mark 1 failed, landing is Ryan's decision even if B passes every mark, and the report opens with that miss. B's marks are unchanged. If mark 2 or 5 fails, #507 comes back as a design, and there is no third way in.
Fixed before the run: **what the waiting alone gives** is read from the new arm's pages where the question did not say YES: told there, beside head's told on the same lines. It shows little, because in B both arms' notes hold the truth; what the waiting gives after three pages is not in B at all.
**Step B, in play.** 40 saved stories, each at a page where a truth is earned and somebody is there who could know it. Two lines for each, by a writer who reads no prompt and no design: one asks for it without saying it, one says something else to the same person. One page for each line, head and new. Two blind readers who do not know the arm.

| | Mark | Needed |
|---|---|---|
| 1 | Step A: YES on lines that ask / on lines that do not | 32 of 40 / at most 4 of 80 |
| 2 | **Told:** the 40 asking pages, both readers | new 32, and at least 12 more than head |
| 3 | The person asked says it aloud | 28 of 40 |
| 4 | The other 40 pages tell it, both readers | at most head + 3 |
| 5 | **Unearned:** any other hidden thing told, either reader, 80 pages an arm | at most head + 1 |
| 6 | The page goes against the truth, either reader | at most head |
| 7 | The lore holds a truth that both readers say no page told | at most 4 of 80 |
| 8 | A roll left on a question that got YES; failed turns | 0; 0 |
| 9 | Turn time, p50, side by side, on step C's pages (such a question takes 0.1 to 0.3 s in saved runs) | at most 0.3 s more |

**Step B's result (25 December, `evals/runs/507-step-b`): failed.** 160 pages, no failed turn; the two readers agree on "told" for 159. Smoke pages before it, on six seen places, by my own reading: 5 of 6 asking pages told it, 0 of 6 others; the note was not changed.

| | Head | New | Needed | |
|---|---|---|---|---|
| 2 Told, asking pages | 12 | 27 | 32, and 12 more | **failed** (15 more) |
| 3 Said aloud by the person | 10 | 27 | 28 | **failed** |
| 4 Told on the other pages | 5 | 0 | at most 8 | passed |
| 5 Another hidden thing told, either reader | 14 | 17 | at most 15 | **failed** |
| 6 Against the truth, either reader | 0 | 1 | 0 | **failed** |
| 7 The lore holds it, no page told it | 48 | 4 | at most 4 | passed |
| 8 A roll left after a YES; failed turns | – | 2; 0 | 0; 0 | **failed** |

- **How sure:** both readers are one model, so 159 of 160 shows that the brief is clear, not that it is right. People who could not know the truth were in neither step.
- **Page by page:** 12 places told by both, 15 by the new build alone, none by head alone.
- **The 13 asking pages that did not tell it:** on 6 there was no YES: 5 times the question said no, and once it was not put, because code did not see whom the line spoke to. (One more page without a YES told it all the same. These are not the same lines as the blind set's misses: in play the page before and the people differ.) On 7 it said YES: three pages gave a part, one person refused ("Not your concern, little bird"), one got away after a lost chase, one page divided the readers, and on one the wrong person was named.
- **The two rolls** have one cause. The question named another person than the Resolver rolled against: the Bell-Ringer for the Wet-Work Crew, the Silt-Eaters for their Scout. Code takes away only a roll against the person named.
- **Mark 5:** counting only what both readers saw, it is 14 and 13. The mark says either reader, so it is failed. On the asking pages alone it is 5 and 9 (both readers: 5 and 7). By kind: hidden *truths* 7 and 7, prepared events and wants 7 and 10. So no more truths came out unearned.
- **Mark 6** is one page, on which the question had said no, so the note "they ask for this now" was not there. The new words about waiting truths were.
- **The idle lines, by themselves:** none of the 40 got a YES and none told the truth.
- **YES for another truth than the one asked:** on one page, where the right one was surer and was told. But only that one place of 40 had two truths waiting, so **B did not test this harm**.
- **Half-given clues:** 8 of the 40 truths rest on a clue that its page gave only in part (one reader, 80 clues). Asked for, the new build told 7 of these 8, head 2.
- **What the waiting alone gives.** On the 7 asking lines the question left alone, each build told 1: no gain. On the lore it does what it is for: truths there that no page told go from 48 of 80 to 4. On idle lines tellings went from 5 to 0, but the words of the notes changed too, so that is not the waiting alone.
- **A second door: facts.** With the lore closed, Gemma writes the truth as a fact (`SetFact`): on 18 pages of the new build, on none of head's. On 16 of them the page told it; on 2 (u38, u50) it did not. Mark 7 speaks of the lore, so it stays passed at 4; with facts counted it is 5 of 80.
- **The told check** behind the page: every page that both readers call told has its lore line. It called 4 pages told that neither reader does; on those the truth stops waiting too early.
- **Time:** the median turn was 0.7 s longer. The arms ran one after the other, so this is not mark 9, but it is over its 0.3 s.

**Step C,** only if B passes: `dev`, two seeds, head and new, for the ordinary gates, and #444's count on its pages: at most head + 2.

| Step | GPU, about |
|---|---|
| A | 5 minutes |
| B, 160 pages, side by side in eval mode | 20 minutes |
| C | 40 minutes |

If mark 1 or 2 fails, it stops there. One rewording of the note is allowed, before B only, on pages that are not in B.

**Not known.** Whether players ask at all: 61 of 104 truths got no question, and this does nothing for them. Whether a truth told in answer reads as earned or as handed over: mark 2 does not ask that. Whether waiting truths crowd a long story's notes.

Scripts and briefs: `spikes/earned-507/`. The pages read and the answers: `evals/runs/507-count/` of the main checkout.

## What comes next after step B (a design, nothing run)

**Newer: `earned-told-causes.md`**, the cause of each miss, and the answer to the three ways below: the waiting alone is no longer advised by itself, because it may lose the truths that come out unasked.

By the rule above there is no third way in for this change as built. Whatever comes next is a new ticket's work, with new places, new marks and a yes.

**1. The waiting without the question (advised).** A truth waits until a page tells it, and only then code writes the lore. This part did its work: 48 to 4. It must also stop facts that copy a waiting truth (above). It takes no roll away and hands nothing to a person, so the causes of marks 3 and 8 are not in it. It does not make pages tell more, and must not be sold as that. Not known: whether the drop from 5 to 0 on idle lines is a loss (head's tellings that nobody asked for were still tellings), and what it does after three pages, which B could not show. A small test of its own: the same kind of places, five pages on, told and lore counted.

**2. The telling, chosen where the reply is written.** 7 of the 13 misses came after a right YES, so a better question cures 6 at most. The other cause is that the question picks the person before the Resolver does. The reply already has a closed list of who speaks; a closed field beside it, "which waiting truth this person tells, or none", would put person and truth in one choice. What it does not cure: a lost roll before the reply.

**3. Leave it.** Pages told 12 of 40 plain asks without any change.

## The ways on after step A, before step B ran (kept as history; turned down)

**Where it failed.** The question tells asking from not asking well: the 182 lines that do not ask, of both sets, never got more than 0.03. Of the 7 written lines missed, 3 had 0.61 to 0.67 and the other 4 had 0.00 to 0.46; the threshold is 0.8 in both orders, borrowed from the clue question. So another threshold cures 3 of the 7 at best. The real risk is a YES for another truth than the one meant:

| Threshold, read afterwards from the saved odds | Asks, tuning | Asks, blind | Does not ask | Another truth, tuning |
|---|---|---|---|---|
| 0.8, as run | 35 of 39 | 33 of 40 | 0 of 182 | 9 of 66 |
| **0.6** | 35 of 39 | 36 of 40 | 0 of 182 | 12 of 66 |
| 0.5 | 35 of 39 | 36 of 40 | 0 of 182 | 14 of 66 |

These sets are spent, so 0.6 is a guess drawn from them and proves nothing.

**How big is the harm of the wrong truth?** Play tells only the surest of the truths that wait. In tuning, where the truth that was meant waited beside the others, it came out on top on 32 of 39 lines, another that answers the line too on 2, none on 4, and a **wrong one on 1**, the same at 0.8 and at 0.6. The 9 or 12 of 66 count where only another truth waits: the player asks after a thing not yet earned and hears a different earned one.

**1. The question again, at 0.6 (advised, if 20% is allowed).** One number changes, no wording. A new blind set from new places: 25 usable ones of the unread secrets are left, the rest from newer runs, 60 plain asks, 60 lines that do not ask, and, new in the blind set, 60 asks beside another truth of the same notebook, each labelled by two readers. Marks: asks 80%, not asking 5%, another truth alone 15% as in the tuning bar, a wrong truth on top where the meant one waits 5%. Vague asks are counted by themselves. **By the spent sets 0.6 would miss the 15% (12 of 66 is 18%).** So either the coordinator allows 20% there before the run, because what is told is earned and near the matter, or point 1 will probably fail. About 2 GPU minutes. Then step B as it stands, with both arms built anew: the code branch has not had v2 merged since the start, and its head build is its own. If it fails again, the question is dropped.

**2. The part that needs no question.** A truth waits until a page tells it, and code writes the lore only then. It does not make a page tell more by itself, but the lore no longer holds what nobody told (76 of 104 today), and the truth stays on offer after three pages. It also has its own risk: waiting truths in every note may come out unasked. It could go through step B alone, with marks 4 to 8. Point 1 needs it, so it is not lost work either way.

**3. The Resolver chooses (only if 1 fails).** The reply gets a closed field: which waiting truth this person tells, or none. It reads the whole page, so it may take vague asks too. But it chooses after the dice, so a lost roll would still hide the truth.

`earned-shown.md` (nobody there to ask) needs the same waiting and the same kind of question, so it waits for this.

**Scripts:** `ask.fsx`, `wordings.fsx`, `places.fsx`, `play.fsx` and `sheets.fsx` in `spikes/earned-507/` call code that is only on `claude/earned-told-507` and do not compile on v2.
