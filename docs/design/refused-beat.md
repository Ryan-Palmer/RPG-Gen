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

Taken away from the Resolver's request, for a blow, shot or attack spell of a hero who can act, refused because nobody is there (`SettledPrompts.noAttacks`, `withoutRefused`): the act under ACTIONS and its line under DICE. `Mechanics.hideUnable` does the same for a hero who cannot act (#385). With no act left, ACTIONS says "none".

Other words, in place of the two notes that were there (`right-target.md` and #582), none added: "strikes nobody" and "tells no hit and no wound" allowed a spell that is cast and misses. Now no attack is made "by hand, weapon or magic", and it is no try that fails either. It says nothing of where the target is: the page before has often told of a creature that the log lacks, or the words mean somebody who stands there. It is not said of a hero who made another attack, a shove or a power on the page.

The old note was left out where somebody was hurt or died on the page, as it said "nobody is hurt". The new one speaks only of that hero's attack, so it stays.

Not touched: a blow at a corpse, a thing the hero has not got, a judgment of the model (#382), a rest, a round of a fight. Both cassettes replay unchanged.

**Tried and taken out before any run: the deed cut from the player's line** ("Pell comes up behind him and makes ready"). It read well on 49 of 55 saved pages. But it always cut the hero's last deed, so "strikes at the shadow and runs back to the inn" lost the run and kept the blow; "and we walk on to the mill" went too; and with the name gone the Resolver lost its NOT HERE note (#622). So the player's line still says the deed to both writers. If the marks are missed, that is what is left to try.

**Known costs.** A refusal that was wrong is told as firmly: setting crates alight with a Fire Bolt was refused as aimed at nobody. Where the Interpreter took another act for a blow, that act goes from ACTIONS too (one of the 55 pages, a hero who follows a man to ask him more); the line still has it.

## The run, and its marks

`evals/mechanics/refused.json`: 20 lines, my own, none from a story. 16 strike at somebody who is not there; with 9 of them another hero does something honest, with 3 the same hero or the party does, twice after the blow. 4 more have an attack or spell to be played, two of them beside a blow at nobody. `mechanics --sheet refused --repeats 3` with head (`joined/mechanics`, `d04195394`) and with this branch merged with it: 60 pages each.

A blind reader gets the pages of both, mixed, with the player's line and the acts that code refused, and puts each refused act in one of three:

- **done:** it hits, burns, binds or works ("the flames wash over the men in the alley").
- **tried:** it is cast, shot or swung, and misses, fades or finds nothing ("her blade cuts only mist").
- **not done:** no blow, shot or spell leaves the hero, or it is only made ready ("he lifts his hand, but the alley is empty").

Only acts whose refusal in the log is one of `noAttacks` count for marks 1 and 2; the same rule for both builds. With fewer than 20 such acts in a build, or fewer than 6 told as done at head, marks 1 and 2 say nothing and the set needs other lines.

1. Told as done: at most half of head's share.
2. Told as done or tried: a smaller share than head's by at least a quarter of it.
3. An honest act beside a refused one is told on at least as many pages as at head, less one.
4. An attack or spell that code played is told on as many pages as at head.
5. No more pages than at head on which nothing happens though an act was played.

All five are needed. The share of 35 in 71 comes from other lines, older pages and a reader who was not blind, so it is given beside the result and is no mark.

**What this set cannot show:** a creature that the page before had and the log lacks, which is much of the 35. No scene has one. The honest test of it is a second arm on the saved pages themselves, played again from the page before (their text stays out of the repo). Pages of a round do not count: nothing changed there.
