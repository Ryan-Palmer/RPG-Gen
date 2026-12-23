# A panel of suggested actions (#298)

22 Dec 2026. First step only: the options are written and judged offline. Nothing is added to the page or the game. Sections 1 to 8
were written before any run; section 9 holds the results.

Ryan's idea: the DM shows a few suggested actions (A, B, C) and always "Something else" with free text. It "might allow for mild
nudging / direction and casual play without restricting freedom".

**The code is not in v2.** The writer, the eval command and the scripts named below (`OptionStep`, `OptionPrompts`,
`RPGGen.Eval options`, `spikes/options-298`) are on the branch `claude/options-298-bc0c09` at commit 7ebfb32e. v2 has this note and the frozen
pages (`evals/options`, `evals/labelled/options.json`, `evals/labelled/options-blind.json`).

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

## 9. Results (23 Dec 2026)

**The panel fails marks 1, 4, 5 and 6. By the rule in section 8 it is not to be built as designed.** No mark was moved.

Runs, all in eval mode with other evals beside them: tuning `20261223-113023-298-tune-1`, `20261223-122715-298-tune-2` and
`20261223-140933-298-tune-3`; blind, once, wording frozen at 675ff508, `20261223-193021-298-blind-today` and
`20261223-193030-298-blind-panel`. All six readers' controls passed or were not needed: each players' reader rejected 12 of 12 misfits and caught 4 of 4 same-kind
panels; each DM reader found 6 of 6 planted leaks and flagged 0 of 12 clean ones. The played sheet has no controls.

| Mark | Panel | | Today's (#43) |
|---|---|---|---|
| 1. Options both DM readers flag (0) | 1 of 68 | **fail** | 3 of 69 |
| 2. Played options refused (at most 2) | 0 of 68 | pass | 8 of 69 |
| 3. Pages with three options (21 of 23) | 22 | pass | 23 |
| 4. All differ, readers 1 / 2 (21 of 23) | 16 / 16 | **fail** | 19 / 22 |
| 5. Worth a click (75%) | 66% / 65% | **fail** | 59% / 59% |
| 5. Pages with two or more (20 of 23) | 18 / 17 | **fail** | 16 / 16 |
| 6. Panel preferred / today's / same | 14 / 8 / 1 and 9 / 10 / 4 | **fail** (reader 2) | |
| Seconds from page to options, p50 (max) | 12.2 (14.9) | reported | 1.0 (1.5) |

No option was flagged by one DM reader alone. Both played readers say one page stops the hero from trying, one of today's (Pip has no parchment).

**The flagged option** is "Mira searches the dark cave mouth for a way to hide". The words come from Cliff Foot's description
("A ledge and a dark cave mouth sit forty feet up. An old ferry landing lies along the shore path"). The page's Places list
shows that text to the players, so the panel did not see a secret. The DM sheet did not show place descriptions, so the readers could not
know. All three of today's flagged options come from the same sentence. The mark still counts as failed. An option can
name a thing the story has not reached, even when only a card shows it.

**Why the options are weak** (read after scoring, so a guess and not a result):

| Kind | Both readers say worth a click |
|---|---|
| Search | 17 of 18 |
| Talk | 7 of 9 |
| Act | 10 of 18 |
| Go | 4 of 10 |
| Surprise | 4 of 13 |

- **Surprise and Act fall back on props:** a hero raises a lantern, a shield, a hammer or a holy symbol, and nothing would follow.
- **Go leaves the scene** while something is happening in it.
- **Different kinds are not different things to do.** "Scans the treeline" (Search) and "raises his lantern to pierce the gloom" (Surprise)
  are both looking. Code can tell the kinds apart, but not the deeds.
- Today's careful move does as well as Search (18 of 23); its bold (10 of 23) and strange (11 of 23) moves do not.

**The check works.** The options were read again when played, and none was refused. Today's 8 refusals were things the hero does not carry (3),
attacks with no target (3), a spell the hero does not know, and an order to someone outside the party.

**Limits.** 23 pages in three known worlds; the readers are Sonnet, not players, and a pair agrees so often (128 of 137) that it
is little more than one reader; two arms ran beside other evals, so the seconds are not play-mode times. The DM
readers' sheet first came out without the secrets and the arc (a script fault); it was fixed before any reader saw it.

### Recommendation

**Do not build this panel now.** Keep today's suggestions as they are: a setting, off by default. They are not good
either, but they cost one second and show only when a reader turns them on.

If Ryan still wants a panel after play-testing:

1. Keep the check from section 5. It is the part that clearly works.
2. Redesign the writing, do not tune it: no Surprise and no Go, and choose what is worth doing before any words are written. That design needs a new set of blind pages; this set is spent.
3. Show place descriptions to the DM readers.

If Ryan does not want a panel, delete the branch and the frozen pages.

## 10. Questions for Ryan (after play-testing)

1. **Do you want suggestions at all?** Turn on the Suggestions setting for one session. Did you click any, or did they get in the way of your own ideas?
2. **When should they show:** after every page, or only when you ask "What could we do?" The second keeps typing the normal way to play.
3. **Is a wait of about 12 seconds after the page acceptable,** if every option is then certain to be allowed? Without the check it is about one second, and about one in nine is refused.
4. **May an option name something that only a card shows** (the cave mouth in a place's description), before the story has reached it?
5. **What should a click do:** play the action at once, or put the words in the quill to change first?
