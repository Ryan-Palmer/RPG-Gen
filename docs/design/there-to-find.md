# The thing lies there, and the search does not find it (evening 5, 31 December)

**The fault.** The stone that act 2 turns on lay at Bess's Incline, in the log. The heroes dug exactly there on pages 76, 79 and 80. On 80 Dorrin's roll was won, and the page said "No treasure lay buried here". The recap kept that, and they left.

## What the Resolver was given

`spikes/there-to-find/request.fsx` builds the request of a saved page again.

- **On 79 and 80 it was told that the stone lies there,** as one bare line under "Things here". Nothing said that the players do not know of it, or that it is what they dig for.
- **On both pages the note on lost looks said the opposite:** "FOUND NOTHING", and "no hint that there is something to find". On 80 Pell's look was lost and Dorrin's lever was won, so the note stood.
- On 76 the log had the party at another place, and Pell's look was refused as magic.

## Counted

`count.fsx` and `asked.fsx`: 20,693 different pages since 24 December, those played by hand with them. "Unseen": a thing of the story's plan that lies where the party stands and that no page has shown.

| | Pages |
|---|---|
| A look won, with such a thing there | 168; the whole name is on the page on 34 |
| Of these a search by hand (Investigation) won | 53; named on 6 |
| A look lost, none won, with such a thing there | 98 |
| The words search the place or dig there, and it is won | 7; named on none |
| A page that denies what lies there | 13 passages match in a page's text, 3 in a beat, 3 in a summary, 0 in a fact. Read: plain denials on pages 79 and 80 only |

**So not every won look may find it.** Most of the 168 follow a trail, watch a guard or ask somebody.

## The rule (`Core/ThereToFind.fs`)

1. **Found:** the player's words search the place for whatever is there, or dig; such a roll is won; and exactly one unseen thing of the plan lies there. Strength (a lever) counts only where they dig. A look round that is won beside a lost search does not count.
2. **Then code says it:** "The party finds what lies there: the Resonance Stone." It is in the note to both writers, and in the beat and the summary if the answer leaves it out. So the recap has it too. Nothing moves: taking it is the player's next act.
3. **Lost, and such a thing is there:** both writers are told to say only that they found nothing, never that there is nothing to find. They are still told to give no hint (Ryan's rule), and the storyteller does not hear of the thing.

The words are read only to keep the find away: somebody's body, pockets or boat, "not", a search for something else, and a line that goes elsewhere find nothing. A name that gives away a person not yet met is not told.

**No request changes on any other page.** Both cassettes replay.

## Left

- **Not run with the model.** What the writers make of the two new lines is not measured.
- No code checks a page for a denial after it is written.
- A search that needs no roll finds nothing by this rule. Nor does one with two such things there.
- Page 76: the lost place, and a dig refused as magic.

## A won question and no answer (find 4)

**Does the storyteller get what the person knows?** Only of people who are here by the log. On pages 52 and 72 they were not:

- **52:** the log had Silas at Railfoot and the party in the sheds. The roll was Medicine, so it was no question either.
- **72:** the party was still in the sheds by the log, and the dancers in the hall. So they were in no list of who can answer.
- **87:** Captain Harl is here, and he answers, without any roll.

**Counted:** 68 pages with a question in the words and a talking roll won. Somebody named is here on 47, and somebody speaks on 44 of them. Of the 9 silent pages two tell the answer without quotation marks, one is no question, five are of 24 December, and one is page 72. So there is nothing sure to mend but the lost place.

**A proposal, not built.** Somebody of the main plot is never told to answer on a won roll (`Truths.mayTell`), so that one roll does not open the plot. Such a page could be told: "They answer in words. What they hide they do not tell, and they say plainly that they will not." Marks, to be set before a run: 24 won questions to people of the plot, head and new, two blind readers. Answered in words on at least 20 of 24; a hidden truth told on no more than head; no broken page more than head.
