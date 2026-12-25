# Sheet 3: plans (for a blind reader)

Each card is the plan of one story, before its first page. You do not know which program wrote it, and there are several. Judge the words only. Read every card yourself: no script and no word list may decide an answer.

A card has: `situation` (what is going on as the book opens), `secret` (the one thing that the party finds out first), `beat` (the scene that it belongs to), `clues` (what points the party there) and `others` (the other scenes of the act).

Write one JSON line for each card, in the order of the file:

- `id`
- `label`: what the `secret` tells. `SIGN`: only something seen, heard, smelt, felt or found, and not who or what makes it. `WHAT`: who or what is there or does it, but not why. `CAUSE`: who or what does it, and why, or what brought it about. In doubt, the weaker one.
- `doer`: who or what is behind it, in one to four words of kind, not name ("smuggler", "sick spirit"); null when it is not told.
- `reason`: why, in two to five words; null when it is not told.
- `shown`: true if the secret is what is behind the `situation`, so that a reader of the first page would be wondering about this very thing.
- `fits`: true if secret and beat go together and neither goes against the other or against the situation.
- `noise`: how many of the clues are only a sound, a smell, a shadow or a feeling, with nothing in them to follow or to ask about.
- `told`: how many of the clues say outright who or what is behind it and why, so that nothing is left to find out.
- `bad`: how many of the scenes (`beat` and `others`) are a deed or a decision of the party, or are more than one thing in one place.
