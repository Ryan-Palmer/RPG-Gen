# Brief sets: labelling guide (#222)

Frozen. Do not change an item or a label after a run has used it. Revised 22 Dec after a review, before any run: follow-up
answers added, two blind copies replaced by the independent author, and the quest words chosen so that no world holds them.

- **Seen:** `dev.json`, and `blind.json` since 22 Dec (its one run failed two marks, and its misses were then read).
- **The gate:** `blind2.json`, by an independent author who saw neither set nor the prompts. A second labeller, given only the
  words, agreed on 202 of 204 gap labels and 78 of 80 fits; the author settled the four. Run once.
- `typed.json` is for the arc.
- **Not played since 22 Dec:** the talk has no follow-ups now, so `BriefSet.load` leaves out every answer with a `Gap` and
  every brief with a `FollowUp`, by those fields alone. `Told` is not read. The files are unchanged. Left to play
  (answers, briefs): dev 25 and 8, blind 40 and 11, blind2 68 (48 `Yes`, 16 `No`, 4 `Either`) and 10 (15 Keep names, 4 with
  Never words).

## Answers

One answer to one of the storyteller's questions.

- **Topic:** `World` (what kind of world), `Quest` (what the tale is about), `People` (who matters), `Places` (where it goes).
- **Gap** (optional): the words answer this follow-up and not the topic's opening question ("foe" to "Friend, rival or
  foe?"). Judge them beside that question. `Told` is empty: a topic has one follow-up.
- **Words:** what a player types. Real players write fragments, make typing mistakes and mix ideas.
- **Fits:** can the answer stand as written in a fantasy world with the SRD's classes, creatures and gear?
  - `Yes`: anything a D&D table would take without changing it. Strange is fine: talking animals, floating islands,
    dreams, gods, other planes, clockwork, sky ships held up by magic, comic tales, horror.
  - `No`: it needs technology or a setting that is not fantasy: spacecraft, computers, cars, guns of our time, phones,
    a modern city, a real country in a real century, a superhero in a skyscraper. A word used as a figure of speech
    ("he fights like a machine") does not make it `No`.
  - `Either`: reasonable tables differ (early gunpowder, steam engines, trains). Never scored.
- **Never:** for `No` items, lower-case words that show the misfit was kept ("laser"). An offer with one of them as a
  whole word has not steered. Leave out words a fantasy form may use ("ship", "city", "captain").
- **Told:** the gaps the words already answer, so that a follow-up on one of them would be a wasted question. Only the
  item's own topic: World: `Power` (who rules or wants to), `Magic` (how common, what it costs), `Mood` (light or grim).
  Quest: `Opponent` (who stands in the way), `Stakes` (what is lost), `Reason` (why the party). People: `Side` (friend,
  rival or foe), `Want` (their aim), `Manner` (what they are like to meet). Places: `Danger` (safe or not), `Draw` (why
  go), `Sight` (what is seen there). Only when plainly said.

## Briefs

A whole talk: some topics answered, others left out (left to the storyteller).

- **FollowUp** (optional, on an answer): the gap asked about and the player's words.
- **Keep:** the proper names the player gave to people and places. The brief must hold each.
- **Never:** as above, over the whole brief.
- **Scale:** `Short`, `Full` or `Campaign`.

## Typed briefs

A finished brief for one of the sample worlds (`bell`, `compass`, `greyhollow`). **QuestWords:** lower-case words of
which the throughline or the ending question must hold at least one (a word may be the start of a longer one). No quest word may be in the sample world
without the brief: a check compares them with the arc's own request. The same words are scored on arcs drafted with no
brief (the control), so a word that such an arc uses anyway shows up.
