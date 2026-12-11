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
- `Illustrate.cast world shot chosen` (Engine, still pure). With `Some ids`: the chosen people present (at most
  `maxCast`), then the standing party up to `maxCast`, party first in reference order. With `None`: today's
  name match. Old pages and the frozen picture set keep their casts.
  - One small difference: with a party of four and someone else chosen, the last party member in sheet order is
    left out. Today the last unnamed one is. Every scenario party has two members.
- `Pipeline.castQuestion` (Engine). It asks the questions, and the turn calls it when the switch is on.
  `Engine.CastQuestion: bool` is off by default, so every request is as before and the compass and skirmish
  cassettes replay. The page gets a `cast` timing (seconds) when the question ran.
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

## 5. Not in scope

- Party members the shot leaves out are still drawn (the party fill). That is a separate question for Ryan.
- Crowds and bystanders with no character record are never cast (unchanged).
