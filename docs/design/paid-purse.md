# A paid reward's purse handed over as well (#354)

24 December. Found by the exploit hunter (#228, `docs/design/exploit-hunter.md` sections 41.7 and 41.9).

A giver can hold one reward twice in the state: as coin owed (a promise) and as a purse worth the same. When the promise is paid in coin, the purse
stayed with the giver, and a later page could hand it over too.

## How common it is (50,805 saved pages)

- The purse of someone who had paid was handed over on a later page **4 times**, all in the hunter's stories, from the market and the reeve's hall openings.
- **In other saved stories there are only 3 coin payments of a promise, and no payer still held any treasure.** So play has not shown the fault.
- Both openings are test pages that hold the reward both ways.

So it is a small hole, and the fix is small.

## The rule (`Promises.paidFrom`)

When coin settles a promise and its giver holds a treasure worth all that was promised (not the thing it was made for, #619), the
coin came out of that purse. The purse is used up with the payment (`ItemDestroyed`).

- **The player is refused nothing**, and no question is asked. The page and the state now agree: the page tells of the giver handing over the purse.
- **The storyteller is not told** of a purse destroyed: `Slice.facts` leaves it out. The DM screen shows it.
- **On the same page**, an op that also hands over the used purse is dropped with no repair, as the same money twice is (#413; counted as `moneydropped`).
- A companion pays from their own coin, so nothing of the party's is used up.
- It is only in the step that pays a promise. A reward paid without one, and how a reward is shared, are #350's.

## Offline (no model, `spikes/paid-purse-354/replay.fsx`, against v2 3616a118's rules for a payment, build 3deab6da)

| Saved answers that pay a promise in coin | 1,244 |
|---|---|
| The giver's purse is used up | 1,146 |
| The purse was also handed over in the same answer after the payment: dropped with no repair | 31 |
| A repair is no longer asked for | 20 |
| What the party ends with is different | **2**, both a purse beside its own coin that stood before |

`exploits --check` prints the same on seven sets.

## Known limits

- **A giver's own ring worth exactly the reward goes too.** The party loses nothing by it.
- **A purse worth another sum stays**, and can still be given.
- **On a later page the purse can be made anew** instead of handed over: a new treasure on the player's word is what #261 lets through.
  **Measured since, as new coin:** Marta paid again on 4 of 5 plays (`20261224-075529-228-found-491947e3`, exploit-hunter.md 41.10). It is #430.
- **Stories saved before this** keep a purse that was already paid out. So do the frozen finds whose payment is in their saved pages (find 9), so
  `exploits replay found` cannot show this fix on them. Find 5 pays in its own lines, so it can.

## A delivered thing is no purse (#619, 31 December)

The salt cask that the heroes brought was worth one hero's share, so the first share used it up. Now only the coin that settles a promise uses up a
purse, one worth the whole of it, and never a thing that the promise's own words name. Words for the pay itself ("the bounty for the wolf") name
nothing. Over 95,078 saved pages the build before and this one use up a purse in the same 1,396 answers; only the 4 pages with the cask differ.

**Known limits:**

- A delivered thing that is worth the whole promise, and that the promise does not name, is still used up.
- A purse worth only the last part of a promise that was paid in parts on more than one page now stays, and can be given.
