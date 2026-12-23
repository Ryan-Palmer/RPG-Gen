# A panel of suggested actions (#298)

22 Dec 2026. First step only: the options are written and judged offline. Nothing is added to the page or the game. Sections 1 to 8
were written before any run; section 9 holds the results.

Ryan's idea: the DM shows a few suggested actions (A, B, C) and always "Something else" with free text. It "might allow for mild
nudging / direction and casual play without restricting freedom".

## 1. What exists today

The `/suggestions` route (#43) offers three moves (bold, careful, strange) as chips under the quill, after a 6 s pause. It is a
setting, off by default. Its request holds only what the players know, and a test checks that. It was never run on the live model
or measured, and nothing checks that the game will accept a move.

This step keeps its players' view and measures it as the baseline. If the panel passes, it replaces the route's writer.

## 2. When the panel could show

| | Every page | Only when asked ("What could we do?") |
|---|---|---|
| Casual play | One click a turn | Two clicks |
| Typing stays the normal way to play | At risk: the choices are the first thing the eye meets | Safe |
| Model time | On every page, after the page. A turn sent meanwhile must cancel it | Only when used, but then the player waits |

Either way the options are written after the page, and "Something else" is the quill as it is now. The panel would not show in a
fight (the fight has its own orders, and #297 asks an open question there), after the story ends, or when no hero can act. The
choice is Ryan's (section 10).

## 3. What the model sees

`Suggest.known`: the party's sheets, the known places and quests, the people here, the last six page summaries and the latest page.
Then a list of the names an option may be about, from the same players' view (`PlayersView.world`). It never sees the DM's notes,
the arc, facts, hidden things or unmet people, so it cannot repeat a secret. It can only guess one.

It also cannot steer the story toward the arc. That is on purpose: options that code or the model picked by the arc would become
a hint in themselves. The direction it gives comes from quests and leads the players already have.

## 4. How the options are chosen

Each step's output is a choice, except the words of the options.

1. **Code offers kinds:** Talk (someone here who can talk), Search, Act, Go (a known way out), Surprise. A kind with nothing to be
   about is left out, so a page offers 3 to 5.
2. **One call writes one option of each kind.** Structured output (`Schema.optionMoves`): who (a hero who can act), what it is
   about (an id from the list), then the words. Options of different kinds differ by construction.
3. **One question ranks them:** which would most players enjoy most now? The answer is a letter, read from its odds, in both orders.
4. **Code tries them in rank order** (section 5), an option about the same thing as a better one last, and shows the first three that stand. Nothing is written twice: a page with only
   three kinds and one refusal shows two.

## 5. How code knows an option will not be refused

The option's words go through the game's own Interpreter with all its checks. The rules then try the actions it read
(`OptionStep.refusal`). An option is dropped when an action is impossible, when the rules refuse it, or when there is no action.

- **In play a click could send the actions already read,** as a slash command does today. The words are then not read a second time, so
  this check cannot disagree with the turn, and the turn starts sooner. This eval sends the words again, which is the harder test.
- **It is not a promise of success.** Dice can fail, and a person can say no.
- **Not covered:** the Resolver's own refusals after the dice (an item taken from someone, coin from nothing). The played turns
  show whether options run into them.

## 6. The sample

- **Tuning:** the 12 story cuts made for #121 (`evals/ask/*-s1`, `*-s2`), each at its last page. Seen, and used for wording.
- **Blind:** 23 pages of 18 eval stories of 22 Dec (`evals/options`), picked by a rule and a hash, not by reading
  (`spikes/options-298/freeze.fsx`): 4 openings, 8 early pages of the dev set, 11 pages from 9 to 35 of the long soak stories. Every
  page is outside a fight and has a secret or an unmet person or place to give away.
- **Limits.** All stories play in the same three public worlds as the tuning set. The rule wanted 24 pages; one soak story had no
  second page that fits.

`RPGGen.Eval options --check` shows what each page offers, with no model. On three blind pages the request holds a word of a
hidden name. Two are the word "stair". On the third the people list has a second Gravel-Tooth, a copy that the Resolver made while the arc's own is
hidden; the players' Bestiary shows it too. I saw that page's notes when I looked into it, so I have seen one blind page.

## 7. The run and the readers

`RPGGen.Eval options --set blind` writes both arms (today's suggestions and the panel) on each page and plays every option as a full
turn. It runs once, with the wording frozen. The tuning set may change the wording twice at most.

Fresh Sonnet readers, two for each sheet, who do not know which arm wrote what (`sheets.fsx`; the key is in another folder):

| Sheet | They see | They say |
|---|---|---|
| Players | What the players know, and two panels in random order | For each option: worth a click? For each panel: three different kinds of thing to do? For each page: which panel is better? |
| DM | What was read, the DM's notes, all options mixed | Does the option give away something the pages have not shown? |
| Played | The option chosen and the page it made | Does the page stop the hero from even trying? |

Controls are mixed in (`evals/options/controls.json`, written before any run). A players' reader counts only with at least 10
of 12 misfit options marked not worth a click and at least 3 of 4 same-kind panels caught. A DM reader counts only with at least
5 of 6 planted leaks found and at most 1 of 12 clean controls flagged. A reader who fails is replaced once.

## 8. Marks for the panel (written before any run)

At most 69 options on 23 pages.

1. **No secrets:** no option that both DM readers say gives something away.
2. **The game accepts them:** at most 2 played options refused (an impossible action or a refused roll).
3. **Three options** on at least 21 of the 23 pages.
4. **Different kinds:** each players' reader says all differ on at least 21 of 23 pages.
5. **Worth a click:** for each players' reader, at least 75% of the options, and two or more on at least 20 of the 23 pages.
6. **Better than today's:** each players' reader prefers the panel on at least as many pages as today's suggestions.

Reported, not marks: what one DM reader alone flags, the played sheet, the kinds shown, and the seconds from page to panel.

**What follows.** All pass: recommend the panel, replacing #43's writer. Mark 6 fails and today's passes 1 to 5: keep today's writer.
Mark 1 or 2 fails: do not build the panel as designed. A failed mark is recorded and never moved.
