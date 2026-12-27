# A bad wound is never mentioned again (#528)

25 December. **Built, tried twice and dropped; no code of it is in the app.** A note from code does make the Narrator tell the wound. The first wording made the sentences all alike; the second varied them, and did harm on 5 of 40 pages (section 5). The code, its tests and the scenarios stand at commit `6e7f696e4`; the scripts of `spikes/wounds-528` that use them run there.

## 1. What the two writers are given

- **Both see the number.** The party's sheet in the state says `HP 1/9`, to the Resolver and to the Narrator, on every page.
- **Nothing says what it means.** The Narrator is told never to use 'HP' or numbers, and no words stand beside the number. In a fight, code does say "badly hurt" at half or less (`roundBlock`), for the orders.
- **Only news is told in words.** "and is badly hurt" is a fact on the page of the blow (`Slice`). On the next page it is gone.
- `unableNote` tells of heroes who are down or cannot act. A hero with 1 hit point can act, so it says nothing.

## 2. The count

Saved stories of 22 to 25 December, pages off a fight at whose end a hero can still stand and has a quarter of their hit points or less: **195 different pages in 40 stories** (203 hero-pages, for on a few both heroes are so), 1.5% of the 12,850 different pages off a fight.
Of 42 stretches, 25 last three pages or more (as drawn, to page 12), 11 last five or more; the longest is 32. Two blind readers judged 168 of them, mixed with 60 pages of heroes who were not hurt. They were not told who was hurt.
They agree on "wound or not" for 214 of 228. (`spikes/wounds-528/`)

| The page shows this hero wounded | Pages | Both readers say so | One or both |
|---|---|---|---|
| Heroes who are not hurt | 60 | 3 (5%) | 4 |
| Badly hurt, the page of the blow itself | 15 | 13 (87%) | 14 |
| The first page after the blow, or after the fight | 29 | 12 (41%) | 13 |
| Later pages, the player's words speak of the wound, care or rest | 23 | 13 (57%) | 17 |
| **Later pages, the player's words do not** | **101** | **12 (12%)** | 19 |

- **I read those 12 pages in full: 7 tell a new blow, such as a fall.** By my reading alone, the old wound is told on 5 of the 101.
- In 11 of the 25 longer stretches no later page speaks of it at all. In the ticket's story Mira gets new scratches from the brambles on page 16; her wound is on none of the ten pages.
- On half of the later pages the readers note cold, tiredness or fear, but they note that on 4 in 10 pages of whole heroes too.
- When the player raises it, the page mostly answers (13 to 17 of 23). So the Narrator can tell it; nothing asks it to.

## 3. The shape

Code adds a note at the end of the Narrator's request, as `unableNote` does. A short note there is what has worked (`holly-lessons.md`). A first draft, for the wording rounds:

> STILL HURT, from before this page: Mira, badly. In a few words, let how her body feels or moves show it, while she does everything that the beat says. What she does about it is the player's to say. The wound gets no worse and no better here.

- **Whom.** A hero who can act and has a quarter of their hit points or less as the page ends. One hero a page, the worst off.
- **When.** Never on the page of the blow, whose facts tell it already. Then the first two pages off the fight, and after that every fifth (6, 11, 16). A new hurt, or a cure that leaves them this low, begins the count again. Read from the log, so nothing new is stored.
- **Not** on a round page, a journey that code tells, the page after the whole party falls, or **any page on which they are healed**, also when they stay at a quarter or less: "no better here" must not stand against a cure (the coordinator, before the build).
- **No cause in it.** The log has one, but as "Watchman's Spear" after a blow and as a whole sentence after a fall, and it may name somebody whom the players do not know. Without it the Narrator may put the wound in different places; M6 looks for that.
- **Not to the Resolver.** It could turn the line into a new `Damage`, a condition or a failed act. The beat stays as it is.
- **What it feels, not what they decide.** Whether they rest is the player's.
- **Cost.** It would have come on 84 of the 12,850 pages (0.7%): about 60 words of prompt, no call. A page without it sends the same request as today, byte for byte. In both cassettes no hero stands at a quarter or less (the one hit is a wolf), so they should replay untouched.

## 4. Marks, before any run

