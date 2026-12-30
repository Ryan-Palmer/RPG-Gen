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

## Not mended, worst for a player first

1. **A long story's state grows without a ceiling, until a turn may fail for good.** When the chronicler's answer is too long, code writes the last account and every summary since (#269), and the next answer is longer still: 1,366 characters on page 39 of one saved story, 8,515 on page 95. A sequel takes the whole account with it, so book 3 begins with more. The request is the same when it is tried again. By estimate, not by a run, the Resolver's answer no longer fits near page 150 of such a story, or some 20 pages into a third book. `chronicle.md` has the open question and two designs; it did not see this end. **Its own ticket, before Ryan plays a second book.**
2. **They go in by a back door, and the building is made a second time.** The turning point then waits at the first one: 130 pages in one saved story. #560 takes "X Interior" for X only next door to it. Two or three steps would do, counted on saved places first.
3. **Campaign: a copy of a needed thing opens nothing.** A living person hands it over, and the Resolver makes a new one with the same name. The pack shows it, and the event waits for the real one. `found-twice.md` leaves living persons out on purpose, and did not see this. How often is not known.
4. **An asker who joins before the party says yes takes the job off offer** until they part. Read in the code, not played.
5. **A plot step that fails twice running** is given up, and with it what its page did for the plan (who was met, an event reached). Both the step and its second try must fail. Read, not played.

## Traced and found right

The end's place first; an act whose people are all killed; an event's person who joins, leaves or dies; two events at one place; a clue whose holder is dead or far off; back to act 1's land and on again; shut ways whose event, act or key is gone; an act or a book that ends around a fight; no page after the last; a stop of the server between a page and its last steps; forks and torn-out pages; nights broken, resumed and slept twice; a job left for 50 pages, handed to the wrong person first, or in another land; two jobs with one end; a sequel with a dead hero, a companion, open jobs and promises; hidden names in lore, pictures' views and Ask the DM. A 205-page story is rebuilt in about 10 ms.

Not traced to the end: chapter titles, cover prompts and voices made ahead, as leaks of a hidden name.
