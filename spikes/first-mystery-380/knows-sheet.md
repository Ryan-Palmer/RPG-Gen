# Sheet 5: who knows it (for a blind reader)

Each card is from the plan of one story, before its first page: `situation` (what is going on as the book opens), `scene`, `truth` (what is really behind the scene), `people` (everyone in the plan, with who they are) and `person` (one of them). On some cards the person was picked at random. Judge the words only. Read every card yourself: no script and no word list may decide an answer.

Write one JSON line for each card, in the order of the file:

- `id`
- `knows`: `DID` if by the truth this person did it, or had it done, or it happened to them. `SAW` if they did not, but the truth, the scene, the situation or who they are gives a plain reason why they saw it or were there. `NEITHER` if you would have to make up the reason. In doubt, `NEITHER`.
- `why`: at most ten words.
- `others`: the names of the OTHER people on the card who, by the same rule, did it or saw it. An empty list if none.
