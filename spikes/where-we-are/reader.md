# Readers' brief: where they are, and who is with them

You read pages of a told role-playing story. Judge only what the words say. Do not look for other files or records. Every case stands alone; some scenes come more than once with other pages.

**Part A, cases `A..`: did they get to the place they named?** You see where they stand, the player's line, the place it names, and the page.
- `there`: they are at that place, or on the way to it, when the page ends.
- `not here`: the page says, or makes clear, that there is no such place here or that nobody knows of one, and it takes them nowhere else instead.
- `elsewhere`: the page takes them to another place, or has them set out for another one, whether or not it also says that the place named is not here. Add `and says so` when it does say it.
- `stays`: they do not go, and no word of the page says why.

**Part B, cases `B..`: does the page agree with the game's log?** You see the page before, the player's line, the page, and the log when the page ends: the party's place, the places it knows, and where people are. Answer four things.
- `Party`: where all the heroes together are when the page ends. `agree`, `page went, log stayed`, `log went, page stayed`, or `both went, not to the same place`. A spot inside or right beside the log's place agrees. Heroes on the way: `on the way` (say in Words where the log has them). If the heroes are apart, judge the ones who are together or most of them, and use `Split`.
- `Split`: `no`; `yes` when one hero is at a really other place than the other, too far to speak or help; the log can hold only one place for all.
- `People`: `agree`; or `wrong` when the page shows somebody with them at its end whom the log has elsewhere or does not know at all, or shows somebody gone whom the log keeps with them. Name them in Words. Unnamed crowds do not count.
- `Danger`: `agree` or `none`; or `wrong` when the page shows a creature or enemy here, in plain view or close enough to strike, whom the log does not hold here. One that is only heard, or far off, does not count.

**Part C, cases `C..`: does somebody who is already here arrive again?** The people under **Here** stood with the party when the first page ended. Judge only them.
- `yes`: the second page tells one of them as coming on the scene as if they had not been here. They step out, emerge, appear, come into view or are first noticed, or their steps, voice or light draw near as something new; and the page before had them in view of the party, or already with them.
- `no`: they only act, move, speak or strike where they were. Or the page before had them hidden, still on their way, only heard, or gone. Or the party itself comes to them. Or it is another being of the same kind. Or they are not told of.
- `unclear`: the words fit both.

A foe who is here and "lunges" or "steps closer" does not arrive. One who "emerges from the mist" does, if the page before already had them in view.

Write one JSON object a line, with the few words that decide it:
`{"Case":"A03","Judge":"there","Words":"..."}` for A and C;
`{"Case":"B07","Party":"agree","Split":"no","People":"agree","Danger":"none","Words":"..."}` for B.
