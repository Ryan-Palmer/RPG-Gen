# A bug read of the story machinery

30 December 2026. Three readers, code only, each a part: acts, events and clues; notebook, truths, nights and sequels; side jobs, quests and campaign files. A fourth part, how a page's last steps run and how a story is loaded, was read by the session itself. Each find was checked against the code before it was believed. Every mend below has a test that failed before it.

## Mended

| What a player met | Cause | Mend |
|---|---|---|
| They walk in on an event before finding its clues. For the rest of the book pages offer clues to what they have lived through, and the next event's clues never come. **Common:** on 2,543 of 9,235 saved turn pages with a plan since 27 December the notebook held such a lead (replays of one story not taken out). Two readers found it apart | the lead stays an open secret and holds one of two places | a lead whose event is over, or whose act is, is parked for good (`World.parked`). It stays in the log |
| The third act's danger is not in the notebook, nor what its villain wants. 7 of 11 saved stories that ended two acts | the dangers of acts 1 and 2 hold both places: since #339 only an owner's death ends one | the dangers of ended acts take no place (`StoryArc.feed`). They still stand |
| Two events are lost, for example by the death of two people. The reviser mends the first and is never asked about the second. In a campaign file that loses the author's event | the first lost event, once answered, hid the others | each is asked about in its turn (`StoryArc.trigger`) |
| Somebody takes a dead villain's plan over, and nothing of it shows | the stopped danger was left stopped | it goes on under the new owner, who wants the same (`StoryArc.feed`) |
| An event added at an act's end came without the party learning anything (1 of 9 added events) | its lead was blank | such an event is refused (`StoryArc.refusal`) |
| They find the job's thing before they take the job. The asker takes it gladly on the page, and the job never ends | only visits since the job was taken counted, so the person at the place "stood in the way" from afar | nobody stops from afar what the party or the asker has already (`JobVisit.held`) |
| The asker joins the party, dies or leaves, and the town is taken for the job's place: the page tells what lies on a shelf they have never seen | the way home leads to the town, and any way from the place counted | the town where the jobs were dealt never counts (`World.isAtJob`) |
| "Take my lantern too", says the asker, and the pay is never owed | any promise by the asker stood for the pay | only a promise of coin does (`JobPayment`) |
| With a wolf in the party a third of the pay is lost, and a dead hero is given a share | divided among all members | among the living heroes (`JobPaid`) |

The first two change what the Resolver and the plotter read on many pages. Both cassettes replay as they are. No model has played a story with them.

A fresh reader of the mends found one that broke something: when a villain's death also loses two events, the question who takes the villain's plan over waited behind both, eight pages each. It now comes after the first. The reader also counted that the plotter has room for a secret of its own more often (on 621 of 6,453 saved pages, 59 before), so expect some more plan calls.

## Mended after the read (30 December, evening)

| What a player met | Cause | Mend |
|---|---|---|
| Somebody gives or sells them the very thing the story waits for, and nothing opens | the answer made a new one of that name, and the plan waits for the first. #424 took the thing itself only from the dead or the ground | a thing of the plan or of a job is handed over itself (`FoundTwice.instead`, `World.plannedThings`): only by its exact name, by the one who gets the coin, or else the one whom the words name, or the only one there (somebody beside them may give one of their own); never where the player or the new thing's description speaks of a copy; and never by somebody against whom a roll was just lost. The rules judge it as if the answer had written it. Rare: 1 copy on 46,949 saved pages, few of them of a campaign file; and that one has a longer name, so the rule as it is now leaves it. |
| The one with a job joins them, and then the job cannot be taken | only somebody outside the party could offer | a companion's job stays on offer wherever they go, and they pay the others the whole sum as it ends (`JobPaid`). They stand beside every chest the party opens, so coin is their job's only where something shows it (`JobCoin.mayBeOf`): the words speak of pay, something is handed to them, the job's thing comes to them, or it is the very sum of their open job and nothing on the page explains it. Away from where it was told, a job turned down is asked about only when the words mean it (`JobOffer.mayBeTaken`). It does not keep the next town from having its own, nor from telling them (`SideQuests.toSeed`, `JobPayment.isWaitedFor`) |
| A plot step fails twice, and who was met or which event came is never noted | the step was given up whole | the second time code does what it can with no model (`PlotStep.stepAlone`). What is written down for good after a question is left out, so the next page asks again: a town with no jobs, a place that is not safe, an act with no nights, a revision. The end of an act is put to the reviser after a later page (`StoryArc.missedBreak`). On 830 saved pages none of these is lost |
| A job for signed papers, or a chest for somebody else, is over once they have the thing | having it counted for every job (the first mend of this page) | only where bringing it is the whole job (`JobVisit.isFetched`) |
| The plotter may write a secret again that leads nowhere any more | such secrets left its text (the first mend of this page) | it reads the newest six in one line, as over (`Notebook.overSecrets`). Not measured with the model |

**The state that grew** is limited since #594. Four long saved stories were grown to 300 pages, then to page 100 of a second and a third book, with no chronicler's answer ever kept (`spikes/account-size/blown.fsx`): the uncut state reaches 67,300 letters, with a story plan in each book, and no request passes 32,000 (the Resolver's and the Narrator's state 24,100, the plot step 25,600, the chronicler 15,300).

- **The account is saved whole** (#608); only what is sent of it is cut (`Slice.within`, `Slice.withShortAccount`). So a sequel gets all of it.
- **What goes first:** the notes of finished quests, the looks of places left behind, what earlier books told beyond 10,000 letters, most of many facts and every other sentence of this book's old story (since 31 December, `long-stories.md`), the looks of the other places, old lore, the rest of the story, old facts. The third is there because a whole first book would push out the second one's own story.

What is left is quality: past 10,000 letters the old story is thinned and not condensed. A line that asked for a short account failed its test (#608, `chronicle.md`), and no saved account is that long.

## Not mended, worst for a player first

1. **They go in by a back door, and the building is made a second time.** The turning point then waits at the first one: 130 pages in one saved story. With #560.
2. **A long story's account is thinned, not condensed:** #608, `long-stories.md`.
3. **A copy of a planned thing whose own one is hidden, or not there,** still opens nothing. Nor does one with a longer name ("Manifest Ledger" for "The Ledger", the one saved case), or one given or bought where two could be meant. Those get a second one, as before. A companion's pay given early in two parts, and asked for in words that say nothing of pay, is not counted (29 of 15 in all); nor is a gift out of their own purse before the job's end: they have that much less, but the job pays in full. A companion's job turned down stays in the Resolver's note. The rules leave a hidden thing hidden; one that is elsewhere belongs to where its author put it.

## Traced and found right

The end's place first; an act whose people are all killed; an event's person who joins, leaves or dies; two events at one place; a clue whose holder is dead or far off; back to act 1's land and on again; shut ways whose event, act or key is gone; an act or a book that ends around a fight; no page after the last; a stop of the server between a page and its last steps; forks and torn-out pages; nights broken, resumed and slept twice; a job left for 50 pages, handed to the wrong person first, or in another land; two jobs with one end; a sequel with a dead hero, a companion, open jobs and promises; hidden names in lore, pictures' views and Ask the DM. A 205-page story is rebuilt in about 10 ms.

Not traced to the end: chapter titles, cover prompts and voices made ahead, as leaks of a hidden name.
