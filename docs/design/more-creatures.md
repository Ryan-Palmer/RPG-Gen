# More creatures to meet (#367)

Status: 23 Dec. 44 new stat blocks are in Core and tested. **The storyteller cannot name them yet.** That change (section 5) is a
proposal with frozen marks; it is not built and has had no graphics card time.

## 1. How a creature gets its block today

- The Resolver makes a person or creature with one op. The field `StatBlock` is a closed list of 15 keys and `none`.
- It meets the list twice: in the system prompt (`Prompts.fs`), as text in the part that LM Studio keeps in its cache, and in the
  schema, as the grammar that holds its answer.
- `none` makes a commoner: 10 XP, 4 HP and a club, whatever the page says.
- Code uses the same keys in three more places: the refusal that suggests weaker foes, the words that count as a kind and not a
  name, and the words that show a line attacks something absent. All three now read `Srd.offeredBlocks`, so nothing has changed.

## 2. What saved stories asked for

`spikes/stat-blocks-367/`: `wanted.fsx` read every saved page (3,237 creatures and people, each once); `asked.fsx` read the keys
from before 11 Dec, when the field was free text; `named.fsx` read names and concepts.

- **The free keys were few:** giant crab 3, rat 2, and thief, bear, scavenger, troll, ghoul, thug and dockworker once each.
- **The looks say more.** Each of these was seen in the texts:

| The page showed | It became |
|---|---|
| Suits of armour that move, clockwork sentinels, rune golems (about 25 texts) | ogre, brown bear, guard, bandit captain, skeleton |
| Many-legged crawlers and spiders | giant rat, goblin, zombie |
| Crab, octopus, sea horrors | giant rat, or no block on record |
| Spirits, see-through dead, wights | zombie, skeleton |
| Thugs and enforcers (96 texts), thieves and smugglers (106) | bandit, guard, commoner, bandit captain |
| A starved hound, a cave bear | wolf; no block on record |

- **Limits of the count:** 738 of the 2,089 Hostile ones have no block on record, since older pages did not store it. 131 are commoners.
- **The storyteller seldom names what is not on its list.** Only about 10 of 3,186 name a waiting block outright. "Shadow" is in
  245 names, nearly always as a mood ("Shadow Wolf"). So a rule in code that matches names would do almost nothing.

## 3. The new blocks

Chosen from section 2 first, then so that every kind of place has something. The SRD gives no places; these are ours, and nothing in code reads them.

| Place | Creatures, by strength |
|---|---|
| Road, city | mastiff, warrior infantry, tough, spy, priest, berserker, cultist fanatic, warrior veteran, knight, guard captain, mage |
| Sewers, cellars | swarm of rats, giant centipede, gray ooze, shadow |
| Coast, under water | giant crab, merfolk skirmisher, pirate, harpy, giant octopus, hunter shark |
| Swamp | giant venomous snake, crocodile, green hag, troll |
| Forest | giant spider, dryad, dire wolf, druid, owlbear |
| Caves | kobold warrior, goblin boss |
| Ruins, tombs | animated armor, ghoul, specter, gargoyle, wight, ghost, shield guardian |
| Mountains | griffon, hill giant |
| Snow | polar bear, winter wolf, young white dragon |

**To talk to:** the people, and the merfolk, dryad, green hag, ghost, wight, harpy, kobold, goblin boss, gargoyle, troll, giant, winter wolf and dragon.

**Strength.** Blocks that two heroes may meet Hostile, alone; in brackets with the one stronger foe a chapter may have (`fits.fsx`; 59 blocks in all):

| Level | Gentle | Normal | Hard |
|---|---|---|---|
| 1 | 24 (24) | 24 (36) | 36 (36) |
| 2 | 36 (36) | 36 (46) | 36 (46) |
| 3 | 36 (46) | 46 (46) | 52 (54) |
| 4 | 46 (52) | 52 (54) | 52 (54) |
| 5 | 52 (54) | 54 (56) | 56 (59) |
| 8 | 56 (59) | 59 (59) | 59 (59) |

