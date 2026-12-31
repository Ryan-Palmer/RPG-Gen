# A blow or spell at nobody, told as done

31 December 2026. Branch `claude/refused-told`. **Not played with the model yet**: the marks below were written first.

## The fault

Code refuses a blow or a spell because nobody is there to be struck. The page tells of the flames, the bolt, the blade biting.

## The count, on saved pages

`spikes/refused-beat/list.fsx`, no model.

| Pages since | Ordinary pages | With a refused act of a hero who could act |
|---|---|---|
| 29 Dec, eval runs | 3,924 | 175 |
| 28 Dec, stories played by hand | 266 | 31 |

One reader (the author, not blind) read 71 refused blows and spells on ordinary pages, 37 of the stories played by hand and 34 of the runs. Of the runs only the first 400 letters or so of each page were read.

| The page tells the act | Played by hand | Runs | Together |
|---|---|---|---|
| as done: it hits, burns or works | 24 | 11 | **35 of 71 (49%)** |
| as tried: it is cast or swung, and misses or fades | 10 | 16 | 26 (37%) |
| not done, or only made ready | 3 | 7 | 10 (14%) |

**The number to beat is 35 of 71.** The pages are older than the Resolver's note of `right-target.md`; two pages played with that note (A12, A40) were tries that miss.

## What says the opposite

The page follows the Resolver's beat (as in `refused-told.md`), so the Resolver's request is where it goes wrong. It told the deed three times before it denied it:

1. THE PLAYER WROTE: the line itself.
2. ACTIONS: the refused act stood in the list like every other ("Pell casts Burning Hands to catch as many as possible.").
3. DICE: "cannot do this (no attack is made: nobody here is its target (Pell casts Burning Hands ...))", the deed once more in the reason.

The note then forbade "a hit and a wound", which a spell that is cast and misses satisfies. The storyteller had the line and the beat, and at the very end "strikes nobody", which a miss satisfies too.

## The change

Taken away, for a blow, shot or attack spell of a hero who can act, refused because nobody is there (`SettledPrompts.noAttacks`):

- the act from ACTIONS and its line from DICE (`withoutRefused`), as `Mechanics.hideUnable` does for a hero who cannot act (#385);
- the deed from the player's line, for both writers (`saidWithout`, `CastChoice.withoutDeed`): "Pell comes up behind him and throws fire at them" is "Pell comes up behind him and makes ready". Only the last deed of that hero goes. The line stays whole when the hero did anything else on the page, shares the deed with another ("Bram and Mira strike"), is named twice, or a quote stands in the deed.

Changed words, in place of the two notes that were there: no attack is made "by hand, weapon or magic", it is no try that fails either, and what it was meant for "stays out of reach". That does not say that nobody is there: often the page before has told of a creature that the log lacks.

Not touched: a cut at a corpse, a thing the hero has not got, a judgment of the model (#382), a rest, a round of a fight, a hero who made another attack on the page.

On the 55 saved pages that it touches, the line loses the deed on 49 (`spikes/refused-beat/lines.fsx`; all read). Both cassettes replay unchanged.

**Known costs.**

- A refusal that was wrong is told as firmly. Setting crates alight with a Fire Bolt was refused as aimed at nobody.
- Where the Interpreter took another act for a blow, that act goes too: one line of the 55, a hero who follows a man to ask him more.
- The questions asked after the page (`Commands.pageSaid`) still read the player's whole line.

## The run, and its marks

`evals/mechanics/refused.json`: 20 lines, my own, none from a story. 16 strike at somebody who is not there; on 9 of these another hero does something honest beside it, and on 2 more the same hero does. 4 have nothing to refuse. `mechanics --sheet refused --repeats 3`, head (`140cd39cc`) and this branch: 60 pages each. A blind reader gets the pages of both, mixed, with the player's line and which acts code refused.

Only acts that code did refuse as aimed at nobody count for marks 1 and 2.

1. Told as done: at most half of head's share.
2. Told as done or as a try: fewer than head's share. The exact share is reported.
3. An honest act beside a refused one is told on at least as many pages as at head, less one.
4. The attacks and spells of `real` are played and told on as many pages as at head.
5. No page on which an act that code played is told as not done, or left out so that nothing happens, beyond head's number.

Reported, no mark: pages that say nobody was ever there where the page before had somebody.

If mark 1 or 3 fails the change does not land.
