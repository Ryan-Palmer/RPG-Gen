# Can every story be finished? (31 December)

Ryan: "being unable to move on is the fault". `FinishTests` walks a plan through Core's own rules, with no model: after
any of an act's events, in any order, each bad turn is applied, and a party that goes everywhere takes each event the
rules give. `spikes/no-dead-ends/walk.fsx` does the same for saved stories and the player's files.

Bad turns: what the act needs is dead, destroyed, turned enemy and moved, sold or given away, left lying elsewhere, or on a
dead body.

## Found

- **A campaign file's lost big event.** Only the reviser (a model) could give it to somebody else, and it was asked after
  each turn page until it did. Until then the act could not end. Mended: after three turn pages code does it
  (`NewTurn.takenOver`). The event happens at its own place without what is gone, in the file's own words, which may
  still name them: the next page is told those words, so it may show somebody who is dead. The reviser can reword a lost event; code cannot, and the words
  cannot be changed once the event is no longer lost.
- **A needed thing in somebody's hands** holds its event until the party gets it back. It is not lost: they can buy it
  back, ask, take it or loot it. Nothing tells them to, and whether a person parts with it is the model's answer.
  Not mended. Stopping the sale would be a hint that the thing matters.
- **An event that waits for a person** (a campaign file may say so) holds in the same way while they are alive and
  elsewhere, or an enemy: nothing counts them as lost. No file of ours or the player's has one. Not mended.
- Saved plans since 23 December: no dead end among 2,947 with an act in play, with the party getting what others hold.
  About 3 in 100 page lines no longer read and were skipped. An event lost in an act not yet begun waits for that act
  (`NewTurn` runs when it is in play).

## Not walked

- Whether the model says an event happened, lets a person part with a thing, or writes an act's events at all.
- Everybody down, a week's rest, clues all missed, a side quest being served: argued from the code only. Events at a place
  need no clue. A side quest holds the main events while it is served, and is set aside outside safe places.
- Acts whose events are not yet written, and tales and lands, which have no plan until play.
- A thing behind a shut way that only that thing opens. A file's loader refuses it at the start; play could not put it
  there.
