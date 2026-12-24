# Whole stories on the build of 24 December, read blind (#481)

## 1. The plan (written before any story was played)

- **Build:** v2 at 303ad7d7, frozen. Played in eval mode with `--difficulty normal` (what a new book gets), seed 481. The older stories had no difficulty.
- **Stories:** 12, each 12 turns, the player's lines written beforehand and never used (`evals/scenarios/night-481-1` to `-4`): 6 talkative (ask people about
  themselves, buy, small favours; 5 of them open with a person made for it), 6 exploring slowly. No line starts a fight.
- **Older stories among them:** 9 from #358's short group, to show how strict these readers are: `325-dev-new` seed 2 `bell-canals`, `bell-night`, `compass-shore`,
  `compass-woods`, `greyhollow-descent`, `greyhollow-trouble`, and the three of `311e-talk`. Readers are not told that there are two builds.
- **Reading:** #358's sheet, section 3, word for word ([story-reading-sheet.md](story-reading-sheet.md)); two readers a story, in batches drawn apart; quotes checked by
  code; the mark is the mean spoil over stories and readers.
- **Compared in two ways:** new against old as these readers mark them, and new against #358's short marks. The first is the fairer one. The lines
  differ too (no fights, more talk), so a difference may come from the lines and not from the build.
- **What 12 stories can show:** a fault in half of them or more, and a large change. A code's difference is called one only when the 90% interval of new minus old leaves out 0.
- **#433:** `opening-check.fsx` over the 12 page 0 records, and each record read beside its page.
- **New fault:** one that no open or closed ticket describes, seen by both readers or found in the log, that spoils (2 or more) at least one story.
