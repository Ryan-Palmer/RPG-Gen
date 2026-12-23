# Picture cast as a focused question (#183)

Written 11 Dec, before any code or run. From the #179 prose audit (`docs/design/prose-audit.md`) and Ryan's
principle (DECISIONS 11 Dec): code should rely on simple choices, not names matched in model prose.

## 1. Today

`Illustrate.cast world shot` picks who is drawn on a page. It matches each present person's name words in the
Resolver's `Illustration.Shot` text (`namedInShot`). Then it adds the standing party members it did not match,
and keeps at most `maxCast` (4). The cast becomes the picture's portrait references and the "X is the person in
<ref_image_n>" lines. #153 found "an old jetty" drew Old Tam; 512c616 narrowed the match, but it is still a
word match. It fails two ways:

- **Wrong**: a name word used as a common word ("long, trembling shadows" casts the Skittering Shadow on two
  pages of the frozen picture set).
- **Missed**: a person the shot describes without their name ("a burly man in a blue uniform").

## 2. Choice: a yes/no question per person, after the page

Two forms were possible.

- **An enum field in the Resolver's answer** (`Illustration.Cast`, ids of the people present). Rejected:
  - The enum is built before the Resolver answers. A person the same answer creates (`CreateCharacter`) has no
    id yet, so the page that introduces someone could never cast them. That is often the page's subject.
  - An extra field in the large answer can shift its other choices (DECISIONS 8 Dec, the object copier).
  - #182 and #184 change the Resolver schema at the same time.
- **A focused question after the page** (chosen). After the Narrator, with the page's events folded in, code
  asks one question for each person present outside the standing party:
  "Is {Name} in this picture?" YES or NO. The question gives the shot and the person's name and look
  (`Illustrate.looks`). It is asked in both option orders (`Prompts.yesNoOrders`) and read from first-word
  odds (`Llm.firstWordOdds`), as the notebook's side questions are. A person is cast when the mean YES share
  over the two orders is at least 0.5 (YES and NO must hold at least half the mass in each order).

The shot stays prose for the illustrator. The model answers one simple question per person.

Standing party members are not asked. Code still adds them, as today: the party is drawn on every page. A
fallen party member is outside the standing party, so the question decides whether they are drawn.

## 3. What changes

- `Page.Cast: CharacterId list option` (Core). The people outside the standing party whom the question put in
  the picture, in sheet order. `None`: not asked (older pages, the switch off, or a question with no answer).
  Missing reads as None, so every stored page still loads.
