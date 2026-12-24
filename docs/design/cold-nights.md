# A cold night: a warning first, then a level of Exhaustion (#438)

24 December 2026. Design only: no code, no model, no GPU. Ryan's idea. Counts: `spikes/cold-438/rests.fsx`, saved eval stories.

## 1. In short

- The rule looks only when the party lies down for a **long rest, under the open sky, in freezing weather, with no fire**.
- That page makes camp and **stops before the sleep**. It tells what a hero feels, and a line under it says what will follow.
- The next page is the player's. A fire, a roof, something warm to sleep in, or going elsewhere: any of them, and nothing happens.
- If they sleep as they are, those with nothing warm to sleep in wake with **one level of Exhaustion**. It never goes above one.
- Walking, looking and waiting in the snow cost nothing, for as long as the player likes. There is no timer.

## 2. As the player reads it

> *You:* We're worn out. We lie down behind the wall and sleep.
>
> Snow had filled the lane to the second bar of the gate. Behind the wall there was no wind, and they put their packs down there. Mira unrolled
> her bedding and was in it to the ears. Bram had only his cloak. The cold came up through it from the ground, into his hips and his back, and
> his hands had stopped hurting, which was worse. Dead branches stuck out of the hedge. Down the hill a barn stood with its door open.
>
> *A freezing night. With no fire and no roof, Bram will wake with a level of Exhaustion (−2 on his rolls until he has slept warm).*

| The player writes | What happens |
|---|---|
| "Bram breaks up the hedge and lights a fire." | They sleep by it. A full rest, and nothing else |
| "We go down to the barn." | They go. Sleeping there is a full rest |
| "We sleep anyway." | A full rest, but Bram wakes with Exhaustion 1. Mira does not |
| "We walk on through the night." or "I look at the tracks." | That is played. Nothing is counted |

## 3. The rule

**Who is at risk:** a hero with no bedroll, blanket or tent, and no pack that holds one.

**The effect:** hit points, spells and Hit Dice come back as on any long rest. Only Exhaustion differs: the rest does not bring it below 1. So two cold
nights are still level 1, and nobody can die of it. In our game a level is −2 on every d20 test.

**How it ends:** the next long rest that is not a cold one, as in the SRD. The sheet shows the level already.

**Against SRD 5.2.1:** at 0 °F or below, a DC 10 Constitution save each hour, or a level; level 6 is death. A bedroll always saves, and a blanket gives
Advantage. We keep the bedroll and the way it ends. We drop the hourly saves, which could take several levels in one night, and ask no roll: the line under the
page is then a promise, not a chance. A blanket or a tent counts as a bedroll, in the player's favour.

**When it is silent:** any doubt about sky or fire means no warning and no effect. Nights that code plays itself on a journey (`travel.md`) always have a
fire. A night event (`night-events.md`) waits for a night that is not cold.

**It breaks one rule we have.** `night-events.md` says that a rest is never worse for resting, and `travel.md` that a camp is never made worse. This is the one
exception, and it stands only because the player is told first and can always say no.

## 4. What Core knows, and what it does not

| | Today | Needed |
|---|---|---|
| Rest | `Rest.restFor`, and Exhaustion with its −2 | "not below 1" for those at risk |
| **Weather** | one free text, set when the story opens. **It changed on none of 49,691 saved pages** | whether it is freezing: one yes/no, asked once when the weather is set, and stored |
| **Under the sky?** | not known of a place (the question on a place's kind failed its marks, #349). A page's picture is asked it: 107 of 133 outdoor pictures right, 5 wrong (#373) | the same kind of question, asked of the camp |
| **Fire** | nothing. It is only in the prose | a closed question: does the party have a fire here, or make one? |
| Gear | items by name. All 12 class kits have a tinderbox in their pack. A bedroll: barbarian, bard, druid, monk, ranger. A blanket: cleric, paladin. **Neither: fighter, rogue, sorcerer, warlock, wizard** | which packs hold a bedroll or a blanket |

Code decides the cause, the warning and the effect. The model answers closed questions and tells the page. They come only at a long rest in freezing weather.

**The answer** is read from the player's next words by one closed choice: *fire, shelter, something warm, going elsewhere, none of these*. **An honest try is
enough:** a tinderbox lights a fire in a minute with no roll (SRD), and a failed roll must not cost a player who answered. If the first words already name a
fire or a roof ("we light a fire and sleep"), there is no warning at all.

## 5. How often saved stories sleep in the cold

**Never in freezing weather, so today this rule would never fire.** Of 3,432 saved stories, 413 have a long rest, one each.

- **No story opens in snow or frost.** The three openings have fog, cold rain, and a thin cold wind.
- All 413 come from two scripted lines, and the player-bot slept in none of its 161 stories. So they cannot say how often a real player would meet the rule.
- 204 of the camps were in the cold rain. I read 30, picked by hash (two are copies of one page): all outdoors, most under a log or a ledge. **23 have a fire, and the player had
  asked for none.** So the fire must be settled before the page is written, or the page will save the party, or freeze it, by chance.
- **The page already says that the cold hurts:** 146 of those 204 pages have a word such as shiver, chill or numb, and nothing follows. A player cannot
  tell a warning from mood. That is why the plain line under the page is part of the design.

## 6. What it would take

1. Freezing, stored; and stories with snow in them, or there is nothing to play. Weather that changes comes with travel (#348).
2. The rest: the two questions, the page that stops before the sleep, the line, the answer, and the effect.
3. Before any run, marks for: no warning on a camp with a fire, a roof or a mild night; the answer read right; no feeling told as a thought or a decision.

**The risk:** a wrong warning costs one page. A wrong effect punishes a player who did the right thing, so its mark must be the hardest.

Left out: heat, wet clothes, cold water, hunger, and cold while walking. Each needs a cause that code can see.

## 7. For Ryan

1. **Is the line under the page right**, with its number? Without it the warning may pass for mood. I would keep it.
2. **Should a bedroll be enough?** By the SRD it is, and one costs 1 gp. Then the rule touches only heroes without one. I would keep it.
3. **Snow and frost only, or cold rain too?** I would start with snow and frost.
