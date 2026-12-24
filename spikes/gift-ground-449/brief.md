# Who has the thing after the page? (#449)

You read pages of a D&D storybook. For each entry you get the heroes, one THING and who had it before the page (or that it is new), the player's words,
the plan of the page and the page itself. Say who has the thing when the page ends. Go by what the text says. The plan and the page count alike; if they
disagree, go by the page and say so in `why`. Do not guess what a program did with it.

For each entry write one line of JSON: {"n":1,"label":"...","who":"...","paid":"yes|no|unclear","words":"...","why":"..."}

label, one of:
- hero: a hero has it at the end: it was given, handed over, bought, taken or picked up. `who`: that hero, or "party" if the text does not say which.
- offered: somebody holds it out or offers it free, and no hero has taken it yet.
- sale: it is for sale or has a price, and is not yet paid for and handed over.
- promised: somebody says a hero will get it later.
- person: somebody who is not a hero has it at the end, and none of the three above fits. `who`: that person.
- lying: it lies or stands in the place, and nobody has it (seen, found, dropped, fixed there).
- untold: neither the plan nor the page speaks of this thing at all. The name may differ a little from the words: "a loaf" is the Rye Loaf.
- unclear.

`paid`: did a hero pay for it on this page? `words`: the few words that decide it, copied. `why`: at most 12 words.