- `Illustrate.cast world shot chosen` (Engine, still pure). With `Some ids`: the standing party (sheet order),
  then the chosen people present outside it in the places left, at most `maxCast` (4) in all. At least one chosen
  person always gets a place, so a party of four then loses a member: the last one whom the shot does not name
  (#324; the same for the fifth member that a companion makes). With `None`: today's name match.
  Old pages and the frozen picture set keep their casts.
  - Why the party first: in the combat run `20261211-171116-combat27-head`, 33 of 90 turn pages had three or four
    people outside the party present. Today an unnamed party can be pushed out by four named foes; with this
    rule the heroes stay in their own picture. Reference order is party first; it is not measured.
  - Cost: one question in two orders per person outside the party; that run averages 2.1 such people a page
    (about four one-token calls), the dead included (0.3 a page), since a body can be in a shot.
- `Pipeline.castQuestion` (Engine). It asks the questions, and the turn calls it when the switch is on. Its
  seconds go in the page's `cast` timing, which `RPGGen.Eval latency` does not list yet (no budget).
  The page gets a `cast` timing (seconds) when the question ran. The switch, first `Engine.CastQuestion`
  (off), was an `Engine.PictureCast` switch with a `CastRule` (`Both` by default from 12 Dec, then `Tiebreak`); on 16 Dec the switch and the question-alone and `Both` rules were deleted, and `Pipeline.castChoice` is the tiebreak rule (section 6).
- When nobody outside the standing party is present, nothing is asked and `Page.Cast` is `Some []`.

After the gate passes (section 4), the switch's default turns on in its own commit, and the compass and
skirmish cassettes are re-recorded.

## 4. Measure and gate

The gate is in `docs/evals.md`, "Picture cast (#183)". In short: a frozen, hand-labelled set
(`evals/labelled/cast.json`) of pages where someone outside the party is present. Each label says who the shot
shows. The baseline is today's name match (no model). The new arm asks Gemma. It needs LM Studio only.

The image eval (§ 3) is not the gate. `CastAccurate` and `CastCount` score the drawing against whatever cast was
chosen, so they cannot see a wrong cast. A changed cast also changes their slots. Drawing the same cast is
unchanged code, so the image eval would add ComfyUI time and no evidence about the choice.

## 6. Both, with a tiebreaker (12 Dec, offline, after the question failed its gate by one)

Ryan asked whether to run both the name match and the question, with a tiebreaker where they disagree. From
the saved runs (`20261212-025757-183-ask`, `20261212-030108-183-base-merged`;
`spikes/cast-combine-183/combine.fsx`), each rule's answer is put through `Illustrate.cast` and scored. Both
repeats give the same rows.

| Rule | Natural right | Missed | Wrong | Errors | Traps right |
|---|---|---|---|---|---|
| Name match (today) | 124/127 | 1 | 2 | 3 | 0/8 |
| Question | 123/127 | 1 | 3 | 4 | 7/8 |
| 1. Intersection (drawn only if both say yes) | 125/127 | 2 | 0 | 2 | 4/8 |
| 2. Union | 122/127 | 0 | 5 | 5 | 3/8 |
| 3. Agree, else question | = Question | | | | |
| 4. Agree, else name | = Name match | | | | |
| Perfect tiebreaker (upper bound) | 127/127 | 0 | 0 | 0 | 7/8 |

Rules 3 and 4 are the arms themselves. Where the two agree, either answer gives the same cast; where they
disagree, the rule takes one side.

**Disagreements:** 29 people on 28 pages (21 natural, 7 traps), out of 145 people on 135 pages. 14 are
labelled Either, where any answer is right; most of them are silhouettes the question calls in. Of the 7
natural people that decide the score, the question is right on 3 and the name match on 4. The question is
right on all 8 decisive trap people. The one trap neither fixes ("a nervous young man") is one where both say
yes.

The question's errors are mostly **role confusion**. A cloaked man who is the nervous man is taken for the
customs officer. "The silhouette of the gondolier" is taken as the skiff passenger. "The dark cave mouth" is
taken as the cave-dweller. The question sees one person at a time, so it cannot tell that the shot means
someone else.

**Proposed tiebreaker:** for each disagreed person only, a yes/no question in both orders that lists everyone
else present, the party included, with their looks (built 12 Dec: `CastRule.Tiebreak`,
`Prompts.castTiebreakQuestion`, off). It asks whether the shot shows this person, and not one of the
others or only their place or shadow ("Is {name} in this picture? Other people here: ... Answer YES only if
the shot shows {name} and not one of the others."). A person is drawn when the mean YES share is ≥ 0.5, as
today. If it gives no answer, the question's answer stands.

**Cost:** on natural pages, 21 disagreed people on 127 pages, about 0.17 a page, at 2 calls each (about
0.55 s a person). That adds about 0.1 s per page on average, and about 0.6 s on the one page in six with a
disagreement. That is on top of the
question, which takes 0.60 s per page (p95 1.17 s).

**Gate:** docs/evals.md "Tiebreaker". Natural Errors ≤ 2 is a strict win over both arms. Traps ≥ 6/8. A
blind confirmation set is required, because these disagreements were read before the tiebreaker was written.
The intersection alone needs no extra call and makes the fewest natural errors (2), but it gets only 4/8
traps, so it fails the trap line. Checked: the 3 pages where the union fills all 4 places have only 2 people outside the party, so no arm's
choice was cut by the cap and the rows are exact.


**Decision (Ryan, 12 Dec: "Both: now, then tiebreak").** Play used the intersection then
(`CastRule.Both`, since deleted, in `Pipeline.castChoice`): a person outside the party is drawn only when the question and the
name match both choose them. From the table: natural Errors 2 against 3, traps 4/8 against 0/8, and no extra
call beyond the question. The tiebreaker follows behind its own switch, which is off, and is gated as in
docs/evals.md "Tiebreaker".

**Result (12 Dec, play mode, v2 8460e4d merged; both repeats identical, Flips 0, Unanswered 0):**

| Arm | Frozen natural | Traps | Confirmation set | p95 s/page |
|---|---|---|---|---|
| Name match | 124/127 (E3) | 0/8 | 88/99 (E11) | 0 |
| Question alone | 123/127 (E4) | 7/8 | 95/99 (E4) | 0.91 |
| Both (intersection) | 125/127 (E2) | 4/8 | 89/99 (E10) | 0.90 |
| **Tiebreak** | **127/127 (E0)** | **7/8** | **96/99 (E3)** | 0.97 |

The tiebreak passes every gate line. It is the play default (`Some Tiebreak`), and skirmish has been re-recorded
with it. The intersection's gain on the frozen set did not carry over to the confirmation set, where most
errors are described people it cannot add.
## 5. Not in scope

- Party members the shot leaves out are still drawn (the party fill). That is a separate question for Ryan.
- Crowds and bystanders with no character record are never cast (unchanged).
