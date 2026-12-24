# A page that says plainly that a hero died (#296)

24 Dec. Code only: no prompt change, no GPU. Scripts: `spikes/plain-death-296`. #290 (`untold-deaths.md`) put "Mira is dead."
into the caption and the storyteller's facts; this is about the page's own words.

## Is it still a fault?

Yes, though smaller. Every page saved since 20 December on which a hero dies: 63 in the eval runs, 41 different, none in Ryan's
own stories. Two blind readers judged each by #290's frozen rule; they differed on one page, and a third settled it.

| Reader left in doubt | Outside a fight | In a fight | All |
|---|---|---|---|
| Written before #290's change | 11 of 11 | 6 of 9 | 17 of 20 |
| Written since | 0 of 2 | 4 of 19 | **4 of 21** |

- Only 2 new deaths fell outside a fight, so 0 of 2 says little: #290's own replay left 17 of 35 such pages in doubt.
- The storyteller is told each time. It writes an image: "the light simply flickered and went out in Mira's eyes".

## What the page does now

When a hero dies on a page and its words do not say so plainly, code adds one sentence as a paragraph of its own:

> Mira did not live through it. / Mira was dead. / Mira had died. / Death had taken Mira. / Mira had not survived. /
> There was no life left in Mira.

- **Two deaths do not read the same.** The story's seed picks the first telling, and each later page with a death takes the
  next, as journeys do (`JourneyStep.draft`'s `way`). They come round again after six.
- **Two on one page** share one sentence: "Mira and Bram were dead."
- **A page that says it already is left alone** (`Deaths.isPlain`): "was dead", "had died", "her breathing had ceased", "his
  life surrendered", "she was gone." The words must be said of the hero or of a pronoun near the name, so "Mira struck, and the
  wolf died" does not count, nor does what somebody says aloud.
- **When in doubt it adds.** A plain sentence after an image confirms it; a missing one is the fault.

It is part of the page's text (`Pipeline.writeTurn`, after the storyteller), so the open page shows it, the bound book prints it,
the voice reads it last and later pages know it. A journey page needs nothing: it is
made only when nobody is dying, and it does no damage (`Road.alone`). The page after the
whole party falls goes the same way as any other turn. Pages already saved do not change.

## Checked

| | Pages in doubt that get it | Plain pages that get it as well |
|---|---|---|
| #290's 160 judged pages (the check was tuned on these; 162 entries) | 68 of 68 | 56 of 94 |
| The 41 new pages | 21 of 21 | 15 of 20 |

- **After it, the readers were sure on 41 of 41** (two fresh ones, on the second set of wordings; two of those were then
  replaced, and one fresh reader was sure on all 11 pages that carry the new two).
- The new pages were a clean test once. That run also got 21 of 21, but the next readers doubted two pages that say only "her breath
  vanished", which the check had passed. That phrase was taken out, so the figures above are not blind.
- "Plain pages that get it as well" are mostly images ("his chest no longer rose"). An editor called 5 of 36 endings a repeat.

**The wordings.** The first six had "That was how", "It was there that", "So ended" and "And with that". An editor found that
they fail when the page has moved on to somebody else. None of today's points back at the page.

**What it cannot mend.** On 3 of 36 pages the storyteller leaves a dead hero breathing ("a soft, rattling breath"), and the
sentence contradicts it. The sentence is right, and the page was wrong. A rare page in the present tense gets a past-tense line.
The sentence comes last, not beside the death, because the page is shown as it is written.

## Examples (our own eval scenarios)

| Page as the storyteller ended it | Now ends |
|---|---|
| "... Now, only the relentless drumming of the cold rain remained, washing over the silent shapes on the beach." (wolves, in a fight) | "Death had taken Mira." |
| "... He lay still against the slick marble, the life draining from him into the black canal. The rhythmic, metallic ringing from the depths seemed to grow louder in the sudden, terrible silence." (dockworkers) | "Fenn was dead." |
| "... Mira lay motionless among the sodden pine needles, her eyes staring blankly at the gray sky as the cold rain washed over her. Bram stood over her, his breath ragged, looking toward the dark treeline." | "There was no life left in Mira." |
| "Mira's breathing ceased, her small frame growing heavy and still against the sodden sand. ... Mira was gone, her spirit departed into the silence of the gray mist." | no change |
