# People whom no page has named

31 December 2026, for the play test (#582). Read together with `people-read.md`, whose open points 7, 4, 2 and 6 it settles.

## 1. The fault

A page said "a hooded man steps out", and the people's page said "Silas" at once: the state gives everybody a name when they are made. The player then knew what the heroes did not.

Counted over the eval runs since 20 December (`spikes/unnamed-582/strangers.fsx`, no model): of 6,193 people met outside the party, 237 (4%) stood on a page that had not named them, and 142 of those were named on a later page. Two in three stay unnamed for three pages or fewer.

## 2. The rule (`Core/Strangers.fs`)

- Somebody whom the party has met is a stranger until words that the players read name them: a page's text or an answer at the table, from the first page that shows them on. The player's own words count up to the page that makes the person ("I look for my brother Tomas"). A name typed later is a guess, and confirms nothing.
- A name told before they were met does not say who this is: "Find Silas" stays as written, and the man at the gate is "the gaunt man in a wool coat" until somebody calls him Silas.
- The storyteller often names somebody a page or two before the state has them ("a man named Oryn was on his knees"). Told in its own words, not in a speech, at the place where they first stand, that counts.
- They are called by their look, cut short by code. Two alike are "the gaunt man" and "the second gaunt man". Nothing left to go by: "the stranger".
- A trade is not a secret: "Guard" and "Silken Knot Lookout" are shown as they are, and so is "Landlady" once a page has "the stout landlady". "Silas the Smuggler" has a name to tell.
- It is applied where the server hands something to the player: people's page, quests, journal, counter, party, fight list, map, commands, dice, notes of refusals, summaries and the picture's words. Commands find them by the look, for `Commands.ofInput` reads the same renamed world.
- The storyteller's prompts and the saved log keep the true name, also when a command was typed with the look (`Strangers.named`), so no cassette changed. The replies to a question to the DM and the suggested moves get the look in place of the name, in the same wording; a stranger is not among those whom an answer to a question may describe, for their id holds the name. What the model makes of that has not been measured.

Checked by `StrangersTests` (five of the first seven fail with the rule off) and by `leaks.fsx`, which looks for each hidden name in all that the book would have sent on every page of the saved runs.

## 3. Known limits

- The names inside identifiers (`old-harl-2`) and portrait addresses are not hidden: they are not shown, but a look at the page's source finds them.
- Typed prose, and a suggested move, may say "ask the second hooded man". The Interpreter reads the looks, but not that order, and must guess. Not measured.
- "Tom Butcher" is shown by name: the last word is a trade.
- Somebody of whom only the player's own brief told, and whom the first page did not name, is a stranger until a page names them.
- The state sometimes makes a second Oryn at another place while the first is known. The second is shown by his look until a page names him there.
- With three alike, "the second" becomes "the first" when the first one is named.
- Somebody whom the plot made and no page has named is not on the people's page at all, as before.
- The DM screen shows the true names. It is the DM's.

## 4. The other open points

- **A plain no** to a deed or a reward gives way only when that person was talked round on the page (Persuasion, Deception, Intimidation, Performance or Charisma), or somebody whom the roll does not name. A won look does not, nor a merchant charmed beside the guard. Nobody is asked at whom a roll is aimed, so on the page of the no it now nearly always stands. No to a thing still gives way to any won roll, since a thing can be found or taken.
- **Experience for a foe that calms down:** where a roll to talk somebody round was lost, a won look on the same page earns nothing. The foes of a danger that code sends off are paid for as before.
- **Somebody asleep:** nothing built. Whoever the state has as Unconscious already answers nobody, trades nothing and joins nobody. In the saved runs since 15 December nobody was tagged "asleep". Of the four tagged "unconscious", one was dead, two were able to act by the state, and one had the condition, woke from it and kept the tag. A rule on tags would have silenced that person for good.

## 5. A false name found out (design only)

1. Today a name never changes: no event renames anybody, so "Silas" who proves to be Captain Vane stays Silas everywhere.
2. The state gets one more field on a person, `Alias: string option`: the name that they go by. `Name` stays the true one, known to the storyteller and the plot.
3. Only the plan or a campaign file sets it, when the person is made. The Resolver may not: it would call every unnamed person a liar.
4. `Strangers` already swaps a name at the server's edge. A person with an alias is shown by it once a page has told the alias, by their look until then.
5. They are found out when a page's text has their true name while they are present, or when an answer at the table tells it: the same reading that ends a stranger today, so no new question to the model.
6. From then on they show as "Captain Vane, who called himself Silas". Old pages and the journal stay as they were written.
7. The player may type either name, before and after: the alias finds the person, and the true name does only once it is told.
8. The storyteller must be told "goes by Silas; the party does not know that he is Vane" in the slice. That is a prompt change, and the risk: the model may tell the truth at once.
9. So first measure that: ten saved scenes with an alias added, and count the pages that let the true name slip. More than one in ten, and it is not worth building.
10. Leave out disguises met twice, two people sharing one name, and a false name that the party's own heroes give.
