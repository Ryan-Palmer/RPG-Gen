# Foes in a fight want something, and say so (#399)

25 Dec. On paper only: no code, no model. Read against v2 at 43e95cf2. It replaces section 3 of `round-pages.md` (e48ce8ac). Counts are from the saved runs: 1,054 fights, 3,626 round pages (`spikes/foe-aims-399/count.fsx`, no model).

## 1. What still holds of the old design

| Old | Now |
|---|---|
| An aim for each foe, a closed question in both orders, kept in the log | Holds. Two changes: *capture* is gone, and *guard* names what is guarded (section 2) |
| The turns say the aim | Holds in a new place. Code writes the lines of tries, falls, surrenders and flights; the Resolver still writes a foe's blow. So the aim is **one sentence of code's** in the beat, on the first page and on the page where it changes something |
| A foe who can talk says one line, by #379's `Reply` | Holds. A round page has no `Reply` today, so its schema changes and `skirmish` breaks once |
| "An aim changes no order or die" | Gone: section 3 |
| May demand, or offer terms: leave, or yield | Leave only. Nobody takes a party that yields: the fight just ends |

## 2. The aim

Asked once for each kind of foe (stat block), at the start of the first round page that finds no aim in the log. So old stories and fights under way get one too. Below, "the first page" is that page. The answers are whole sentences that code makes from the state:

- **rob**: "to take what they carry" (people only)
- **drive off**: "to get them out of the Salt Cellar"
- **guard**: "to keep them from the iron door" (one answer each for up to three ways or things here)
- **feed**: "to eat" (a beast gets this by code, with no question)
- **kill**: "to kill them"

The question sees who the foe is, the page before, and its want in the arc. Few have one there: a foe is of the arc's cast in 51 of 1,053 first rounds. If the two orders disagree, code picks: cowardly robs, disciplined guards the place, others kill. The mindless are never offered *rob*.

## 3. What an aim changes in play

| Aim | Rule | Built from | How often it can fire |
|---|---|---|---|
| **Guard, drive off** | When the party leaves and **no hero has another act that round**, this foe holds its blow. Parting strikes already spare such heroes (#397), and nobody follows today, so "does not follow" alone would change nothing. Who strikes and then leaves is struck at as now | The foe's order becomes Dodge | Rare: the party left 40 fights of 1,054 |
| **Rob** | Once a robber holds something of the party's, every robber with a way out leaves. When a hero is down and another stands, one robber takes one weapon from the fallen, instead of a blow | `Aftermath`'s list of weapons it may take (nothing that a quest or a promise needs), and the way out of a broken foe | A hero falls while a talking foe stands: 234 of the 525 fights with a talker |
| **Feed** | A bloodied beast (`Tactics.bloodiedAt`, by difficulty) leaves with no save. Today it saves, and may fight to the death | `FoeAi.breaks` | 56 of the 122 fights with a beast |
| **Kill** | As today | | |

- **"Drags off" is left out.** No rule moves a fallen hero away from the party, and the party never splits.
- **For you to decide: may a robber take a weapon in mid-fight?** I say yes. The robber then leaves instead of felling the next hero, and the thing can be won back, for the robber is in the next place with it. The simulator will tell whether it saves heroes. Without it the rob rule will rarely fire.

## 4. The line

- **Who:** one foe on a page, the leader first, only if its stat block `Talks`. (`Creatures.isPerson` is only on #492's parked branch.)
- **When:** the first page, and the page where its aim changes something. At most two in a fight.
- **What:** its own words, 14 at most, about its aim. What it does stays Core's.
- **It promises only what section 3 keeps.** Guard and drive off may say "Go, and I let you go", and that is then true. A robber says what it wants but does not say "hand it over and you live": the orders of a round have no way to hand a thing over, so it would become talk or a roll. That is #509 again. It can come after #509.
- **Checks:** those of `Core/Replies.fs`. If the line is not on the page, code adds it as a paragraph.

## 5. Length (#521)

The 525 saved first rounds with a talker have a median of 147 words. 372 have 141 to 160, and 37 are already over 160. So there is no room. In exchange:

- **On a page with a line**, the speaker's own blow gets no line from the Resolver. Code tells it in three to five words ("He strikes Bram", "He misses Bram").
- **On every page**, foes who miss share one sentence of code's: "The two bandits and the guard hit nobody." With four heroes 13 of 19 pages have two such misses or more. With two heroes 2 of 59 do.

**It is not shown that this pays for the line.** These are words of the beat, and the page does not shrink with them one for one: four heroes have a beat of 98 words and a page of 163, two heroes 50 and 148. A quoted line of 14 words comes on the page whole. Mark 6 decides. If it fails, the line of the first page goes and only the one at the aim's own moment stays, which needs a new set to read. It does not mend #521.

## 6. Order of work, marks and GPU

**First, no model:** the rules of section 3 in the fight simulator, with a player who leaves when hurt and one who strikes and then leaves. It reports how often each aim fires, and wins, falls and deaths against head. **Stop** if falls or deaths rise in any line-up by more than the noise between two seeds of head.

This is the only real test of the guard rule: the pair replays saved words, and few of them leave.

**Then the pair, once:** `rounds-aims` (22 unspent fights, all with two heroes; 10 have a foe who can talk, 10 only mindless foes, 2 a wolf), and the five four-hero fights of `rounds-4`. Those five are spent for readers, so code only counts their length. Two blind readers a fight, with the fight study's sheet.

| # | Mark | Limit |
|---|---|---|
| 1 | Fights where both readers find a foe with an aim | at least 11 of 22 (the study: 7 of 47) |
| 2 | Pages with a result told wrongly | at most head |
| 3 | Pages where a foe takes, does or agrees to something the log lacks, or breaks its word | at most head + 1 |
| 4 | Fights with a talker in which one speaks; lines from a foe that cannot talk | at least 8 of 10; none |
| 5 | The aim fits, by two readers, on 30 foes from other saved fights | at least 26 |
| 6 | Share of round pages of a good length, two heroes; four heroes | at least head; at least head |
| 7 | Turn failures; whole page, p50, the first pages timed apart | none more; at most head + 0.5 s each |

Reported, with no limit: the fights where an aim changed an order.

**Mark 1 may well fail.** "Kill" looks like "only strikes". If the 10 mindless fights show nothing, 11 of the other 12 must. A zombie that guards a door is what could save it. The mark stays; I will also report the three groups apart.

**GPU, eval mode:** the aim question 2 minutes, tuning on spent fights 8, the pair 14 (from #400: 43 fights an arm in 20 minutes). **24 minutes**, and one shared recording of `skirmish`.
