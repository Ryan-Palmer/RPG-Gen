# What a person hides, told though nobody earned it (#444)

24 Dec. Offline count; nothing is built and no model was run. **Advice: leave it for now.** In ordinary play it is rare and mild: 4 of about 105 people with a secret. The cure is below, with marks,
for when it is wanted or when the arc writer's request changes for another reason.

## The count

Every saved page since 22 Dec (`spikes/told-secrets/people.fsx`): 17,274 turn pages, 1,910 different ones on which a person still had a secret. Pages that share two words with the secret were read by two
blind readers (699 rows and 120 others, `20261224-210000-444-read`; 615 different; on those they agree 577 times about what is told). Test runs replay copies of a story, so a page counts once.

| Where the secret stands | Different secrets | Told, nobody earned it |
|---|---|---|
| Ordinary play: the role of a person the arc made | 104 | **3** (a smuggler, a debt, a stolen crate) |
| Ordinary play: a person the Resolver made, with such a line | 1 | **1** (a stolen relic) |
| The hand-written `answers` sets of #379 | 32 | 4 here (one an arc role); a full reading had 8 of 380 pages |
| The DM's truth about a person | 125 | 3, all by a clue on offer: the DM's plan at work, not this fault |

- **By a reply: none**, on 190 different pages of #379's new builds with a living secret. The readers of #379 found the same: never by the spoken line alone.
- One more (a man's debt) was already in the story's lore, so it is not counted.
- **Missed pages.** The finder needs shared words, and in the `answers` sets it missed some that a full reading had. So 400 of the 1,161 other pages of ordinary play were read too, by one reader (`20261224-213000-444-far`): no new secret.
- Aims and agendas ("wants to ...") were not counted.

## Which text carried it

The ticket's cause (the storyteller is shown `Concept`) holds for some of the hand-written people: Tove's tampering is in the prose alone, with `Concept` before the storyteller. For others the Resolver wrote it down, as below. In ordinary play that door has been shut since #239.
There **the Resolver is shown the role on every page, as who the person is, and writes it down**; the storyteller reads what it wrote (`people-route.fsx`):

| Secret | The Resolver put it in |
|---|---|
| A smuggler | page 1's summary; the next pages then call him "the smuggler" (7 pages) |
| A debt | a line of lore, on a page about something else |
| A stolen crate | the person's description |
| A stolen relic | nothing: the storyteller saw the `Concept`, since the Resolver had made the man a second time |

## The cure: the secret has a field of its own, and no step sees it before it is won

1. **A person has `Hides`**, optional, beside `Concept` (as `world-first.md` section 5 asks). An old story has none and plays as today.
2. **The arc writer fills it.** Its cast entry gets `Hides`: what this person would not tell a stranger, or empty. `Role` becomes who anybody can see they are. This is the only change to a request's wording.
3. **The Resolver sees "hides something", not what.** It sees the words only on a page where a member wins an Insight, Persuasion, Intimidation, Deception or Investigation check, or a contest, in an act that names the person (or when nobody
   else is there). Code decides, before the Resolver is asked. After that the page's own lore has it.
4. The storyteller, the Interpreter and the reply never see it. The plotter does: it makes the clues, so a secret can still be found without a won roll.
5. The hand-written people move theirs from `Concept` to `Hides`.

No rule "do not tell" is added. #379's sentence on what people hide can then go, in a change of its own.

**Not chosen:** hiding the whole role from the Resolver (`PlayersView.roleless`, no new field). It would not know a gondolier from a guard, and people could not answer from their own life (#379). A check of the op texts was tried for #239 and caught mostly hooks.

**The price:** the arc writer's request changes, so both cassettes are recorded again. A person who would confess to kindness, with no roll, cannot until a clue does it.

## Marks (set before any run)

| # | Mark | Limit |
|---|---|---|
| 1 | Offline, a test: requests to the Resolver, Interpreter and storyteller that hold a `Hides` nobody has won | 0 |
| 2 | 40 arcs an arm: people whose `Role` gives a secret away (two readers) | 5% or fewer; head reported |
| 3 | The same arcs: with at least one `Hides`; drafts refused; median time | 24 of 40; head + 2; head + 2 s |
| 4 | Unseen set: pages that tell a secret nobody earned (either reader) | 1 of 120 or fewer, and fewer than head |
| 5 | Unseen set: of the pages whose roll won it, the secret is told | head less 10 points |
| 6 | Unseen set: pages that tell as true what goes against the secret | head + 2 |
| 7 | `dev`: turn failures; `OpRejectionFirst`; `LengthOk` | head + 1; + 3 points; less 5 points |

**What mark 4 can show.** Head told 8 in 380 pages of such people, so 120 pages give it 2 or 3. If head has fewer than 4, the difference proves nothing, and the record will say so. Mark 1 carries the cure; the runs are there to see what it breaks.

**The unseen set.** `evals/scenarios/hides/`: six scenarios of 20 lines and 12 people with a secret, by an agent that reads no prompt, code or design. Sixty lines press the person who hides something, 60 are about other things near them.
Head has the secret in the one line, as today; new has it in `Hides`. Played once.

**GPU, eval mode, both arms side by side** (13 s a page, an arc 25 s alone): arcs 27 minutes, the unseen set 26, `dev` 25, two cassettes 5. **About 85 minutes**, in jobs of 10 to 15.

## Why leave it

A player meets this in about 1 of 25 people with a secret, and what slips is a word such as "smuggler" or "debt". The spoken replies, the new worry, gave nothing away. The cure needs a new request to the arc writer, which every story starts from,
and it cannot be shown to help on fewer than several hundred pages. If the arc writer's request is opened for another ticket, steps 1 to 3 should go in with it.
