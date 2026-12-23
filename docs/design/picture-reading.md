# Reading the pictures (#369)

23 Dec 2026. 192 saved pictures, each opened by two readers. Nothing was drawn and nothing is built.

**In short.** People look the same through a book, and the style holds. The pictures fail on **the page's moment**: they
show the heroes standing about. The best ones show a body doing something. Four causes are in our own prompt and can be fixed
in code: the weather is never given, a room is described from the street, a hero the shot leaves out is still handed over,
and the opening page has a stock shot.

## 1. What was read

| Pictures | From | Drawn |
|---|---|---|
| 78 pages, 17 portraits | `20261223-200006-34-new`, `20261222-013241-hilde-d2`: 6 of the 8 frozen stories | 22-23 Dec |
| 26 pages, 6 portraits | `20261209-161932-img-base-a`: the other 2 | 9 Dec |
| 26 pages, 6 portraits | `20261209-173908-img-base-b`: those 2 again, other seeds | 9 Dec |
| 16 pages, 8 portraits | the four other styles | 10 Dec |
| 5 pages, 3 portraits, 1 cover | a story made for a live check, in watercolour | 10 Dec |

There are few pictures since 15 December, so older runs fill the set. Limits:

- **No fight** is among them: no combat run was ever illustrated. One cover only.
- Four small worlds and nine heroes; six of them fill nearly all of it. A fault of one hero counts many times.
- The frozen stories' shot lines are of 9 December. The Resolver has changed since, though the one line that asks for a shot has not.
- `34-new` is a test build: its text encoder ran on the GPU. Its pictures are not known to differ in kind.

The sheet (`spikes/picture-reading/sheet.md`) was committed in fa240237, before any picture was opened. The readers are Claude
subagents. Each wrote what it saw before it read the page. At least five read some shot lines before writing their marks down, against the order the sheet asks for;
their `seat` answers are affected most. I looked at the twenty pictures on the contact sheet and the main portraits myself, and
the readers' notes on them are right.

## 2. What is wrong, ranked

151 page pictures. A mark of 2 is a fault a reader notices unasked. Score: a 1 counts 1, a 2 counts 3. "Liking" is how much
lower the *other* reader's 1-to-5 mark is on pages with the fault.

| Fault | Any | A 2 | Score | Liking | Kappa |
|---|---|---|---|---|---|
| **Moment** missed | 67% | 24% | 1.15 | **-.75** | .62 |
| **Held things** broken, doubled, floating | 78% | 18% | 1.15 | -.19 | .78 |
| **Weather, time, light** | 49% | 9% | .68 | -.02 | .80 |
| Frame line or letters | 61% | 2% | .66 | none | .94 |
| **Place** | 39% | 12% | .64 | -.34 | .86 |
| Likeness | 52% | 3% | .58 | -.02 | .81 |
| **Dull or repeated** | 30% | 6% | .41 | **-.56** | .80 |
| Hurt, lying, sitting, hiding not shown | 28% | 6% | .40 | -.18 | .71 |
| Somebody missing | 10% | 6% | .21 | -.14 | 1.00 |
| Bodies and hands | 15% | 2% | .19 | none | .63 |
| Somebody extra or twice | 6% | 5% | .15 | **-.61** | .88 |
| Style | 2% | 0 | .02 | none | -.01 |

- **By harm the order is: moment, extra or missing people, dull, place.** Held things and weather are common, but readers forgive them.
- Mean liking is 3.1 of 5. Both gave 4 or 5 to 25% of pages and 1 or 2 to 14%.
- **Same person through a book:** good. Of the heroes, only Mira (child or woman) and Bram (his scar comes and goes) drew more than a stray mark.
  Someone with no portrait changes: a gondolier is a masked figure on one page and a big bearded man on the next.
- **Text:** one real case ("BROKEN HAT" on a gate). The rest is a thin ruled frame. "Book plate" in the style words is
  the likely cause. No ticket: it costs nobody anything.
- **Portraits** are better: 3.8 of 5. Their faults are held things (39%) and likeness (46%).
- 82% of pages show whole bodies at one distance. 40% of recent shot lines ask for a low angle; readers seldom saw one.

**The ten best** are nearly all somebody kneeling, sitting, falling or running: Mira's hands on the compass, Bram searching the pier,
the heroes among the bones. **The ten worst** are nearly all people standing or walking.

### Agreement

The two readers agree on whether a fault is there on 83 to 100% of pictures. Liking never differs by more than one. But both are the
same model, so this shows that the reading can be repeated, not that a person would agree. Ryan's look at the contact sheet is the check
that is missing.

### Prompt or chance

26 pages were drawn twice with other seeds. Bad faults that came back on the same page: place 7 of 8, weather 3 of 4, moment 4 of 8,
held things 3 of 7. Fenn is drawn twice on the same page in both drawings. So place, weather and extra people come from the prompt; half
of the moments and held things are chance.

## 3. Gemma's picture judge does not see this

52 of these pages have saved judge answers (9 and 22 December).

- It counts figures as the readers do on 50 of 52.
- Readers gave a 2 for something on 35 pages. **Gemma passes 30 of them.** The readers' liking is the same where it passes (3.2) and
  where it flags (3.1).
- It flags the people on 5 pages and the readers on 6; one page is the same.

