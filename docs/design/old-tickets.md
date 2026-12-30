# Ten older tickets, looked at again

30 December 2026, on origin/joined/mechanics 549d6c17f. No model was used: code, tests and the runs already saved.

| Ticket | Now | Why |
|---|---|---|
| #412 one pays what another promised | **closed** | Section 1 |
| #347 a reward cut as a sale | **closed** | Section 2 |
| #530 healed by saying so | open | Better, not cured. The question of #587 was in the build of `20261230-152543-sheet-mended-b`, and Bram was still healed on 2 of 3 plays of `magic-11` (the reasons: "Brief respite and focus", "rest"). That run did not count the question, so it cannot say whether it was asked or not sure. The count is there now: the next pass of the sheet tells |
| #546 a blow meant to spare kills | open | The rule was decided on 29 December and is not built: 1 hit point and Unconscious. `fight-13` is right 6 of 6, but the blow never landed, so its won side has never been seen. The design is in `spare-a-foe.md`; it needs a question and a new `skirmish` recording |
| #566 robbers paid before a fight | open | `rob-07` is right on 5 of 6 plays, and 3 of 3 today. What is left is Ryan's choice: may robbers ask before the first blow? |
| #425 a creature made twice | open, parked | The robbers made again after a flight are gone (`fight-08`, `fight-09`: 0 of 18 plays today, #585). A creature seen more clearly under another name is not touched by any of this |
| #471 who paid at the counter | open, parked | The 12 pages after a sale played today (`trade-10`, `trade-11`) send no gold the wrong way, and the log is right on all. The case that failed, a sale to a mender or tinker, is not among them |
| #495 a torch burns again | open, parked | Nothing has changed: the log still has no mark for a light that is out. 1 case since 24 December |
| #528 a bad wound is not mentioned | open, parked | Two builds failed their marks. Ryan's ear in play decides |
| #428 a shot after a lure | open, parked | The question what a blow strikes still reads the wrong intent (`QuestionPrompts.blowQuestion`), which was the cause. Never seen in play |

## 1. #412

- **Who pays:** `PayPromise` takes the coin from the one who promised, and from nobody else.
- **What the page tells:** "Mira asks Sister Maud for the fifty gold for the wolf" was paid by the reeve on 6 of 6 plays (`quest-03`). On all six the page has him do it, and mostly Maud says that it is not her coin. The ticket's harm was a payment that no page showed.
- **For somebody else:** Ilse handed Fenn the widow's twenty gold on 2 plays (`quest-04`), and said on one that it is Marta's. The ticket allows that.
- **Left:** the one who owes may pay before they are asked (`check-04`: Mira only warms her hands, 10 plays). The sheet calls that early, not wrong.

## 2. #347

- A plain hand-in for just the reward now ends its quest by code (`QuestTerms.ended`, #587), so the quest's own limit holds and not the page's.
- **Test:** 400 gold for the ferryman's lantern, with no `CompleteQuest` in the answer. Without the rule nothing is paid; with it, all 400 (`QuestPaidTests`).
- A quest's thing given to somebody who owes the party, or whose quest asks for it, was already no sale (`Sales.awaited`).
- **Not covered, on purpose:** a sum that is neither owed nor in the quest's goal still has the page's limit. Nothing in the log says that it is the reward.
