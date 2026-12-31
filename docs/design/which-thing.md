# Which of two like things (#582)

Two faults of the mechanics sheet on batch 16 (`mechanics-sheet.md`, section 9). Counted with `spikes/which-thing-582/count.fsx` on 105,448 saved turns, no model.

## The hero's own thing goes for another's

- `thing-12`: Mira unhooks the lantern from the mill's post, and the answer gives her the one in Bram's hand.
- `quest-14`: Bram gives Joss his stolen lantern back, and the answer hands over Bram's own beside it.

`WhichThing.settle` reads the answer before the other rules, on a page with no fight:

| When | Then |
|---|---|
| A hero's thing goes to another hero, and the words take one like it from a place ("the lantern from the post"). Just one like it is here outside the party, and no op moves it. The words do not name the hero who has the first | The one from that place goes. The rules then judge that, as if the answer had written it |
| A hero's thing goes to somebody beside a like one that a quest has the heroes bring them. The words do not ask for more than one | It stays, and the page is told so |

A place that may be a hero's own (a pack, a belt, the mule) does not count.

On saved play a hero's thing goes to another hero in 29 turns while a like one stays with somebody else. In most the hero's own is right ("Mira hands her rope to Bram"). The rule changes 5 turns, all `thing-12`, and 1 of `quest-14`. No honest turn changes. All six come from the two lines that the rule was made for, so how many other lines it reaches is not known.

Not reached: "the miller's lantern" with no place, a thing broken in place of another's, and many of the 28 turns that move Bram's breastplate though the words speak of coin or a wound. Those have another cause.

## A ware by a longer name

`trade-01`: Mira buys one of the daggers, and the answer makes a "Fine Dagger" or "Steel Dagger". `TypedDeal.pick` knew the whole name or a shorter one, so nobody paid the smith and his stock stayed.

A longer name is now the ware when the shop has just one thing of that kind (the same last word), the key is the same, and the player's words say none of the added words. So "the silvered mace" that a player asks for is still another thing. A number or a "pair" in the name is more than one, and stays as written. The thing gets the ware's own name.

On saved play 12 turns have such a name: 11 are now settled, each the smith's own dagger or longsword. The twelfth is "Lamp Oil", which the player's words name. No other deal changes.

Not played with the model.
