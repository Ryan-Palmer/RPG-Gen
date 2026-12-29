# Where does this event happen?

For a reader who has not seen `unseen-labels.jsonl` or section 3b of `docs/design/map-acts-build.md`. Please do not open them first.

`unseen-events.jsonl` has one planned event of a story on each line. The party is now in the land `Now`. The lands under `LeftBehind` are days of walking away. What each land has is in `src/RPGGen.Engine/Lands.fs`.

Give each event one word, and a short reason where it is not OWN:

- **OWN**: all that happens in it happens in the land `Now`. It may name a land left behind as past, as a reason, as somebody's home, as what is at stake, or as where something here has come from.
- **U1**: its own action stands in a land left behind, so that the party cannot be there, even if the sentence begins with "At" and a place of the land `Now`.
- **U2**: it happens in the land `Now`, and the sentence also tells something that happens in a land left behind at the same moment.
- **DOUBT**: the words do not settle it.
