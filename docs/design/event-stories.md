# Does a whole story get to its events more often? (#469 C, `event-given-once.md`)

Written before any run, 25 December. `old` is `v2` at the commit merged into `claude/event-469`; `new` is that branch.
**Not to be run until typed moves move the party** (#435's typed lines): without them the test measures lost moves.

The single-page marks of `new` were missed (told on 24 and 25 of 30, three repeats, the asked lead's place named on 9 of
20). This test does not replace them: a landing must say them to Ryan.

## Stories

`evals/scenarios/event-469-{bell,compass,greyhollow}`: the slow curious player, **36 turns**, seeds 1 and 2, normal
difficulty, eval mode, notebook and chronicle on, no pictures. 6 stories for each build. One story is one GPU job of
about 7 minutes; **about 90 GPU minutes** for both builds.

36 turns, not 24, because by our counts act 1 ended in 0 of 6 long stories at 24 turns (`event-at-place.md` S1) and
unpushed endings are rare (`act-endings.md`). No count says how long an act takes in `new`: acts may still not end.

```
dotnet build src/RPGGen.Eval -o .run/eval-new          # and the old commit into .run/eval-old
<exe> run event-469-bell --seeds 1 --from-seed 1 --difficulty normal --label events-old-bell-1
dotnet fsi spikes/event-stories-469/sheets.fsx .run/events-reading <draw> old=<run>,... new=<run>,...
```

## Marks

Two blind readers for each story (`spikes/event-stories-469/reader.md`, the story file alone). An event counts when both
give it a page. "Goes nowhere" is read as `rehearsal-test.md` steps 3 to 5 say (its `sheets.fsx` takes the old runs by
a fixed suffix: change that line for this test).

| | Mark | Bar |
|---|---|---|
| W1 | Act 1 events that a page shows, per story | `new` at least 1.0 above `old`, and higher in 2 of the 3 worlds |
| W2 | Stories in which act 1's turning point is shown | `new` at least `old`, and at least 2 of 6 |
| W3 | An event told as new a second time, both readers | 0 in `new` |
| W4 | `goes-nowhere`, mean mark 0 to 4 | `new` at most `old` + 0.5 |
| W5 | Failed turns, broken rules | 0 |

- **W1's 1.0:** at a place, a page told the event about 5 times in 30 on `old` and 24 in 30 on `new`. A party that
  reaches two such places in act 1 would then see about 0.3 and 1.6. The spread between stories is not measured, so 6
  stories may show nothing: in that case play 6 more for each build (90 more minutes) before any verdict.
- **W3** is stricter than the single-page result (3 of 30): a repeat in whole stories is read and named.
- **Reported:** places reached (`spikes/rehearsal/stuck.fsx`), the page of each event, the log's count beside the readers' (`counts.tsv`), events that
  the log holds and no reader saw (a missed event's price), turn times.
- W1 missed or W4 broken: the shape stops here, with no tuning on these stories.
