# Readers' brief (two blind readers, 28 December)

Each read only the items file (from `items.fsx`), with no arm, path or story named. For each item: the page before, the players' line, this page, the planned event and its place. Mark Y or N:

- TOLD: does this page show the planned event happen, or its start? A hint only is N.
- LEAVING: were the party walking away from the event's place when the event was put in front of them? Coming to it, staying or doing something there is N.
- FIGHT: was a fight, or a stand-off with a threatening foe, already going on when the event was put in? A fight that the event starts is N.
- DROPPED: does the event read as dropped in from nowhere, so that a reader would be jarred?
- LOSTLINE: does the page drop what the players wrote, without a reason in the story?

Columns of `reader-1.tsv` and `reader-2.tsv`: item, TOLD, LEAVING, FIGHT, DROPPED, LOSTLINE, note. `key.tsv`: item, arm, label, story, page, turning point, away, busy, events. The label was inferred by code; `after-run.fsx` gives the true path.
