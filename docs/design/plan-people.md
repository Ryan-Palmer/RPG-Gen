# She, he and they among the people of a plan (#323)

**Built, tested, failed marks 4 and 7, not in play (section 7).** 27 December. Written before any build or run. **The coordinator chose B (27 December, late), with the conditions of section 5.** Marks of section 4 as changed there, before any code was written.

## 1. The count (offline)

`spikes/plan-people-323/recast-count.fsx`, over the 830 different plans of saved eval runs since 24 December. Unmet people of the first call, without bands: 835, about one a plan.

- **he 699 (83%), she 73 (8%), they 63 (7%).** The people that an act's details add are the same: 183 he, 7 she (bands not taken out).
- **The names repeat:** 242 of the 835 are called Vane, 147 Silas, 88 Kaelen. The runs play few worlds, so a player would see less of this.

## 2. What #327 showed about handing people over

| Version | Handed over | Kept | Plans that hang together | Outcome |
|---|---|---|---|---|
| Short roll | people with a trade, a threat, an owner, a stake | names in 46 of 48 | 36 of 48, today's 43 | failed |
| Roll with places (P) | people with a trade, places, a trouble | names in 31 of 48 | 36 of 48, today's 48 | failed |
| **Names alone (N)** | names with pronouns, nothing else | pronouns 101 of 101, names in 38 of 48 (42 needed) | 43 of 48, today's 44 | **failed two marks** |

N is nearly what this ticket now asks for. Its rule, written before the run: if one mark fails, names do not go in alone. Two things speak for it: 9 of its 10 wrong names were bands,
which it was allowed to name, and it lost 0.31 places a plan where 0.3 was allowed. Said after the run, neither changes the result. People with a trade were only ever tried with more parts beside them, and those plans came apart.

## 3. Two ways

**A. Hand the plan spare people** (name, pronouns, and perhaps a trade). A second run of N, or N with more in it. It changes the plan's request, beside #561's change.

**B. Recast after the plan is written. My advice.** The model writes its plan as today. Then code, before the plan is stored:

1. gives each unmet single person a name from one sound family of `PeopleNames`, in place of their own name, wherever the plan says it. Titles and by-names stay ("Captain", "the Broker"), and so do names that say what somebody is ("The Toll-Man", "Silt-Eye");
2. deals pronouns from `Pronouns.deal`, and changes them only where the plan's words allow it:

| The plan's words about a man | Of 699 | Code may make him |
|---|---|---|
| nothing says he | 158 | she or they |
| only he, him or his, with nobody else in the sentence | 242 | she, by changing those words |
| a noun ("fisherman", "his wife's locket"), a name that says it, or others in the sentence | 299 | stays he |

- **Expected, by trying it on the saved plans:** he 62%, she 31%, they 5%. Not even, but nearly four times as many women.
- **Does it read right?** I read 45 men made women: 44 do. In one the "his" was a hero's; the count did not look at the heroes' names, and the build must.
- **The plan stays as sound as it was,** since only names and pronouns change. There is no new text for the model to read and no place is pushed out.
- **Who is never touched:** anybody the player asked for or picked, anybody already in the world, and anybody named in its words or on a page. Plans that are already stored stay as they are.
- **What it cannot do:** the men that a noun ties stay men. "They" stays rare.

## 4. Marks for B

The rules are made on the plans of section 1. **The test is the 87 plans of #561's run** (29 worlds), which none of this has seen: no GPU. One version, one test. For A, the marks would be N's, with bands counted apart.

| # | Mark | Pass |
|---|---|---|
| 1 | Share of single people (bars fixed again in section 6) | he at most 72%, she at least 14%; they reported |
| 2 | Only names and pronouns differ from the plan as the model wrote it | all 87, by code |
| 3 | The words agree with who they are about. Two blind readers, each plan once, as written or recast: "does any he, she, they or name not fit?" | recast at most 2 plans more than as written |
| 4 | The name suits the world. The same readers, yes or no for each person | recast at most 10 points below as written |
| 5 | Two plans of different worlds share a word of a person's own name | at most 5% |
| 6 | In play, pages call the recast people what they are (`spikes/pronouns-323/kept.fsx`, each miss read by hand) | at least 95% of sentences |