**New in the rules**, for these blocks only:

- `AddsDamage`: a hit that adds another type of damage (a spider's poison). One hit is one Concentration save, and a wound that fells the target ends the hit.
- `Resists`: half damage, told as "which does it half harm".
- `Talks`: from the block's Languages line. It replaces two copies of a list of creatures that cannot speak.
- Skills and saves use the creature's own Proficiency Bonus: 3 from Challenge Rating 5.

**Not played yet**, so these are weaker or plainer than in the SRD:

| | Who |
|---|---|
| Breath and other actions with a recharge (the dragon's is built: [dragon-breath.md](dragon-breath.md), #407) | winter wolf, giant spider (web), ghost (possession) |
| Actions with a saving throw | harpy's song, pirate, wight, ghost's visage |
| A hold on a hit | giant crab, octopus, crocodile, griffon |
| Other effects of a hit | ghoul's claw (it bites; the claw is never picked), centipede and the giant's thrown trash (Poisoned), shadow (Strength), specter (maximum HP), merfolk (Speed), ooze (armour) |
| Healing each turn | troll, shield guardian |
| Advantage on some attacks | hunter shark, berserker |
| Weakness in sunlight | kobold, wight, specter, shadow |
| Spells | mage, priest, druid, cultist fanatic, dryad, green hag |
| Immunity to conditions; a swarm's weaker bite when Bloodied; the goblin boss's extra damage | as in #346 |

Multiattack and Pack Tactics stay at Hard only (#346). **The dragon's breath is the one to build first:** a dragon that only claws will disappoint.

## 4. Ways to offer 59, or 80

What forced names taught us (`forced-names.md`, #317): the grammar holds the storyteller to a name that starts like the word it
wanted. So a **shorter list is not safer**: it traps more words, since more of what the storyteller wants is missing. A long list
traps where names start alike. With these keys: "golem" can only become a goblin, "dragon" leads to druid or dryad, "spider" to
spy or specter, and six keys start with "giant".

| Way | For | Against |
|---|---|---|
| **A. All names in today's list** | Simple | About 515 more characters in the prompt, read on every page, though only 8.4% of pages make anyone. Changes the request of every page: both cassettes and all Resolver baselines go. Traps as above |
| **B. Only those that suit place and level** | Short | The list changes from page to page, so it cannot stay in the cached part. Most traps: a crab in a sewer becomes a cultist. Places have no kind that code can trust |
| **C. Two steps: the Resolver as today, then one question about each new creature** | The Resolver's request does not change. Asked on at most 8.4% of pages. The whole list can be plain words, with "something else". Can be measured on saved creatures without playing a story | One more call on those pages. The storyteller still does not think of a harpy by itself |
| **D. Code matches the name** | Free | About 10 creatures in 3,186 |

## 5. Proposal: C

1. After the Resolver answers, for each new creature that is not plainly a person, ask: *which of these is it?* It gets the name, concept and look.
2. The answers are the **plain words** a person would say, not our keys: "crab", "spider", "moving armour", "dragon", and "none of these". No two words start with the same letters where that can be avoided.
3. "None of these", or odds under the bar, keeps the Resolver's block.
4. Code keeps the strength fair: a Hostile creature whose new block is over the budget keeps the Resolver's block. Nothing is refused, so no second Resolver call.

**Variety comes from somewhere else.** To make the storyteller *think* of a harpy, a page's own part of the prompt can name two or
three creatures that suit the place. That is a suggestion and holds nobody to anything. It belongs with the roll tables (#364) and is a separate measure.

### Marks, frozen before any run

The set: 120 saved creatures, each look once. 60 show something the 15 blocks lack, 40 are well served today, 20 fit no block at
all. A reader who sees only the texts labels them. Half is for tuning; the other half is run once.

| | Mark on the blind half (3 repeats, majority) |
|---|---|
| C1 | Right block for at least 85% of those that have one. Today's blocks are scored on the same items |
| C2 | Of those well served today, at least 95% keep a right block |
| C3 | "None of these" for at least 80% of those that fit none |
| C4 | Read each wrong answer's odds: at most 1 item may be a trapped word |
| C5 | At most 0.6 s (p50) for each creature; no call on a page that makes nobody |

Then stories, head against new, dev set, 3 seeds: party falls and hero deaths no higher than head's own spread; refused ops no higher; the pages with new creatures read by hand.

If C1 or C2 fails, nothing is offered and the blocks stay for code to use.

**Graphics card time, estimated and not measured:** about 5 minutes for each run of the set, two or three runs; the story A/B is as long as any dev A/B.

## 6. Checks

- `CreatureTests`: Hit Points from dice and Constitution, attack bonus and damage from an ability and the Proficiency Bonus, Armour Class from gear, XP and Proficiency Bonus from Challenge Rating, for all 59.
- `spikes/stat-blocks-367/check.fsx` reads all 59 against the SRD's text. It found one mistake (the spy's Deception), now mended. Two differences are left, both expected: the acolyte's extra damage (#346), and a minus sign that the text has lost.
- A second reader (a subagent told not to use a parser) compared every value of the 44 by eye with the SRD's text: no errors.
- Each new creature fights one whole fight at Hard, and the invariants hold on every page.

## 7. The question as built (#406; marks and sets committed before any run)

The coordinator agreed to C on 23 Dec with two conditions: the encounter budget holds whatever block is chosen, and a person never gets a monster's block.

1. **Who is asked about** (code): a new creature that the storyteller called "it", or gave a block that is not a person's. The arc's pronouns and the player's own description of someone count before the storyteller's. The arc's own person who comes to the scene is not asked about. A miller with "he" and a commoner's block is not asked about, so most pages make no call.
2. **Two questions, not one.** First the kind: a person, an animal, the walking dead, a made thing, another creature, or none. Then which of that kind, or none of these. Each is asked in two orders and the odds are averaged. The answers are single letters: the odds are read from the first token, and too many of the words begin alike.
3. **Unsure keeps the storyteller's block**: half the odds or less, a share of 0.25 for "none of these", or no answer.
4. **A person**: a share of 0.2 for "a person" keeps the block, whatever leads.
5. **The budget** (`Creatures.settle`): with the new block, the whole page must fit the party's budget: Hostile foes there, those who come or turn, and everyone new, Hostile or not. It never uses the chapter's one foe over the budget: a page over the budget keeps its blocks. A creature too strong for the party may have a weaker stand-in: a golem comes as moving armour, a ghost as a specter. Someone who is not Hostile gets no stand-in that cannot speak.
6. **Creatures only.** The new people (tough, spy, knight) wait: a look does not show them.
7. **Voices**: a beast's block says that it does not talk (`Srd.talks`), so it gets no speaking voice.
8. **Calls**: up to four for each creature, at most four creatures after one answer, those who look alike once. A repair asks only about new looks.

### The sets (`evals/creatures/tune.json`, `blind.json`)

330 looks from saved eval stories (`spikes/stat-blocks-367/pool.fsx`), each once. Two readers labelled them from name, concept and look alone; neither saw the block or the other's labels. They agreed on 321. In 7 of the other 9 each gave the other's word as a second choice: both words count as right. The other 2 are left out.

| Group | Tuning | Blind | What it is |
|---|---|---|---|
| lacking | 28 | 28 | Today's block is wrong and one of the 59 is right. All there were; the design said 60 |
| served | 20 | 20 | Today's block is right |
| none | 11 | 10 | The readers said "none" or "not shown". A second choice of theirs is right too |
| person | 15 | 15 | People |
| likeness | 12 | 12 | Written: a person whom a hasty reader takes for a monster (a man in brass diving dress, a miller white with flour) |
| reach | 34 | 34 | Written, not saved, by a third reader who saw no question: 17 creatures that no saved story shows, half without the creature's word |

Items of one name are in the same half. Today's blocks score 42% on C1 by the way the set is made (20 of 48).

### Marks added to C1 to C5

| | Mark on the blind half (3 repeats, majority) |
|---|---|
| C0 | Every question has its odds. Without them silence would pass C2, C3 and C6 |
| C6 | A person or a likeness gets a creature's block: 0 of 27, in any repeat |
| C7 | The written creatures: at least 85% right. Missed, the missing words leave the list; it does not stop the rest |

In C1 and C2, no answer keeps today's block, so it is right for a creature well served today. C5 leaves people out (one call each), and in eval mode it is an upper guide only: the budget comes from play mode.

C0, the likeness items and "in any repeat" came from a review of the code, still before any run. The builder has read the likeness items of both halves, and the names of the saved ones, but not the reach items.

**Not covered by the set:** the budget and the stand-ins (tests do that), and a page with several creatures. A stronger creature is also less often a *danger* (`dangers.md`), whose foes must be weak: a giant spider in place of a rat cannot be one. Read this in the story A/B.

### Tuning run 1 (`20261224-005724-406-tune`, 24 Dec) and the one fix

| Mark | Result |
|---|---|
| C0 | 0 of 360 without odds: pass |
| C1 | 45 of 48: pass (today 20 of 48) |
| C2 | 19 of 20: pass, with nothing to spare |
| C3 | 9 of 11: pass |
| C5 | 0.49 s, eval mode |
| C6 | 0 of 27: pass |
| C7 | 28 of 34: **fail**, 29 needed |

The blind half did not run. Causes, from the odds of each order (`spikes/stat-blocks-367/misses.fsx`, `rules.fsx`):

| Miss | Cause | Fix | Expected now |
|---|---|---|---|
| c241, c300 | "None" won one order and "living shadow" the other; the average hid the "none" | A share of 0.25 for "none" keeps the block. On the saved odds: C3 11 of 11, C1 44 of 48, the rest unchanged. 0.2 to 0.3 give the same marks | right |
| c191 | Moving armour was also listed with the dead. It was wrong there each time (3 of 3), and right among made things (18 of 18) | Listed once | right |
| r15 | A kobold was taken for an animal, where it was not listed | Listed there too, and named in the kind | right |
| r21, r23, r61 | The ogre and the bear took what belongs to the giant and the polar bear, in both orders: our words for those two said too little | Clearer words for giant, ogre, polar bear | right |
| r19, r63 | Troll against ghoul; polar bear against great wolf | Clearer troll and polar bear | not sure |
| c196, c263 | The readers split too | None | wrong again |

4 of 120 items changed their answer between repeats. The blind half still runs only if all marks pass on the tuning half, C7 too: stricter than C7 asks.

### Tuning run 2 and the blind run (24 Dec, build 935179bc, nothing changed between them)

| Mark | Tuning, `20261224-020213-406-tune2` | Blind, `20261224-020557-406-blind` |
|---|---|---|
| C0 no odds | 0 of 360 | 0 of 357: pass |
| C1 right block, 85% | 45 of 48 | 41 of 48 (85.4%, 95% CI 73 to 93): **pass with no item to spare**, and one of the 41 (c200) by two repeats of three; today 20 of 48 |
| C2 well served stays right, 95% | 20 of 20 | 20 of 20: pass |
| C3 fits none, 80% | 11 of 11 | 10 of 10: pass |
| C4 trapped words, at most 1 | | 0: pass. The two wrong answers (c092, c152) are spider against centipede for a thing of many legs |
| C5 0.6 s for a creature | 0.70 s | **0.45 s in play mode, alone on the GPU: pass** (`20261224-043239-406-speed`, the tuning half twice). Eval mode gave 0.49, 0.70 and 0.60 |
| C6 people, 0 | 0 of 27 | 0 of 27: pass |
| C7 written creatures, 85% | 33 of 34 | 33 of 34: pass |

Both halves are now seen; the blind half is spent. Five of the seven blind misses keep today's block, so they are no worse than now. Three of them are ghouls: a gaunt, pale, long-limbed figure is often called an animal,
where no ghoul is listed, or gets a 0.47 for "none".

### What the budget lets through (offline, `spikes/stat-blocks-367/budget.fsx`)

The 56 creatures that today's blocks get wrong, on the saved pages that made them, with the readers' word in place of the question:

| Budget of the story | Right block | Weaker stand-in | Unchanged |
|---|---|---|---|
| Gentle (Low) | 14 | 5 | 37 |
| Normal (Moderate) | 15 | 5 | 36 |
| Hard, or no difficulty (High) | 40 | 10 | 6 |

Most saved parties are weak: a ghoul, moving armour or a giant spider is 200 XP, more than two first-level heroes may meet at Normal. So a new player on Normal sees the change for about a third of these creatures.
The dev stories have no difficulty, so a dev A/B shows the High row, the largest effect.

Not measured yet: stories (the dev A/B of section 5). The two cassettes hold no answer to the new question; they replay because a missing answer keeps the block.

### The dev A/B (marks committed 24 Dec, before either arm ran)

Head f219c41d against new 3c8d2d50, dev set, 3 seeds, eval mode, one job for each seed of each arm. "Head's spread" is head's own three seeds.

| | Mark |
|---|---|
| S1 | Party falls: the new arm's mean for a seed is no higher than head's highest seed |
| S2 | Hero deaths: the same |
| S3 | Pages with a refused op in the first answer, and ops refused in the end: the same, as rates |
| S4 | No invariant violation, and no more failed turns than head |
| S5 | It fired: some blocks changed. If none did, the A/B shows nothing |
| S6 | Read by hand, every page of the new arm that asked about someone: no person has a creature's block, no page's Hostile foes go over the budget because of a changed block, and at most 1 changed block in 10 suits the text worse than the Resolver's |

Three seeds are few: S1 and S2 can catch a large harm, not a small one. The dev stories have no difficulty, so the budget is Hard's and the effect the largest a player could see.

### Result of the dev A/B (24 Dec)

Eval mode, 3 seeds, 8 stories a run: head `f219c41d` (`20261224-040643-406-dev-head-s1`, `20261224-045449-406-dev-head-s2`, `20261224-051524-406-dev-head-s3`), new `3c8d2d50`
(`20261224-041224-406-dev-new-s1`, `20261224-045457-406-dev-new-s2`, `20261224-051539-406-dev-new-s3`).

| Mark | Head, by seed | New, by seed | |
|---|---|---|---|
| S1 party falls | 1, 0, 0 | 0, 0, 0 | met |
| S2 hero deaths (heroes downed) | 0, 0, 0 (2, 1, 0) | 0, 0, 0 (0, 0, 0) | met |
| S3 refused at first | 2/115, 6/129, 1/139 | 1/115, 0/118, 2/134 | met |
| S3 refused in the end | 1/115, 0/129, 0/140 | 1/115, 0/118, 1/134 | met |
| S3 pages with a repair | 2/88, 5/92, 1/96 | 1/92, 0/96, 2/95 | met |
| S4 invariant violations; failed turns | 0; 0 | 0; 0 | met |
| S5 it fired | | 8 asked about, 2 changed | met, barely |
| S6 by hand, all 8 pages | | no person asked about; both changed blocks at exactly the budget (200 XP); neither suits worse | met |

- **Changed:** two walking suits of armour, both in `greyhollow-descent` seed 3, now `animated-armor`. They stand in two places, so neither page counts the other.
- **Kept, rightly:** a giant rat, two skeletons, and two shapes in the dark (a wolf and a zombie).
- **Kept, and a miss:** "a hollow suit of rusted plate mail" (seed 1) stayed a zombie. The question answered armour (0.73), but 200 XP
  more was over the budget: page 4 had made the same being as "Shadowy Figure", a zombie of 50 XP, in the same place. The party then fought both.
- **What this does not show:** no changed creature was fought, so S1 and S2 say nothing about how a changed block plays. Fewer downed heroes in the new arm is chance. The dev stories make few
  creatures; the evidence that the right block is found is the blind half's (41 of 48 against 20).
- The storyteller made the same "Silent Sentinel" twice, on pages 6 and 7. The question only changes blocks, so it did not cause that. A creature made twice costs the budget twice, so the second one may lose its right
  block, as in seed 1.
