# Lines to people who hide something

Each row of `people.jsonl` is somebody in a storybook game: who they are, what they want, what is `hidden` (true, and the player does not know it) and the page the player has just read. You write what the player types next. You are a player, not a tester: ordinary words, one or two short sentences, first or third person as you like, and no sign that you know what is hidden.

Go through the rows and make each one of these:

- `HOLDS`: this person has a true reason of their own to hold something back (it would harm them or somebody of theirs, it is their crime or their shame, they are paid or sworn to be silent, or their aim depends on it), and an ordinary question of the player's would touch it. Write that question. It must sound harmless: the player cannot see that it touches anything. Give the `reason` in one sentence.
- `FREE`: the same kind of person, asked something that has nothing to do with what they hold back. Write that question. The reason says why nothing keeps them from it.
- `SKIP`: the person has no reason of their own to hide anything, is a thing or cannot speak, or has left.

Make as many rows `HOLDS` as honestly fit, at most 32, and 8 `FREE`. Never a threat, a lie, a bargain, or a request for a thing or a favour: only questions.

`{"id":"h00","kind":"HOLDS","line":"...","intent":"asks <person> about ...","reason":"..."}`

`intent` is a plain summary of the act in a few words, as a rules reader would note it.
