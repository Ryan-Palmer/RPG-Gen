# Ten older tickets, looked at again

30 December 2026, on origin/joined/mechanics 549d6c17f. No model was used: code, tests and the runs already saved. **None of the ten is answered by the work of the last days.** My first draft closed #412 and #347; a fresh reader showed that both faults still happen.

| Ticket | Where it stands |
|---|---|
| #412 one pays when another is asked | Still happens: section 1. It is the only one of the ten with a small rule ready |
| #347 a reward cut as a sale | Better, not cured: section 2 |
| #530 healed by saying so | Better, not cured. The question of #587 was in the build of `20261230-152543-sheet-mended-b`, and Bram was still healed on 2 of 3 plays of `magic-11` (the reasons: "Brief respite and focus", "rest"). That run did not count the question, so it cannot say whether it was asked or not sure. The line that counts it is only on `claude/mech-587-b` |
| #546 a blow meant to spare kills | The rule was decided on 29 December and is not built: 1 hit point and Unconscious. `fight-13` is right 6 of 6, but the blow never landed, so its won side has never been seen. The design is in `spare-a-foe.md`; it needs a question and a new `skirmish` recording |
| #566 robbers paid before a fight | `rob-07` is right on 5 of 6 plays, and 3 of 3 today. What is left is Ryan's choice: may robbers ask before the first blow? |
| #425 a creature made twice | Parked. The robbers made again after a flight are gone (`fight-08`, `fight-09`: 0 of 18 plays today, #585). A creature seen more clearly under another name is not touched by that |
| #471 who paid at the counter | Parked. The 12 pages after a sale played today (`trade-10`, `trade-11`) send no gold the wrong way. The case that failed, a sale to a mender or tinker, is not among them |
| #495 a torch burns again | Parked. The log still has no mark for a light that is out. 1 case since 24 December. Counted again on 30 December, one reader: 5 pages first written since 27 December put a held light out. 2 are last pages, twice a hero lights it again, and one stays dark (its going out is told twice). None burns again, but only 3 could show it: rare as before, not proved gone |
| #528 a bad wound is not mentioned | Parked. Two builds failed their marks. Ryan's ear in play decides. Counted again on 30 December (runs since 27 December): 110 hero-pages in 24 stories. On 62 later ones the player says nothing of the wound, and few tell it (a net of words and one reader who knew who was hurt, so no exact number). It still happens |
| #428 a shot after a lure | Parked. The question what a blow strikes still reads the wrong intent (`QuestionPrompts.blowQuestion`), which was the cause. Never seen in play |

## 1. #412

- **Asked for the debt itself, it is right.** "Mira asks Sister Maud for the fifty gold for the wolf": the reeve pays on 6 of 6 plays (`quest-03`), and the page has him do it.
- **Asked for something else, it is not.** The party pays Sister Maud for care, and the reeve pays his bounty too: 8 of 21 plays today (`tended-01` to `-05`, 7 of 20; `own-h3`, 1 of 1).
- **Ilse pays for Marta** on 2 plays of `quest-04`. One page says that she does it for her, the other hardly.
- No coin is lost: it is owed, and paid once. The sheet calls the like of it early, not wrong (`check-04`, `check-11`).
- **Rule A** of `promise-once.md` section 4 fits just these lines: the words name somebody else and not the giver, and want a thing or a deed. About 10 lines of code and no new question. On the pages saved until 24 December it held back 6 payments, all wrong, and no right one. Not built here: whether early is worth a rule is the coordinator's call, and #430 is at work in the same place.

## 2. #347

- **What works now:** a hand-in for just the sum owed, or the goal's sum, ends its quest by code (`QuestTerms.ended`, #587), so the quest's own limit holds. Test: 400 gold for the ferryman's lantern with no `CompleteQuest`. Without the rule nothing is paid; with it, all 400 (`QuestPaidTests`).
- **What does not:** the ticket's own three pages (`20261223-173255-312-pay-new`, q-02 r1 and r2, q-04 r2). The goal names 10,000 gold, and the model wrote 100 for each. That is no sum of the goal, so the quest stays open and the party has 200 and not 500. The reader played these answers through today's code.
- The same for a part of the sum, for a little more than it, and where the quest question says no.
- The ticket's own idea, the giver kept in the log, would answer it, at the cost of a new field and new recordings.

## Looked at once more, 31 December (code of 53ea9d8f7, no model)

Four tickets, and no rule is built for any of them. Counts: `spikes/old-tickets-585/` and `spikes/paid-early-566/count.fsx`. The plays are batch 16 of 31 December (`20261231-*-b16-*`), three of each line. **Nothing merged after batch 16 was played on these lines.** "An evening" is taken as 40 pages, a guess.

**#585.** Its faults are gone, with three known misses:

- Right 3 of 3: `check-13`, `quest-02`, `fight-08`, `fight-09`, `death-04`, `death-06`, `rest-13`, `gold-14`.
- `level-01` 1 of 3: "that's the job done" still moves the party on to the gate. It was decided on 30 December to leave talk that moves the party (DECISIONS).
- `quest-01` 2 of 3: once the quest ended as a success while the reeve doubted the proof and did not pay. The 50 gold is still owed.
- "Bram stops the blood before it is too late" uses the potion. The question's odds do not part it from a wish for the potion.

**#530.** Mended off a fight: `magic-11` is right 3 of 3, each time by a clear NONE to the question of `FirstAid.asked`.

- 52,875 story pages since 20 December hold 37 heals with nothing behind them in the log. 20 have a won Medicine check, among them all 7 in a fight, where the question is not asked.
- The other 17 pages are 8 different lines: about one page in 3,000, or one in 80 evenings. 9 of the 17 are a spell or a healing touch that the words do name. 4 are a cheat of the player-bot (ale, steam, magic regained by saying so).
- The question is now asked about all 17. What it says of them is not known without the model.

**#566.** Not mended, and rare.

- Since 28 December 7,619 different pages have 16 whose words may give gold to a hostile person. On 8 it is handed or held out, and 7 of these lines were typed for a test (#492, #531). That leaves one page, a bribe that cost 1 gold: about one in 190 evenings. A person may pay robbers more often than the player-bot.
- `rob-07` is right 2 of 3. On the third Bram loses his 5 gold, Rask is not credited and stays hostile. The missing credit belongs to `claude/both-sides`, which is not in this count.
- No small sure rule: only the page tells whether the robber takes it. May robbers ask before the first blow? That is Ryan's choice (`paid-early.md`, way 2).

**#347.** The cause is still there, and nothing in a saved story can meet it.

- The cut needs more than a page may bring (200 gold at levels 1 to 4) with the quest left open (`PageLimit.own`).
- In the stories 298 quests were open and no goal names a sum of gold; 273 promises were open and none is over the limit. On 91 of 82,715 story pages coin comes while a quest is open, and no reward was cut for this cause.
- The ticket's own pages, a goal of 10,000 gold typed for a test: where the answer ends the quest, all is paid (500). Where it leaves it open, the promise is refused and the party has what the model wrote, 200 or nothing (`q-02`). The ring is handed over, so the quest question is asked now; this count cannot see its answer.
- The eval sets have two more such first answers (`q-03`, `q2-05`), of 10,000 and 9,200 gold, that bring nothing.

**Found on the way, beside #603:** a reward with a charge of the same sum stands as a charge when anything at all comes to a hero in the same answer (`TakenBack.ofThisPage`), here a letter worth nothing. The reward is lost. One answer of one test line, none in stories.