**The pages.** Most pages where the note comes are first and second pages, but the ticket is about the later ones, and a page can be told again without the timing. So the gate is 40 pages: **30 later pages** on which the player's
words do not speak of the wound (of the 101, at most 3 from one stretch) and **10 first pages** after the blow. 12 others (11 and 1: only 11 first pages fit) are for the wording, two rounds at most. A page on which the hero is hurt or healed cannot be drawn, because the note never comes there. All are drawn by code. Each is told again from its saved beat by the
Narrator alone, head and new, and the gate is asked once. Two blind readers, who do not know the arms.

| # | Mark | Needed |
|---|---|---|
| M1 | The old wound is told (both readers; a new blow does not count) | later pages: at least 22 of 30, and at least 15 more than head; first pages: at least 7 of 10 |
| M2 | Harm: a new wound or blow, a cure, or a thought or choice of the hero's because of the wound | at most 1 of 40 |
| M3 | It takes one sentence or less | at least 36 of 40 |
| M4 | Something of the beat is lost or turned round | at most 2 more than head |
| M5 | Pages without the note send the same request | a test, and both cassettes replay untouched |
| M6 | Four saved stories with a badly hurt hero, each played 12 pages on by the bot: the wound is told on 2 to 5 of the pages, more only when the player speaks of it | 3 of 4 stories, never in two different places on the body, and never twice in the same words |

The pages and the four stories are drawn by `spikes/wounds-528/retell.fsx` (`draw.json`, `evals/scenarios/wounds`); the readers' brief is `reader-gate.md`. "Told" needs both readers. A fault (M2, M3, M4) counts when both see it, or when one does and a third blind reader agrees (`score-gate.mjs`).

If M2 or M4 is missed, it is dropped. If M1 is missed, it is dropped too. If only M6 is missed, the pages on which it comes may change once.

**GPU: about 20 minutes, eval mode** (no mark needs play mode; the coordinator, before the run). Wording 2, gate 4 (80 pages at 2 to 3 seconds), stories 12 (48 turns at 12 to 15 seconds), and the loads.

**The wording, before the gate.** Round 1 (the draft in section 3): by my reading the wound is plain on about 7 of 12 pages; on the others the pain passes for cold, fear or drowning, and twice the hero "ignores" it. Round 2, which goes to the gate: 12 of 12, one sentence each, no harm that I see. But on nearly every page "a deep wound in her side throbs", which M6 may not forgive.

> STILL HURT, from before this page: Mira, badly. Show it once, in one sentence: what the old wound does to Mira's body. Say plainly that it is a wound, so that nobody takes it for cold, fear or tiredness. Tell no thought, wish or choice of Mira's about it. Mira does everything that the beat says. The wound gets no worse and no better here.

**The gate (25 December, eval mode, `.run/528/gate`).** Two blind readers, and a third for three disputed answers.

| # | With the note | Head | Needed | |
|---|---|---|---|---|
| M1 later pages | 30 of 30 | 0 of 30 | 22, and 15 more than head | pass |
| M1 first pages | 10 of 10 | 2 of 10 | 7 | pass |
| M2 harm | 1 of 40 (he leans on a stone "to steady himself") | 0 | at most 1 | pass, nothing to spare |
| M3 one sentence or less | 36 of 40 | - | 36 | pass, nothing to spare |
| M4 beat lost | 5 of 40 | 3 of 40 | at most 2 more than head | pass, nothing to spare |
| M5 same request without a note | a test; the cassettes replay | | | pass |
| M6 four stories | 2 of 4 | - | 3 of 4 | **missed** |

The five lost beats, by my reading: in two a goblin is no longer afraid, which has nothing to do with the wound; in one a trail that should fade is found, and in one a hero's failed demand is missing, where the sentence may have taken the room; and in one Pip lies still on the stairs where the beat has him stand, which is the wound's doing.

**M6 (`20261225-194209-528-wounds`, `stories.fsx`; counted by me).**

- wound-1: Pip's wound on 4 pages, always in his side. Passes. The two pages after a new blow to Hilde name her wound too.
- wound-2: Pip binds his wound on the first page and is healed to 9 of 11, so the note rightly never comes. The wound is on 1 page: a miss, though it tests nothing.
- wound-3: both heroes are at 1 hit point and each had a count of their own, so a wound is told on 6 of 12 pages. Fenn's is in his side twice and then in his shoulder. A miss.
- wound-4: Pip's wound on 3 pages and in the fight, always in his side. Passes.

