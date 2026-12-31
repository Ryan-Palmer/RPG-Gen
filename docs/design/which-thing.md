# Which of two like things (#582)

Two faults of the mechanics sheet on batch 16 (`mechanics-sheet.md`, section 9). Counted with `spikes/which-thing-582/count.fsx` on 105,498 saved turns, no model.

## The hero's own thing goes for another's: a known miss

- `thing-12`: Mira unhooks the lantern from the mill's post, and the answer gives her the one in Bram's hand (5 saved turns).
- `quest-14`: Bram gives Joss his stolen lantern back, and the answer hands over Bram's own beside it (1).

A rule for each (`WhichThing`, 6c1818e2f) was taken out the same day, before it was live. It changed only turns of these two lines, and an outside reader found honest lines that it broke:

- "Mira takes the rope from the old soldier", who is Bram: she got the guard's rope. "From the old soldier" reads like "from the post".
- The quest's lantern goes back "and take mine", or Bram sells his old one beside it: his own stayed with him, and the coin too.

Each mend would have been one more list of words. A next try needs another way to tell which thing is meant, such as a question to the model with a blind set.

## A ware by a longer name

`trade-01`: Mira buys one of the daggers, and the answer makes a "Fine Dagger" or "Steel Dagger". `TypedDeal.pick` knew the whole name or a shorter one, so nobody paid the smith and his stock stayed.

A longer name is now the ware when all of this holds:

- the shop has just one thing of that kind (the same last word), and the key is the same;
- the player's words say none of the added words, and none of these is a number or a "pair";
- the coin written is just the plain ware's price, and nothing is traded in.

Else the deal stays as the model wrote it. The price was added after the same read: Osric offers an ornate dagger for 40, "I'll take it", and Mira paid 40 for a plain one. The thing gets the ware's own name.

On saved play 12 turns have such a name. 9 are settled, each the smith's own dagger or longsword. Two daggers haggled down to 1 gold and one "Lamp Oil" stay as written.

Not played with the model.
