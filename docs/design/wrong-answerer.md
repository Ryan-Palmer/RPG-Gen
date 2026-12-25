# Nobody answers in place of the one who was asked (#491)

Written and built 25 Dec, in code, with no prompt, schema or model call changed. It follows [people-answer.md](people-answer.md) (#379).

## 1. The fault

Since #379 a page where the party speaks to somebody must have a reply, from a closed list of the people here who can talk. When the one who
was asked is not on that list, the model still has to pick a name or `nobody`, and often picks whoever is standing there. In the night's stories
([night-reading.md](night-reading.md)) that is 5 of 56 replies:

| Story, page | The player's words | Who answered |
|---|---|---|
| bell-eels 10, 11, 12 | "the first clerk we meet", "the lad from the eel stall's family", "him" | Dorotea Pinn, who sells eels |
| bell-fishmarket 12 | "Fenn asks Ysolde why the saints matter to her" | the landlady |
| compass-market 10 | Goody Marl is asked along, and joins the party on that page | The Pale Crew |

The question of #379 ("is somebody here spoken to?") does not catch them: it said YES at 0.94 and 0.99 on two of the eel pages, and NO at 0.88 (0.9 is
needed) in one order for the landlady. The saved replies since 24 December show one more kind: somebody is asked by name, is here, and a bystander
answers (6 of 110 lines).

## 2. The rule

`Core/Rules/Addressed.fs` reads the words after each word of talk ("asks", "tells", "speaks to", "offers"), up to where what is said begins. It decides
only what the words say plainly:

| What the words give | Who may answer |
|---|---|
| The name of somebody here | only them |
| The name of somebody the players know who is elsewhere, or cannot talk | nobody |
| "A guard", "the first clerk", and nobody here has that word in their record | nobody |
| "Him" or "the lad" where all here are known to be women, or the other way about | nobody |
| A hero's name, and nobody else's | nobody, unless the model's question says a clear YES (0.8 in both orders) |
| Anything else: "the guard", "asks what it costs", one plain target beside an unclear one | as before: the model's question decides |

A page that has asked somebody already goes first: the one who said yes or no (#263), or who refused to join (#224), is the only one who may answer. Somebody who
joins is a party member by then, so nobody answers; the request already tells the Resolver what came of it.

**"The guard" stays with the model.** A first version silenced everybody when no record here had the trade. It was wrong too often: the guard meant was
"Captain Vane" or a "Customs Official".

## 3. What the page does instead

With nobody who may answer, the request has no `Reply` and no note about one: it is the request of a page where nobody is spoken to, and of every page
before #379. The page is still written, and the beat still tells what comes of the words:

- **Nobody here by that name or trade.** The Resolver may bring the person in, as it always could, and tell their answer in the beat. They get words of
  their own from the next page. If it does not, the page tells that no such person is about.
- **The person is elsewhere.** They are not in the list of people here, so the page has the party speak and find them gone. Nobody else speaks for them.
- **A hero is asked.** No bystander cuts in. What a hero says is the player's to write.

Whether those pages tell it well is not measured here. A page where the person asked should have been made is #415's.

## 4. The count, with no model

`spikes/wrong-answerer-491/fires.fsx` over the runs since 15 December, 12,120 turn pages outside fights with somebody there who can talk:

- One person or more by name 1,031, nobody 9, a hero 50, left to the model 11,030.
- All 9 "nobody" pages and every different line of the hero pages were read: none of them speaks to somebody here. On one, "the hook bandit" may be the man here under
  another name.
- Of the different lines with a saved reply, 104 were answered by the one the rule names. It takes the reply from somebody else on 18: six where another person was
  named, nine put to a hero, three put to nobody here.
- On the labelled pages of #379 (`20261224-092637-379-spokento`) all 57 lines narrowed to a name do speak to somebody here, and all 9 put to a hero speak to nobody. The
  model's highest YES on those 9 is 0.66 in one order, so none is a clear YES.
- All five of the night's pages are caught: four by the words, the fifth by the join.

These pages were seen while the rule was written, so the counts say that it does what was meant, not how often a new line escapes it. The rule reads the player's words alone: the wrong
answerer comes back when somebody absent is asked for by a plain trade ("the keeper", "the customs officers").
