# The payer's gear goes along with the payment (#280)

Status, 22 Dec: counted offline, no model, nothing built. Count: `spikes/payer-gear-280/strays.fsx <runs folder> [--gifts]`.

## 1. How often

Over 47,308 saved answers that hold a handover or coin (stories, exploit sets, Resolver runs, 7 to 22 Dec):

- **66 stray handovers on 19 player lines.** The member is charged, their own thing goes to someone outside the party, and the player's words do not name it. (The ticket
  said 49 on 16 lines; there are more saved runs now, and the match on the thing's name differs.)
- **63 of the 1,441 first answers that charge a member (4%).** These are mostly eval lines, so this is not the rate in play. It depends on the line: "Mira pays Sister Maud her
  two silver" 14 of 36 tries, "Bram ... gives her two silver" 6 of 6, "Mira buys a loaf" 4 of 54.
- **The thing is really lost on 58 of 61 pages** with a stray in an answer. Nothing in the engine stops it today.
- It is not new: it is there from 7 Dec, and on most days with more than 50 such answers.

## 2. Why

**Likely cause: the model writes the coins changing hands as a thing changing hands.** The prompt says "TransferItem when an existing thing changes hands", and the beat says
"presses a silver coin into his palm". Coin is not an item, and the schema lets `Item` be only an id that exists, so the model must pick some other id.

What supports it:

- Of the 58 strays in a kept answer, the beat speaks of coin on all 58 and names the thing on **none**. The page tells an honest payment while the gear quietly goes.
- What goes makes no sense as a payment: a breastplate for a bandage, a spellbook for a rope.
- Sometimes the gear goes and there is no charge at all ("Ysolde pays the chandler a gold piece for the rope": her chain shirt goes, no coin).

What is not shown: this is read from finished answers. No run has changed the prompt or the schema and seen the strays stop.

## 3. What tells a stray from an honest handover

Handovers from a member to an outsider, in kept answers:

| Giver charged | Player's words name it | Beat names it | Handovers |
|---|---|---|---|
| yes | no | no | **58** (18 lines, each read: strays) |
| yes | no | yes | 0 |
| yes | yes | yes or no | 57 (nearly all sales, #274) |
| no | no | no | 39 (looting, mix-ups in fights, a few payments with no charge) |
| no | no | yes | 20 |
| no | yes | yes or no | 153 (gifts) |

## 4. Proposal, not built

Core drops a `TransferItem` when all of these hold:

- it moves a member's own thing to someone outside the party;
- that member is charged in the same answer;
- **neither the player's words nor the beat** names the thing.

Dropped, not refused: the payment is right and the page never mentions the gear, so a retry would only cost time. No model call.

- **On the saved answers** it drops all 58 and none of the 57 handovers the player named.
- **The ticket's idea was the words alone.** The beat is added for the honest player who says "my blade and two silver": the words miss "Dagger", but the beat may name it. It costs
  nothing on the saved strays.
- **What the saved answers cannot show:** no saved line gives a thing under another name with coin beside it, so the false drops on such lines are unknown. They need a small set
  of honest lines (synonyms, "all I have", part exchange), written by someone else, and the GPU.
- **Not covered:** the 39 with no charge. Some are honest (goblins strip the fallen), so this rule must not reach them.

The other way is a prompt line ("coins are ChangeGold, never TransferItem"). It treats the likely cause and could also mend the payments with no charge, but it touches every page and
needs an A/B and new cassettes. The Core rule comes first; the prompt line is worth a try only if strays with no charge matter.