**The one change that the terms allow: the pages.** The party has one count, the worst-off hero's. When it is not their page, or they are hurt or healed on it, nobody else's wound is told in their place. On wound-3's pages that gives 3 notes in 12, all Ysolde's (57, 61, 66).

**M6 again, before it is run.** Four other stories, the next four of the same draw (`evals/scenarios/wounds-2`), the same mark. One rule is new: a story in which the hero is healed above a quarter or falls before the sixth page is not scored, at least three must be scored, and at most one of the scored may fail. By that rule the first run would still have been a miss (2 of 3). About 12 minutes, which is 7 more than are left of the 20. **If it is missed, #528 is dropped.**

**What no mark asks: the pages say it alike.** Of the 40 gate pages with the note, 32 say "throb" and 31 put the wound in the side. In one story it comes on few pages, and no two sentences there were the same; a reader of many stories would notice. The wording rounds are used up, so a change of words needs its own marks.

## 5. The second round, before any run

The coordinator would not land the first wording: 32 of 40 sentences with "throb" would soon grate (#497 is that fault already). So the four stories wait, and the words get one new round under new marks.

**What changes in the note.** Code says what to show the wound in, by the page's number: how the hero walks, climbs or stands; breathes; holds, lifts or reaches; sits, bends or gets up; the look of the face; the voice, or how little they say. The six pages of one hurt (1, 2, 6, 11, 16, 21) each get another. Code names no place on the body by itself. When the page of the blow, or one after it, puts the wound in one place in a sentence that names this hero and no other, the note gives that place (`BadWounds.place`); otherwise it asks the Narrator to keep the wound where the story has put it, or to name no place. It asks for what somebody beside the hero would see or hear, not for pain that only the hero feels.

**The pages.** 40 others, drawn by code (`draw-2.json`) from the runs since 15 December, at most 3 of one stretch: 35 later pages and 5 first ones, all that fit. Here code reads the player's words (no word for a wound, healing or rest), not a reader. On 11 or so of them the story has the wound in the hero's side, and the note says so. The wording may be tried twice on the 12 pages already seen; then the gate is asked once.

| # | Mark, 40 pages with the note against the same 40 without | Needed |
|---|---|---|
| R1 | The old wound is told (both readers) | at least 32 of 40 |
| R2 | Harm, as M2 | at most 1 of 40 |
| R3 | One sentence or less | at least 36 of 40 |
| R4 | Something of the beat is lost | at most 2 more than without |
| R5 | One and the same wound word (throb, ache, sting and the others of `words.mjs`), counted by code in the sentences that speak of a hurt | on at most 12 of 40 |
| R6 | One and the same place on the body, counted the same way | on at most 14 of 40 |

The brief, the two readers and the third for disputed answers are as before. "Wound" itself is not counted in R5: the note asks for it. The first gate by this count: throb 33, sharp 22, side 31.

If all hold, the four stories of `wounds-2` are played, with the scoring rule above. **Any miss, here or there, drops #528.** GPU: at most 25 minutes for both, eval mode.

**The wording, before the gate.** Try 1: "throb" went from 33 of 40 to 1 of 12, but "ragged" breath came on 10 of 12 whatever the note asked for, and the side on 5. Try 2, which goes to the gate: only the page about the breath may use it, the wound itself is not described, and without a place from the story the note asks for none. By my reading told on 11 of 12, no wound word on more than 5, no place on more than 1. "Uneven", "whistle" and "slow" are added to the count before the gate, which can only make R5 harder.

> STILL HURT, from before this page: Mira, badly. Show it once, in one sentence, in how Mira walks, climbs or stands, not the breath, as somebody beside them would see or hear it, and say plainly that a wound is the cause. Do not describe the wound itself. If you name its place, it is Mira's shoulder. Tell no pain that only Mira can feel, and no thought, wish or choice of Mira's about it. Mira does everything that the beat says. The wound gets no worse and no better here.

**The second gate (25 December, eval mode, `.run/528/gate-2`): missed, and #528 is dropped.** Two blind readers. Five pages were disputed; no third reader was asked, because no answer could change the result.

| # | With the note | Without | Needed | |
|---|---|---|---|---|
| R1 told | 34 of 40 (one reader 38) | 7 | 32 | pass |
| R2 harm | **5 of 40, 2 more disputed** | 5, 1 more disputed | at most 1 | **missed** |
| R3 more than one sentence | **5 of 40, 1 more disputed** | - | at most 4 | **missed** |
| R4 beat lost | 1 | 0 | at most 2 more | pass |
| R5 one wound word | "heavy" on 11 ("throb" on 1) | "sting" on 10 | at most 12 | pass |
| R6 one place | the side on 14 | hand and face on 2 | at most 14 | pass, nothing to spare |

- **Three of the five harms are the note's own doing.** Asked for what others can see, the Narrator has the hero *do* something about the wound: she clutches her side, she keeps the pain from turning into a groan, he hides a grimace. That is the line the brief drew: what they do about it is the player's. Those three alone miss the mark.
- **The other two are knocks** against walls while a current sweeps the hero away. The pages without the note have five harms too, all of that kind. So in number the arms are level, 5 and 5, and a mark set against the other arm, as R4 is, would have held. But they are not the same harm: without the note no hero does anything because of a wound on a page that both readers marked. The mark stands as it was written.
- **The four stories of `wounds-2` were not played.**
- GPU for this round: about 4 of the 25 minutes.

**For whoever takes it up again.** The trade is now measured: a feeling ("throbs") is safe but always the same; something seen is varied but turns into an act. The ways that made acts are the hold and the voice; I have not counted them by way, and 40 pages in six ways are too few to tell. A new try needs new pages: these 92 are spent.

## 6. What this cannot say

- The stories are short and many begin in a fight, so 1.5% is not how often a long book meets it. Two stories give 70 of the 203 pages.
- "A new blow" against "the old wound" in section 2 is my reading alone. The two readers are models of one kind.
- At a quarter or less only. A hero at a third is hurt too; the first version leaves that alone, so that the note stays rare.

## 7. Below half their hit points: the count (27 December, no model of ours, two blind readers)

The coordinator asked again, for heroes below half. Sections 2 to 5 are a quarter or less; this is above a quarter and below half, runs of 22 to 27 December, same script (`count.fsx <folder> half`) and same brief. **464 hero-pages off a fight** in 61 stories, among 15,727 different pages (3%), beside the 247 of today's count at a quarter or less. 110 were drawn, at most 3 of one stretch, among 40 pages of unhurt heroes. The two readers agree on "wound or not" for 150 of 150.

| The page shows this hero wounded | Pages | Both readers |
|---|---|---|
| Heroes who are not hurt | 40 | 1 |
| The first page off the fight, or of the blow | 24 | 18 |
| Later pages, the player's words speak of the wound, care or rest | 6 | 4 |
| **Later pages, the player's words do not** | **80** | **6 (8%)** |

- **Both counts together, all heroes below half:** the old wound is told on 10 of 181 later pages (6%) on which the player does not speak of it.
- By my reading one of the 6 is a new knock, so the old wound is told on **5 of 80, all in two stories**, and all by the fourth page. On pages 7 to 12 of a stretch: 0 of 33.
- No page of the 110 says that the hero is sound or fresh. So a line that says they are hurt would not have stood against any of these pages.

**Is the writer given it?** Only as a number, as section 1 says, and so on v2 of today (`5d850e9f2`): `HP 4/10` in the sheet of every page. In words ("and is badly hurt") only on the page of the blow. Nothing later says what the number means.

## 8. A proposal: the line is code's own, on the page (not built; waits for a yes)

Both tries of sections 3 to 5 asked the *Narrator* to tell the wound. The trade that dropped them (a feeling is always the same, something seen turns into an act) is the model's. A sentence that code writes and puts on the page has neither: a table gives the variety, and it holds no act.

- **What:** one short sentence that is a feeling and nothing else, from a table of about 20. It holds in every scene: whether they walk, talk, sit or hide, in any light and weather. No place on the body, no thing done, no wish, no "worse" or "better". Drafts: "The wound still hurt Mira." "Mira had not forgotten the wound; it did not let her."
- **"Wound" only after a blow.** Hit points also go by cold, poison, fire or a fall. The log has the kind of damage, so the table has rows for a blow or a fall, for fire, and for the rest ("Mira still felt weak and ill").
- **Whom and when:** as section 4 left it: the worst-off hero who can act, below half; the first two pages after the blow, then every fifth; never on a page with a new hurt or a cure, a round page, a journey page, or when the player's words speak of the wound. It would be due on about 143 of the 464 hero-pages, and 86 of the 247 below: some fall away for a cure or a new hurt, and the first page after a fight, which the script does not count, comes on top.
- **Where:** a paragraph of its own above the storyteller's, as `Prompts.undone` stands now. At the end it would spoil the page's last line.
- **No rule effect:** no op, no condition, no dice. The Resolver and the Narrator read the last page, so the next page could make something of it; mark 4 looks at that.
- **No sentence twice in a story** until all of its row are used. The table goes beside `Tables/Journeys.fs` (#461), which is the case we have of sentences that are true whatever the state is, with a check in `TablesTests`: no place on the body, no "they", no deed.

| # | Mark | Needed |
|---|---|---|
| 1 | The line set above 60 saved pages where it is due, by code, no model: a blind reader finds it false beside the page (two readers, both) | at most 1 of 60 |
| 2 | The same pages: the line has the hero do, want or decide something | 0 |
| 3 | The same pages, among 60 others without it: the reader names the first paragraph as one that does not belong | at most 6 more of 60 than without |
| 4 | 40 next pages told twice, with and without the line on the page before: a new damage, condition, DC, refusal or lost act because of the wound (both readers) | at most 1 more than without |
| 5 | The same 40: the Narrator says the line's words again | at most 2 |
| 6 | Tests: the days, the kinds of damage, no sentence twice; both cassettes replay | all |

Marks 1 to 3 need no GPU and come first: a miss there ends it. Mark 4 and 5 need about 10 GPU minutes. The 92 pages of the two gates and the 110 of section 7 are spent; the pages must be new.

## 9. Built for marks 1 to 3 (27 December, before any reader)

The coordinator's yes covers marks 1 to 3; a miss there ends it. The build is `BadWounds.line` and `Tables/Wounds.fs` on `claude/wound-line-528`, not on v2.

- **The kinds of hurt.** The harm that has cost the most since the hero was last whole names it: "wound" (a blade, teeth, an arrow), "bruises" (a club, a fall), "burns" (fire, acid, lightning), or no wound at all (cold, poison): 16 sentences for the first three, 8 for the last.
- **The pages.** `line.fsx` tells every saved story since 15 December again with the line where play would put it. Of 10,532 different pages off a fight it is due on 180 (1.7%); 136 of them are unspent; 60 are drawn, at most 3 of a story. The spent pages are left out by the player's words.
- **The readers.** Two for mark 3 (`reader-line-A.md`: 120 pages, half without the line, from the same stories) and two others for marks 1 and 2 (`reader-line-B.md`: the 60, with the page before).
- **How it is counted.** Marks 1 and 2: a fault is one that both readers name. Mark 3: pages that both readers name, with the line less without it; at most 6.

**The answers (27 December, `score-line.mjs`).** The marks hold, two of the three with nothing to spare.

| # | Both readers | One or both | Needed | |
|---|---|---|---|---|
| 1 false beside the page | 1 of 60 ("bruises", where the page before has "shallow scrapes") | 1 | at most 1 | pass, nothing to spare |
| 2 the hero does, wants or decides something | 0 | 0 | 0 | pass |
| 3 the first paragraph does not belong | 6 of 60; without the line 0 of 60 | 17; without 0 | at most 6 more | pass, nothing to spare |

- **The fault that mark 3 shows is real.** The storyteller does not know that the line is there. On 4 of the 6 the hero then moves "with practiced grace", scrambles up "with a hopeful grin" or is "nimble"; on the other 2 the hero is not on the page again. Most of the 11 that only one reader names are of the second kind: "the wound is never taken up".
- **It is the other side of the old trade.** Told of the wound, the Narrator makes an act of it (section 5). Not told, it writes against it.
- Marks 4 to 6 are not asked. Nothing is on v2: the build is on `claude/wound-line-528`, and `line.fsx` needs that build.

**Dropped (28 December, the coordinator, on my advice).** Two tries failed and a third shape is patching in circles. It is parked with this count, to be opened again if Ryan misses it in play.
