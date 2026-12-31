# Four old small tickets, counted again (31 December)

No code was changed: none of the four has a small, sure mend that is worth it. No model. Ryan's saved stories (238 pages) show none of them; the rest is eval runs.

| Ticket | Still there in today's build? | How often | Why no mend |
|---|---|---|---|
| #425: a creature made a second time | yes, code lets it through | 32 pairs with the same or part of the name in 8,129 pages since 27 December, some of them real second ones; no two were in a fight together | the best rule in code would act about 3 times in 8,800 pages (`known-already.md`) |
| #428: a shot after a lure is a check | not played again: it needs the model, and the step is unchanged | no lure line lost since 24 December, among about 1,745 different lines with an attack. By my reading about 6 other attacks on a creature were lost, mostly at a part of it ("the guard's halberd arm", "the pulsing core") | the rule by name failed on new lines; a question would need a blind set (`blow-at-thing.md`) |
| #471: the line about a deal does not say who paid | yes, the line is the same | 11 pages with a counter deal in 59,268, 6 with a sale by the party; 2 of 40 made-up pages told it wrong | naming the payer failed its unseen set (`trade-1b.md`, section 11) |
| #598: five small faults | yes, by reading the code | see below | see below |

The five of #598:

1. **A hidden thing is not on the trade screen**, and 2. **is sold inside a bag.** No thing was tagged "hidden" in 91,595 saved pages.
3. **A few steps on one measured way take the whole walk.** A walk was made longer on 595 of 3,605 saved moves along one way. In 19 different lines the words neither name the place nor go back. In nearly all of these the answer does take the party there ("We follow the name we learned to the fish market"), so the rule that several ways have would make those right times wrong. "We light a torch and start down the stair" (240 minutes) is the one clear case.
4. **A crossing told by the landing's name.** None of the lines whose walk was made longer has the word "cross".
5. **`/give` with a number.** Nobody typed `/give` in 59,268 pages. No operation splits a pile, so this is a new rule of Core and not a mend. "/give 3 daggers" is refused and gives nothing away.

Scripts: `spikes/known-already-425/count.fsx`, `spikes/foe-or-thing-428/count.fsx`, `spikes/rules-read-582/walks.fsx`.
