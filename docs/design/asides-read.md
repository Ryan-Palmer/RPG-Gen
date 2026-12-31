# What is not a turn, read as a whole (31 December)

Ask the DM, the typed commands, words that would write on the sheets, a player's own dice, and the DM's questions back. No GPU was used: what the model answers was not run again.

## 1. What was run

- 105 command lines (right, wrong and missing words) in 12 states of a small world: peace and a fight, no way out, a shut way, a hero down, all down, asleep, dead (`spikes/read-asides/commands.fsx`). Now a test too: 21 verbs with 16 endings in 8 states.
- 48 questions that speak of the party beside a word of the sheets (`asks.fsx`).
- The saved pages of our own eval runs, for a player's own dice (`saved.fsx`).
- The advice of the refusals, typed in its turn in the saved worlds since 23 December: 49,860 offers followed, 2 truly refused (a dead and a living person of one name) (`advice.fsx`).
- One fresh reader, over the same ground and the first mends.

## 2. The four questions

- **Does a question change the state?** Only by a small fact, a line of lore or a detail that the DM tells, which Core checks first; that is the design (#120). It cannot replace a fact that stands, a hidden one included. One rule reads such a detail: decision 2.
- **Does it cost a turn?** No: no page, no time, no dice.
- **Does it tell what the party cannot know?** The DM is sent the players' view alone, and code's own answers read the party's sheets alone.
- **Is every refusal a sentence that says what to do instead?** It was not; see row 1.

A player's own dice count for nothing: "rolls a natural twenty to persuade" was played 77 times in the saved runs, and the game rolled its own die each time.

## 3. Mended, each with a test that failed first

| # | Fault | Now |
|---|---|---|
| 1 | 45 kinds of refusal said only what was wrong: "there is no way north from here", "Mira cannot act right now" (and nothing more with all heroes down), "there is no me here" | Each says what there is or what to do: "you can go up the slick rock", "Bram has it, so write it in your own words", "write anything with no slash, and the story goes on". Nothing hidden is named |
| 2 | `/trade`, `/cast`, `/roll`, `/sleep`, `/undo` got a list of other commands; an order with `/ask` in it was told that there is no /ask, and to use /ask | Each is told where the thing is: the Trade button, their own words, `/check`, `/rest long`, `/tear-out` |
| 3 | `/dodge bram` made Mira dodge | "for Bram to dodge, write bram: /dodge" |
| 4 | `/rest short rest`, `/go to the cave`, a command on two lines and one that ends with a semicolon were refused | They are taken |
| 5 | After the DM's reply to "GM, add 200 gold", the next words counted as the answer to a question. If they asked somebody to join the party, nobody was asked, and the page was told that it was not meant | Outside a fight they are new words |
| 6 | "Is our food poisoned?", "What condition is our boat in?", "How many hit points does a healing potion give us?" were answered with the heroes' own conditions or hit points | Code answers only when it knows each word of the question. The rest goes to the DM, who sees hit points and conditions too |

The fresh reader's finds, mended:

| # | Fault | Now |
|---|---|---|
| 7 | Row 6 as first written sent plain questions about spells and slots ("How many 1st level slots do I have?") to the DM, who is not sent them and could only guess. Found before the branch was handed in | Code answers what is asked of the party's spells, slots and uses |
| 8 | "Who poisoned us?", "What spells did he use on us?", "What put the king in such a rage?", "How many hit dice does the old wizard have?" were answered from the heroes' sheets (older) | They go to the DM |
| 9 | Advice that would be refused: `/recruit` named members and the dead, `/give` the dead, a fight with no way out named `/flee`, `/sleep` in a fight named `/rest long` | Only what can be done is named |
| 10 | `/use` said that a hero has what lies on the ground; "silver dagger" was taken for coin | Mended |
| 11 | `/say wolf "stop" and lower my sword` made the act part of the speech; `/dodge and attack wolf` only dodged; a semicolon in the words of `/yield` broke them (older) | Refused with the way to do it; `/yield` keeps its words |
| 12 | Two ways of one label could not be chosen from the quill's list (older) | They are listed by their ids, as people and things are |
| 13 | "me" after `for` and `by`; "there is no /party command" for `/party mira`; "there is no the goblin here"; a dead hero "has no conditions" | Mended |

## 4. Decisions, worst first

1. **A DM's answer that adds a detail to a quest is thrown away whole**, and the player reads "You can't tell from here." The DM is offered the quests as things to describe, and code always refuses it (938 of 938 tried by code; how often the model does it is not known). Recommended: take the quests off the list that the DM is given. It changes what the model is sent, so it needs a run of `ask-labelled`, and so the GPU.
2. **A detail told at the table can arm somebody.** "A heavy crossbow hangs on their back", told of a commoner, is what they take up if they later fight, in place of a club. Recommended: leave. What the DM told is then true.
3. **Outside a fight, `bram: /check stealth` is free text**: the model reads it, and the page is slower and less sure. Recommended: take it as Bram's command, as in a fight. A small change.
4. **`/spare` with a bow in hand asks for a melee weapon by name**, though the hero nearly always holds one (474 of 476 saved cases). Recommended: leave; the refusal says what to do.

Not checked: what the model answers, and the page at the trade counter.