- **Marks 1 to 5 first.** If one fails, B stops and nothing is run.
- **Mark 6 needs the GPU:** `run dev`, at most 30 minutes in the normal queue. Fewer than 40 sentences: not decided, and said so.
- Mark 1 has room below the expected share, because 87 plans hold only about 90 single people.
- Later calls read the new names, so both cassettes are recorded again. One recording can serve this and #561.

## 5. The conditions, and what they change (before any code)

1. **Only people nobody has met.** Anybody in the world, on a page, in the player's opening or brief, from the library or a campaign file stays.
2. **All or nothing for each person.** Name, pronouns and every line of the plan that speaks of them change together. If code is not sure, the person is left alone, name too. Not sure is:
   a word with a sex in it (father, widow, king, fisherman) in their own lines or in a line that names them; a he, him or his in a line that names somebody else or holds another person ("the messenger");
   a he in a line that names nobody; a word of their name in another name.
3. **The same story gives the same people.** The dice come from the story itself (its heroes, its place, its plan), as for the jobs of a town (#334). What is stored is the changed plan, so old saves stay as they are.
4. **New names** come from one sound family for each plan, and none is like a name that the story has. The names of the table were read once against known D&D names.
5. **What went wrong in the one bad change of 45.** "Vane | A debt collector ... To squeeze Fenn for his mounting debts." Fenn is a hero, and the debts are Fenn's. The count looked for others only in the plan's cast, not among the heroes. It is a test now.

One in nine is dealt to they. Where a line says "he", they would need another verb, so the next card is taken: they will come out a little under one in nine of those changed.

**The marks.** 1 to 6 stand, but mark 1's bars were set for looser rules. The strict rules will leave more men alone, so its numbers are fixed again from the tuning plans (those of section 1), before the test plans are read. Added:

| # | Mark | Pass |
|---|---|---|
| 7 | No plan where somebody has two names or mixed pronouns: by code on every test plan, and by the readers of mark 3 on their sample | none |

**The test plans.** Of #561's three arms only the last, T2 (29 plans), holds whole plans with pronouns; the other two were already running. That is about 30 single people, too few for mark 1's bars. So T2 is not opened until it is settled
whether two more arms of today's plan are made on the same worlds (58 plans, about 12 minutes of GPU). Their clues are stand-ins: names in clues are checked on the tuning plans only.

## 6. The strict rules on the tuning plans, and mark 1's bars (before any test plan is read)

`spikes/plan-people-323/tune.fsx 20261224`: the 182 different plans that a story opened with, each in its own world.

| Single people | he | she | they |
|---|---|---|---|
| As written (329) | 83.6% | 6.4% | 10.0% |
| Recast | **65.3%** | **21.3%** | 13.4% |

- 96 of the 275 men are free to change; of those, 36 stay he, 49 are she and 11 they (11.5%).
- `checks.fsx` finds no fault. I read every line whose pronoun changed (81 plans): all read right.
- First the rules freed only 53 men, by word lists that were too coarse ("the Doge's law", "Vane's men", "Saint Orla's Steps", "a drunken sailor ... he"). Those are mended here, on these plans. "A man was seen", "his buyer" and "the messenger" still keep a man as he was.
- **The bars of mark 1:** he at most 72%, she at least 14%. The test plans hold about 90 single people, so chance alone moves a share by about 5 points; the bars give 7.

## 7. The test: marks 4 and 7 fail, so B stops (28 December)

87 plans on 29 worlds: #561's T2 and two more arms of the same prompt (`run/`), with 171 single people. The code was frozen before any was opened (`Recast.fs` 3212a4f37). 62 people changed, in 43 plans.
The code's marks had run, and the top of one sheet had been looked at, when the sheets got the cast's wants, the leads and the heroes' names (they held most of the changed words); no reader had begun.
Mark 4 fails on names, which were on the sheets from the start. Both finds of mark 7 are in the added leads. Verdicts: `verdicts.tsv`.

| # | Mark | Result | |
|---|---|---|---|
| 4 | Names suit the world, at most 10 points below | recast 99 of 118 (84%), as written 117 of 118 (99%): **15 points below** | **fails** |
| 7 | Nobody with two names or mixed pronouns | by code none; **the readers found 2** | **fails** |
| 1 | he at most 72%, she at least 14% | he 77% to 58%, she 11% to 27%, they 12% to 15% | passes |
| 2 | Only names and pronouns differ | no fault in 87 | passes |
| 3 | Words that do not fit, at most 2 plans more | 3 plans against 1 | passes, at the limit |
| 5 | A shared name word, at most 5% of pairs | 12.9% to 3.0% | passes |
| 6 | In play | not run, as the rule says | - |

**Why the names fail.** The table's sounds are those of fantasy. In 12 kinds of world none of 28 new names was wrong. In the other nine (Victorian, Gothic, jungle adventure, western, space, deep sea, after the fall, fairytale) 18 of 24 were:
"Jintix" for a Victorian, "Krondrel" for an aunt in the jungle. The 19th "no" is an old name of the writer's. The tuning plans were nearly all fantasy, so they could not show this; a tuning set must hold the worlds of the test.

**Why pronouns mix.** A lead with no name and no "he": "The sound of a man's voice carries through the fog", and the shouting man is now a woman. The rules saw doubt in such a line only when it had a he, him or his.

**What is left.** Nothing of this is in play. The build is on branch `claude/plan-people-323-build`; the scripts here that call `Recast` need it. These 87 plans are spent.
A second version would keep the writer's name and deal only the pronouns where the name says no sex (a surname, a title, a by-name), and take "a man" anywhere as doubt.
That ends mark 4's fault by its making, but leaves "Vane" in story after story, and frees fewer people: all those called Silas, Kaelen or Arthur stay he. Count that first, on saved plans, before anything is built. It needs new test plans.

## 8. A narrower form, counted (28 December): he stays at 75%, so #323 is parked

The coordinator asked for a count, nothing built: (1) names and pronouns where the name table fits the world; (2) elsewhere the writer's name stays, and only pronouns are dealt, for a name that suits any sex ("Vane", "Captain Vane", "The Broker");
(3) nobody with a word of sex in a line of theirs, or in a line that names nobody. Above about 70% he, it is parked. `spikes/plan-people-323/narrow.fsx`, with `narrow.patch` on the build's branch.

| Single people | Plans | he as written | he, narrower | she, narrower | No longer he |
|---|---|---|---|---|---|
| **All** | 273 | 81.5% | **74.8%** | 12.8% | 34 of 414 |
| The 87 test plans, 29 worlds | 87 | 77.2% | 66.7% | 19.3% | 18 of 132 |
| - (1) the table fits, 12 worlds | 36 | 85.4% | 72.0% | 12.2% | 11 of 70 |
| - (2) all others, 17 worlds | 51 | 69.7% | 61.8% | 25.8% | 7 of 62 |
| Saved plans, nearly all of two fantasy worlds, as (1) | 186 | 83.7% | 78.9% | 9.5% | 16 of 282 |

- **The test plans flatter it.** Their clues are stand-ins, so rule (3) has less to find. The saved plans have their real clues, and there the form as built moved 62 men and this one 16.
- In (2) he is low because the writer already made more women there; the form itself moves 7 of 62. Calling Kaelen a man's name or not changes nothing in (1) and (2). Which names say a sex was judged by hand (`sexed-names.txt`): code would need that list.
- No fault by code in any row. No reader has seen this form.

**How would code know a world of (1)?** It cannot, today. A world has only free text (title, genre, tone, magic, limits). `Settings` of a region is a list of biomes, and only our own 16 lands have a row.
The nearest thing is the one word "fantasy" in the genre: right for 15 of the 21 worlds that readers judged. It misses 5 that fit (a heist, an airship), and lets in Victorian fantasy, where 3 of 3 new names were wrong.
The table above uses the readers' own verdicts, which code would not have; 8 of the 17 worlds in (2) had no new name to judge. By the word the test plans come to 67.3%. A closed question to Gemma as the story is set up could say it; not tried.
