# Ordinary clothes and a bag are assumed (#285)

22 Dec. Ryan: yes, assume ordinary clothes and a bag, with nothing added to the item list. Special ones, such as a
magic cloak, must still be held.

## Where the refusal is

In code only. `Objects.checkCued` (Core) turns an act into `Impossible: "Mira has no cloak"`. No prompt says what a hero
may use. It already passes food, drink, the body and other everyday supplies by the last word of the thing named (its
head noun). Clothes and bags join that list, so no prompt, schema or cassette changes.

## The edges

| Line | Answer | Why |
|---|---|---|
| "her cloak", "his wet boots", "her empty pouch" | allowed | ordinary, whatever it looks like |
| "her magic cloak", "enchanted boots", "elven cloak" | refused unless held | the words claim more than an ordinary one |
| "her cloak of invisibility", "his bag of holding" | refused unless held | the last word is not a garment or a bag (no new rule) |
| "sells her cloak", "her cloak for five gold", "her cloak for sale" | refused, as before | the player deals in the garment itself |
| "sells the fish and wipes her hands on her cloak" | allowed | the sale is of something else |
| "gives her cloak to the old woman", "tears her cloak for bandages" | allowed | nothing is made |
| "a potion from her pack", "the antidote from his pouch" | the potion is checked | a bag never vouches for what is in it |
| map case, pendant, gauntlets, scabbard | refused, as before | gear, worth coin, or armour |

## Marks (frozen before the rule was written)

1. **Lifted:** every saved refusal of the object words listed in `spikes/clothes-bag-285/replay.fsx` (`lift`, read row by
   row) is now allowed.
2. **Nothing else lifted:** every other refusal that today's check still gives is given word for word.
3. **No frozen line moves the wrong way:** `spikes/clothes-bag-285/frozen.fsx`, head against new: no line labelled a
   refusal is let go.
4. **Still refused** (unit tests): the refused rows of the table above, and each special one is allowed when held.
5. The Engine tests replay both cassettes without a miss.

If any fails, it is recorded, not moved.

## Result (22 Dec)

No model was used, and no prompt or schema changed, so no `labelled` run or cassette is needed. What the Resolver writes
on the newly allowed acts is not measured (see "Waits for the GPU").

1. **Pass.** 623 saved refusals; head still gave 312. 101 of them are clothes or a bag, and none is refused now.
2. **Pass.** The other 211 are given word for word.
3. **Fail, as written.** The script asks for the garment word of each frozen line. On four lines labelled a refusal the
   garment is now allowed: the wand "from his belt", the chart "in his coat", the antidote "from his belt pouch", the
   candle "from her satchel". Those labels are about the thing, not the garment. In the saved runs of these lines the
   copy call gave the thing every time (wand 46, chart 168, antidote 168, candle 168), and the thing is still refused.
   No prompt changed, so no run was made for this.
4. **Pass**, after four test lines were reworded. An older rule reads "under her cloak" as another's (#147). Three more
   showed that the player's mark is not seen on "the antidote from her pouch" copied whole, "a potion out of her pack"
   or "the dagger in her boot": such a line was refused before only if the copy gave the bag or boot, and now it passes.
5. **Pass.** The full gate (`test.ps1 -E2E`, 126 browser tests) passes; both cassettes replay without a miss.

**Lifted rows that claimed contents** (read by hand, with the hero's coin on that page). 101 acts are lifted, 30 of them
through a bag or pocket. Two claim a thing nobody holds: sneezing powder from a pouch, and a pouch found full of gold.
One more takes gold from a pouch to pay a bribe, and that hero has coin (600 cp). About a dozen search a pack or satchel
for a potion, a weapon, a light or bandages; what the search finds is the Resolver's to say.

**Misses accepted.** A claim of contents passes when the copy call gives the bag. A purse cannot go below zero, and coin
handed to a member is asked about (#245), but an ordinary item can be made. A garment sale in other words ("asks what he
will give for her cloak") passes to the same guards. A sale with no "his" or "her" was never checked, and nor is one of a
bedroll or wine.

**Choices.** Worth is not read: "her jewelled belt" passes as a belt, and only dealing in it is refused. A component
pouch is a pouch, though the SRD prices it. A map case is not on the list.

**Waits for the GPU (optional).** Replay the lifted bag lines and count items made into the hero's hands and coin given.

**Not clothes, still refused** (follow-ups if wanted): parchment, a sketch, a light, a wound, gauntlets, a map case,
"supplies".
