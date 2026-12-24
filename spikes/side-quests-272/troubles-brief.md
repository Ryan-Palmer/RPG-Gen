# Writing brief: what lies behind a place (#272)

An illustrated storybook is written by playing D&D. The player is an adult who explores slowly: they like to go to places, meet people and find that something is going on.
In a town somebody asks the party for help, and names a place. You get that place: something to see there, and something odd to ask about. You write what lies behind the odd thing, and who in the town it touches.

**A good row makes the player want to go, and pays them when they get there.** What the asker says is enough to be curious about. What is really so is better than what the player will have guessed.
It is a state of things, not a story: nothing says what will happen, what the party does, or how it ends. Two people there want different things, and the party arrives in the middle.

## The fields (F#, `Trouble` in `src/RPGGen.Core/data/Tables/Rows.fs`)

- `Place`: the place's name, copied. `Title`: two to five words, that hide nothing.
- `Asker`: somebody **in the town**, who loses something by this trouble. Their work or look, and pronouns. Not a person who is only curious. If nobody in a town would plainly care, the place gets no row: say so.
- `Why`: what it costs them, in one or two sentences that a stranger would feel. A sum, a roof, a horse, a name. It is what they believe, and they are sure of it.
- `Goal`: what to do, where (`{place}`), and when it is done. One or two sentences.
- `End`: `Thing` (a thing is in somebody's hands), `Person` (somebody agrees, comes along or lets go), `Place` (something there is changed), `Answer` (the asker is told something). At most one row in three is `Answer`. An end is something one can see.
- `Thing`: only if the goal or the truth needs one: a noun phrase, and where it is (`Place`, `First` the first person has it, `Party` the party carries it there).
- `First`, `Second`: two people at the place, with their work, pronouns and what each wants there. What they want cannot both be had. Neither is a villain.
- `Really`: what is so. One to three sentences. **It must be worth finding:** it turns what the player thought, and it gives them a real choice about what to do or say. It comes from love, pride, shame, thrift, a joke, a mistake or a law, not from a plot.
- `Shown`: one thing at the place that a person who looks would see, and that gives the truth away. A thing one could draw.
- `Pay`: `Unpaid`, `Small`, `Fair` or `Rich`, by what the asker can afford.

Slots: `{asker}`, `{first}`, `{second}` for the people's names, `{place}` for the place. Use names, or the pronouns you gave them. In `Why` and `Goal` use `{first}` and `{second}` only if the asker knows them.

## Never

- A hint in `Title`, `Why` or `Goal` that the asker may be wrong or that there is more to it. Nothing there may say what only `Really` or `Shown` may say.
- A clock, a deadline, hurry, or anybody who comes after the party. All of it can wait for ever.
- The same secret or the same end as another row. If two rows can be told as "X did it out of love" or "X promised not to tell", change one.
- Stock: a missing heir, a secret noble, smugglers, a cult, a ghost, a murder, a curse, a villain behind it all. No magic and no gods.
- Harm to children, cruelty for show, sexual matters.
- Mood words ("eerie", "mysterious", "ancient"). A dash as punctuation, a semicolon. British spelling. `Why` and `Goal` at most 45 words each, `Really` at most 60, the rest at most 30.

## Ten examples

The first ten rows of `src/RPGGen.Core/data/Tables/Troubles.fs`.