It answers what it is asked: is each person there, with their clothes. Nobody asks about the act, the place or the weather. **So a better `CastAccurate`
is not a better picture**, and the changes below need new questions.

## 4. Causes and the smallest changes

`Illustrate.pagePrompt` writes: shot, place's look, mood, staging line, the people, style.

| | Cause | Evidence | Smallest change | Ticket |
|---|---|---|---|---|
| A | The shot line gives nobody anything to do. `Prompts.fs` asks for "who does what, where, seen from where" | Only looks, stands, watches: moment missed on 48%, against 18%. 34% of 9,892 recent lines are so | One act in the shot line, and what each body does. A Resolver prompt change: both cassettes | #371 |
| B | `shotOf` gives every opening page "A wide shot: X and Y arrive at Z" | 15 openings: weather badly wrong on 9 for at least one reader, liking 2.8 against 3.2 | A shot line written from the opening's own words | #372 |
| C | `World.Weather` and the clock never reach the prompt | Wrong weather marked by both on 57% where the shot names none, 18% where it does. 58% of recent lines name none | Weather and time of day after the place, outdoors only. Code only | #373 |
| D | The place's look may be its outside. Customs House: "a large, imposing building of grey stone overlooking the canal" | The desk stands on the quay in both drawings, page after page. About 28 of 100 recent buildings have an outside look only (by their words, rough) | Know inside from outside, and write "Inside the customs house" in place of an outside look | #374 |
| E | `cast` always gives the whole standing party, with "keep their faces" | Shot leaves one out: people missing or extra on 24%, against 7%. 23% of recent lines do so. Clearest on 4 pages: a hero stands in for the clerk, or is drawn twice | Leave out a hero whom the shot does not name, when it names another | #375 |
| F | The portrait's weapon is wrong, and every page copies it: Ysolde's mace is a walking stick, Pip's sword has two hilts | Held things faulty on 39% of portraits, 78% of pages | "Weapons whole and sheathed, hands empty" in `portraitPrompt`; a second portrait when the first is bad | #376 |
| G | "Halfling" is drawn as a child | Every portrait of Mira, with #112's "a woman, a halfling" too | "A grown woman, a halfling" in `lead`, for small peoples | #377 |
| H | The portraits are always given in sheet order, and the top half brings the portrait's pose | Mira left and Bram right on nearly every page; Hilde's raised hammer on most of hers | Turn the order round on every second page | #378 |

Notes:

- **E** was left for Ryan in `picture-cast.md` section 5. Most pages that leave a hero out are fine with them drawn, so it may cost more
  than it gives. A narrower form: only when the shot shows a stranger with no portrait.
- **C needs D.** Rain must not fall in a room. One closed question for each new place (inside, outside, underground), asked once, serves both.
- A shot can also name another place than the one the party is in: page 5 of `bell-canals` is in the customs house, and the prompt describes the chapel. The world was behind the story there. D does not fix that.
- **Not to be tried again:** more or fewer pixels for references, full-length references (Phase 0), a stronger lead against a feature in the look (#112).
- Causes A to E are read from the split above, not proven. Only a redraw shows them.

## 5. How to measure each

**First, new judge questions** (no drawing; about 10 minutes of Gemma). Three closed questions on each saved picture:

1. Which is this: rain, fog, snow, clear, or inside?
2. Inside a room, outside, or underground?
3. What is {name} doing: standing or walking, or {the act}?

The readers' marks are the labels: 151 pages, with plenty of wrong pictures, which #114 never had. Marks where the two readers differ are left out.
A question is used only if it agrees with the readers on at least 80% and catches at least two in three of their faults. If question 3 fails, the
moment is judged by two readers with this sheet, on at most 40 pages.

**Then one change at a time**, `images draw` head against new, same seeds, same build, judged together:

| Change | Pages redrawn | Must hold |
|---|---|---|
| C, D | Those whose prompt changes, and ten indoors | Wrong weather and wrong place fall by half; no rain indoors; no class of `images compare` is worse |
| B | The 8 openings, two seeds each | Two readers, blind to the arm, like the new one better on at least 11 of 16 |
| E | Those whose shot leaves a hero out, and all pages with a stranger | Missing and extra fall; heroes the page's words need are still there |
| F, G | The portraits, four seeds each, then the pages of Ysolde, Pip and Mira | Bad weapons on portraits fall by half; Mira reads as grown on 6 of 8 |
| H | Two stories | Left and right change; likeness is not worse |
| A | The frozen set has fixed shot lines, so it cannot test this | The Resolver writes new lines for the 96 saved turns; count lines with an act; draw both lines of 40 pages for two blind readers |

Order: **C with D, then B, then F with G.** They are code or one short line, and touch no Resolver prompt. A promises the most and costs the most:
do it next to another Resolver change, so that the cassettes are recorded once.

## 6. Files

- `spikes/picture-reading/`: `sheet.md`, `pack.fsx` (packs), `score.fsx` (section 2), `causes.fsx` (section 4), `shots.fsx` (recent shot lines),
  `gemma.fsx` (section 3), `answers/` (the live-check story's answers are left out, so scores from the folder differ a little).
- For Ryan, not committed: `.run/369-pictures/index.html` in the main checkout. Ten worst, ten best, with the page and what was asked for.
