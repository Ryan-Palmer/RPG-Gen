# A cold night: a warning first, then a level of Exhaustion (#438)

**Not built.** Ryan, 24 December 2026, asked if a freezing night may leave a hero worse off after a warning: "No, feeling only". A rest never leaves a hero worse off; a page may say that a hero is cold, and nothing follows.

24 December 2026. Design only: no code, no model, no GPU. Ryan's idea. Counts: `spikes/cold-438/rests.fsx`, saved eval stories.

## 1. In short

- The rule looks only when the party lies down for a **long rest, in freezing weather, with no roof and no fire**.
- That page makes camp and **stops before the sleep**. It tells what a hero feels, and a line under it says what will follow.
- The next page is the player's. With a fire, a roof, or something warm to sleep in, nothing happens.
- If they sleep as they are, each hero with nothing warm to sleep in wakes with **one level of Exhaustion**, and never more than one from the cold.
- Walking, looking and waiting in the snow cost nothing. There is no timer.

## 2. As the player reads it

> *You:* We're worn out. We lie down behind the wall and sleep.
>
> Snow had filled the lane to the second bar of the gate. Behind the wall there was no wind, and they put their packs down there. Mira unrolled
> her bedding and was in it to the ears. Bram had only his cloak. The cold came up through it from the ground, into his hips and his back, and
> his fingers would not close. Dead branches stuck out of the hedge. Down the hill a barn stood with its door open.
>
> *A freezing night. With no fire, no roof and no bedding, Bram will wake with a level of Exhaustion (−2 on his rolls until he has slept warm).*

| The player writes | What happens |
|---|---|
| "Bram breaks up the hedge and lights a fire." | They sleep by it: a full rest |
| "We go down to the barn." | They go. Sleeping there is a full rest |
| "Bram gets in under Mira's blankets." | Warm enough: a full rest |
| "I look at the tracks first." | That is played. Nothing is counted, and the warning still stands |
| "We sleep anyway." | A full rest, but Bram wakes with Exhaustion 1. Mira does not |

## 3. The rule

- **The warning stands for this camp:** until the party leaves the place or has slept. It is given once, not on each page.
- **The effect is judged when they sleep,** by what is true then. Code keeps a fire once it is lit, so one lit two pages earlier counts.
- **An honest try at a fire is enough.** All 12 class kits have a tinderbox, which lights one in a minute with no roll (SRD).
- **A roof** is anything over them: a barn, a cave, a ledge, a hollow under a log. A wall alone is not.
- **Something warm** is a bedroll, blanket or tent, a pack that holds one, or a share of a friend's.
- **Any doubt means no warning and no effect.** If the first words already name a fire or a roof, there is no warning.
- **The effect:** all else comes back as on any long rest; only, Exhaustion does not go below 1. The next warm long rest ends it.
- Nights that code plays on a journey (`travel.md`) always have a fire. A night slept cold tells no night event; a night by a fire can.

**SRD 5.2.1:** at 0 °F or below, a DC 10 Constitution save each hour, or a level; six levels kill. A bedroll always saves, a blanket gives Advantage. We roll
nothing: eight saves could take several levels in one night, and the line under the page should be a promise.

## 4. What Core knows, and what it does not

| | Today | Needed |
|---|---|---|
| Rest, Exhaustion | both, with the −2 and a mark on the sheet. No saved page has ever given a level | "not below 1" for those at risk |
| **Weather** | one free text, set as the story opens. **It changed on none of 49,691 saved pages** | freezing or not: one yes/no when it is set, stored |
| **A roof** | not known of a place (#349's question failed its marks). A page's picture is asked: of 133 outdoor ones, 107 right, 5 wrong (#373) | the same kind of question, about the camp |
| **Fire** | only in the prose | a closed question, and the answer stored for the camp |
| Gear | items by name | which packs hold bedding. Five classes start with none: fighter, rogue, sorcerer, warlock, wizard |

**Code decides cause, warning and effect.** #281 showed why: about three in four of the conditions the model gave had no cause on the page. The model answers
the closed questions and tells the page. Exhaustion is the one condition the Resolver may still give a hero
(`rules-cuts.md`); that must stop, or it can come with no warning.

## 5. How often saved stories sleep in the cold

**Never in freezing weather, so today this rule would never fire.** Of 3,432 saved stories, 413 have a long rest, one each.

- **No story opens in snow or frost:** they have fog, cold rain or a thin cold wind. Travel's list of skies has no snow either.
- All 413 come from two scripted lines that ask for a safe or sheltered place. The player-bot asked for a camp once in 161
  stories, and got no rest. So they do not say how often a real player would meet the rule.
- 204 camps were in the cold rain. I read 30, picked by hash (two are copies of one page): all outdoors, most under a log or a ledge. **23 have a fire that no
  player's words asked for.** So code must settle the fire before the page is written.
- **Pages already say that it is cold:** 146 of those 204 have a word such as shiver, chill or numb, and nothing follows. A player cannot tell a warning from
  mood. Hence the plain line under the page.

## 6. To build it

First, stories with snow in them, or there is nothing to play. Then the rest: the questions, the page that stops, the line, the effect. Marks before any run:

- no effect on a party with a fire, a roof or bedding (**the hardest mark:** a wrong warning costs a page, a wrong effect punishes a player who did right);
- the warning page lights no fire, does not sleep, and tells no thought or decision of a hero.

The heroes of our test stories carry no pack, so some must be given one. Left out: heat, wet clothes, cold water, hunger, and cold while walking.

## 7. For Ryan

1. **May a rest ever leave a hero worse off?** Until now, never (`night-events.md`, `travel.md`). This would be the one exception, always told first. I would allow it.
2. **The line under the page, with its number?** I would keep it: without it the warning passes for mood.
3. **Is a bedroll enough?** It costs 1 gp, and that hero is then never at risk. I would say yes, as the SRD does.
4. **Snow and frost only, or cold rain too?** I would start with snow and frost.
