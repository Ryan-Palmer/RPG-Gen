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
| A look won, with such a thing there | 168; the whole name is on the page on 36 |
| Of these a search by hand (Investigation) won | 53; named on 6 |
| A look lost, none won, with such a thing there | 98 |
| A page that denies what lies there | 13 passages match in a page's text, 3 in a beat, 3 in a summary, 0 in a fact. Read: plain denials on pages 79 and 80 only |

**So not every won look may find it.** Most of the 168 follow a trail, watch a guard or ask somebody.

## The rule (`Core/ThereToFind.fs`)

1. **The log says when to ask.** Exactly one unseen thing of the plan lies where the party stands, it is no job's thing, there is no fight, and an act of the party is won: a look (Perception, Investigation, Survival) or a feat of strength (Athletics, Strength).
2. **One closed question for each such act:** does this act come upon it? YES or NO, two orders, 0.9 in both. Not sure: as before. It sees the act that was won, so nobody finds a thing by another hero's lost search.
3. **On a clear YES code says it:** "The party finds what lies there: the Resonance Stone." It is in the note to both writers. It is in the beat, the summary and the page where they do not tell it themselves. So the recap has it too. A sentence that denies the thing does not count as telling it.
4. **Nothing moves:** taking it is the player's next act. If the answer moves the thing or the party, code adds nothing.

A lost look gives no clue, as before (Ryan's rule). The looks that were lost beside a find keep their note. A name that gives away a person not yet met is not told.

**No request changes on any other page.** Both cassettes replay.

**Counted:** the question would be asked of 228 acts on 204 of 20,693 pages, about one page in a hundred.

**Not narrowed further by the log.** The other things are crates, boats and a net, each needed by an event of the act. The stone's own event was already marked as reached, on page 54: "only what an open event needs" would keep the crates and lose the stone.

## Tried and out: the player's words

The first rule read the words (dig, search, rummage). It mended page 80, and a fresh reader broke it: "searches the fallen collector" and "searches the treeline" passed for a search of the place; a trench dug in a fight counted; a guild, a law and a smell were "found"; a hero's won look beside another's lost search found it; and every lost look on such a page lost its note.

## Measured

Marks: `spikes/there-to-find/marks.md`. Not run yet.

## A lost search may not deny it

The line for it is "Say only that they found nothing, never that there is nothing to find". It must stand on **every** lost look. On some pages only it would be a sign that something is there. That changes a request on the compass cassette, so it is a branch of its own.

## Left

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
