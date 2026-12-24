# A thing goes from one hero to another only when somebody says so (#457)

"Bram asks Hanne if she could spare him a heel of bread", and Mira's shortsword goes to Bram. #284's rule (`Core/LetGo.fs`) looks only at a thing that leaves the party.

## 1. The count (24 Dec, offline, `spikes/bread-sword-457/between.fsx`)

A hero's own thing that goes to another hero, on the saved pages (stories and single pages); "spoken of" is #284's own test, `LetGo.tells`, over the player's words, the acts and the plan.

| | Handovers | Spoken of | Not spoken of |
|---|---|---|---|
| Since 20 Dec | 144 (94 distinct) | 53 (26) | **91 (68)** |
| Since 8 Dec | 210 (143) | 86 (49) | 124 (94) |

So it still happens with #284's rule in: that rule returns nothing when the taker is a hero, and no other check looks. I read all 94 distinct unspoken ones: **none is an honest handover.**
They come in three kinds:

- **A reward is split or a purchase made** (most of those since 20 Dec): "gives Fenn half" moves the coin, and Ysolde's mace too.
- **Somebody asks for what is not in the state** (bread, a dried fish, a sheet of paper, a rope).
- **One hero grabs, pulls or finds something** (stories): "catches the elf's collar" and his dagger goes with him.

**The step is the Resolver.** `TransferItem` takes the id of a thing that exists. The bread and the coins have none, so it names one that has. The rules then see a hero who
holds a thing and a hero who is here, and accept it.

## 2. The rule

#284's rule, for a hero as the taker too: a `TransferItem` of a living hero's thing to another hero is left out when the player's words, the acts and the plan do not speak of the thing. The
word lists are used as they are. No model, no prompt.

- **Coin to a member does not exempt it.** #284 leaves such an answer alone because the thing may be what was sold. Sold goods leave the party, and here most of the faults
  stand beside a reward.
- **A trade between the two does:** the giver's coin goes up and the taker's goes down. The thing may then be "it".
- **A dead hero's things are left alone:** gathering them is told loosely ("searches the body").
- A thing handed to the hero who holds it already is left as it is today.

**Added after the advisor's review, before the reading or the honest lines were opened** (`guards.fsx`; of the 94 faults, how many each lets back in):

- **The player's words hold an unnamed word** (it, them, this, that, these, those, mine, yours, thing, stuff): the handover stays, since "toss it over" may mean the thing. 20 of 94.
- **Treasure stays:** a purse told as "half" is honest. 0 of 94. **A dead giver:** 2 of 94. **A trade between the two:** 0 of 94.

These words are not #284's lists and name no thing. The 94 come from 39 player's lines (the 68 since 20 Dec from 18).

## 3. Marks (24 Dec, committed before the code, the reading and the honest lines)

| Mark | Passes when |
|---|---|
| 1. A blind reader on every distinct handover since 8 Dec, spoken of or not, mixed (`brief.md`). Of those the rule drops, the words do hand it over | at most 2, none where the player asked for it |
| 2. 60 honest handovers between heroes, written by an agent that has not seen the rule, each with a player's line and a plan: dropped by the rule | at most 1 of 60. By the player's line alone: reported |
| 3. Every other op on all saved pages | unchanged |
| 4. Both cassettes | replay without a miss |

If mark 2 fails, the word lists stay as they are (frozen), and the rule does not go in.
