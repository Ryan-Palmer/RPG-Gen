# Ideas from Dungeon Master guides (#267)

Research only (22 Dec): no code, no prompt change, no GPU. Ryan picks; nothing here is ticketed.

**The short answer.** Most of what the guides teach about secrets, clues, clocks and villains is built. Two things are
missing, and a player would notice both: **foes never strike first**, and **a clever plan almost never helps the dice**.

## 1. What our own pages show

Counted by code from eight saved runs of 16-21 Dec (two dev, two long, two soak, one passive, one talk): 96 stories,
2,074 turn pages outside fights' rounds. All players are bots or scripts, and some runs are pairs on the same seeds, so
read these as sizes, not as exact rates. The half that comes from the two soak runs (odd and hostile bots) is the worst
half; the dev figure is given where it differs.

| Count | Result |
|---|---|
| Turn pages that began with a living Hostile foe in the party's place | 342. **A foe attacked on 0 of them.** |
| Fights | 22. **All 22 began with the party's own attack.** |
| Runs of 3 or more pages in a row with a Hostile foe there and no fight | 23, in 96 stories. The longest is 31 pages (a soak bot); the longest in dev is 11. |
| Party skill checks, ability checks and saves won | 47% in dev, 47% in the long, passive and talk runs, 30% in soak |
| Rolls with Advantage | **6 of 2,125.** With Disadvantage: 542 (103 of 647 in dev). |
| Stories with 4 or more pages in a row where every party roll failed | 23 of 96 (8 of 48 in dev) |
| Pages with a won roll where code saw nothing change | 113 of 746 (15%) |

Limits of the counts:

- "In the party's place" is world state. Some of those foes were not on the page, or stood behind a door.
- The roll's Disadvantage includes what code adds (armour, fear, being prone), not only the Interpreter's choice.
- The 15% is an upper bound. Of eight pages read, most did gain something that code does not record, such as a climb
  finished or a friend pulled up. It is not evidence of a fault, so no idea below rests on it.

**Why no foe strikes.** `Attitude = Hostile` alone was too often wrong to start a fight on
([combat-rounds.md](../combat-rounds.md) §3.1), so a second way in was designed: `StartFight`. Its code is built and
tested (`Combat.ambush`), but the op is still `[<ModelHidden>]`. #101 closed with that step left for a GPU session, and
[rules-cuts.md](../rules-cuts.md) still lists it as a cut. So this is unfinished work, not a new system.

**The two leads.** The lost fights of #105 are Spare A's to explain. The interim simulation there (2,000 seeds, two
level 1 characters) has the party falling to two bandits in 39% of fights when it attacks every turn, and in 8% when its
casters cast; the test script never casts. So play matters more than dice. But the budget also calls these fights easy
when they are not (idea 3). On scores, the lead is right: see §4.

## 2. What the guides say, and what we have

Sources are named in brackets and linked in §6. All paraphrased.

| Idea | Status | Our evidence |
|---|---|---|
| Show a threat first, with time to react; hit only if it is ignored [DW] | **Missing** | 0 foe attacks on 342 pages. The page can show a threat, but nothing follows. |
| Reward a good plan or a fitting risk with Advantage [Lazy] | **Part** | The Interpreter may pick Advantage; it did on 2 of 1,558 checks ([prose-audit.md](prose-audit.md)), and 6 of 2,125 rolls here had it |
| Pitch fights to party size and number of foes; fewer foes than heroes for a small party [Basic, Solo, DDB1] | **Part** | `Encounter.fs` sums XP against the party's levels. It ignores the number of foes, wounds and spent spells. |
| Say when a fight looks deadly, and leave a way out [Lazy] | **Part** | Flee, yield and parley work. Nothing warns the player before the first blow. |
| Foes want something besides a kill [DDB2] | **Part** | Morale and temperaments (#100) decide when a foe breaks, not what it came for |
| Tell the player enough to choose; no single obvious answer; a visible result [ICI] | **Part** | Suggested moves (Bold, Careful, Strange), ask-the-DM, distances. No danger shown. |
| Three clues for each conclusion [3C] | Have | Three routes a beat (#211); 2-3 clues a secret (#30) |
| Secrets not tied to one place; strong start [Lazy] | Have | Notebook, arc |
| Threats that move offscreen, on clocks [DW] | Have | Fronts, clocks, `Meanwhile` |
| When play stalls, bring something in [DW] | Have | `Complication` after 2 stuck pages; passive stuck pages went from 26-30% to 4-10% |
| Bring back old people and things [DW] | Have | Arc callbacks every 8 pages |
| Name every person [DW] | Have | People are created with names |
| Roll only when both results are interesting [Lazy] | Part | Very easy checks succeed with no roll. 69% of turn pages still have a party check. |
| One roll for a whole task, not a roll a step [LiR] | In progress | #262 |
| A failed roll moves the story on [DW, Lazy] | **Tried, removed** | Fail forward: five rounds, deleted 16 Dec. The Resolver could not invent and record a fair price. |
| Alternate good and bad turns [Beats] | Part | Nothing counts it: 23 of 96 stories have 4 or more all-failed pages in a row |
| Vary the kind of scene; skip to the next real choice [Pacing] | Part | Designed as the arc's phase 2 ([story-arc.md](story-arc.md) §7); not built |
| Sidekicks for a small party [Solo, DDB1] | In progress | #224 |
| Set pieces with moving parts | In progress | #254 |
| People with wants, who answer in character | In progress | #263 |
| Do not take away the player's control: prefer damage to a stun, no forced capture [Agency] | Part | A beaten party can be captured: the Resolver chooses between that and being left for dead (combat-rounds §11, D3) |
| Show DCs and Armour Class before the roll [Lazy] | Missing | The page shows them after the roll. Rejected below, except as a danger word (idea 4). |
| Let the player save a narrow miss at a price [LiR] | Missing | Rejected below |

## 3. The shortlist

Ranked by what a player would notice. **Build order is different: 3 before 1**, or foes that strike first will strike
parties that cannot win. Every mark is a proposal, to be committed before its run.

### 1. Foes act, but warn first

**On the page.** Today a watchman levels his crossbow for page after page and never fires. Instead, he levels it and
tells you to drop the sword. If you ignore him, the next page opens the fight.

**Form.** A code rule with one constrained choice.
- The question is asked only on a page with a Hostile, living, standing foe with the party, no fight, and no attack by
  the party. The answer is an enum: `HoldsBack`, `Threatens`, `Strikes`, `Leaves`.
- Code offers `Strikes` only if that foe's last answer was `Threatens` on the page before, so the warning is
  guaranteed by code and not requested in a prompt.
- `Strikes` calls the existing `Combat.ambush`. `Threatens` is one fact for the beat: this foe threatens, now.
- The foes are the ones code already knows. Gemma does not name them, so no id can be wrong, and `StartFight` can stay
  hidden from it.

**Cost.** One short question on about one turn page in six (342 of 2,074); none on the rest.

**Cheapest test.** 60 saved stand-off pages, labelled by hand, 30 of them blind. Marks on the blind half: `Strikes` on
at most 1 page labelled "would not strike"; `Threatens` or `Strikes` on at least 80% of those labelled "would".
Then the dev set against head: no fight with a foe that is not on the page.

**How it could go wrong.** Hostile is sometimes the wrong label, and a wrong one now costs blood: ask the existing
hostile question (ENEMY / NOT) before the first threat. Gemma may answer `Threatens` for ever, so code should drop
`HoldsBack` and `Threatens` after two threats, leaving `Strikes` or `Leaves`. More fights also means more deaths.
#254's alarm clock and #263's NPC question touch the same moment, so agree who asks first.

### 2. A good plan helps the dice

**On the page.** You found the smugglers' password two pages ago and use it now. Today you roll as if you had not.
Instead the roll has Advantage, and its badge says why: "the password".

**Form.** A constrained choice from a list that code builds: the clues found, the things carried, and the party member
who is helping, plus `Nothing`. The question asks which one the player's words use for this task. Any answer but
`Nothing` gives Advantage. Code never offers the same clue twice for the same thing.

**Cost.** One question on a turn with a check (up to 69% of turn pages). Ask it only when the player's words share a
word with something on the list and the cost is much lower; count that offline first.

**Cheapest test.** No model first: count how many saved inputs use a listed thing. Below 5% of checks, drop the idea.
Otherwise a labelled set of 60 (30 where something helps, 30 traps where a thing is only mentioned), half of it blind.
Marks on the blind half: at least 80% of the helped found, at most 1 trap given Advantage.

**How it could go wrong.** Gemma likes to say yes, and a player could learn to name a torch every time: hence the traps.
#262 changes how help and first steps count, so wait
for its result.

### 3. Pitch fights to this party, today

**On the page.** Two level 1 heroes meet one wolf, not two. A party with no spells left meets a weaker foe.

**Form.** Code only, in `Encounter.fs`. Two wolves or two goblins are 100 XP, which our budget calls Low for two level 1
characters. The 2014 Basic Rules raise the total for several foes, and again for a party under three; by them the same
fight is 200, at the top of the scale (Deadly). The Lazy benchmark puts it right at its deadly line. Either count foes
as those rules do, or play each fight a few hundred times with our own round code and store the result as a table.
The second is truer to our rules. A second step lowers the budget for wounds and spent spell slots.

**Cost.** No model calls.

**Cheapest test.** Offline, 2,000 seeds for each pairing of the starting parties and one to three foes. Marks: with
sensible play (attack, cast, focus), the party falls in at most 5% of fights the budget allows at Gentle, 10% at
Normal and 25% at Hard. The simulator has to match Spare A's first.

**How it could go wrong.** Refused foes cost a repair round, and a tighter budget refuses more. It may also be the play,
not the budget: wait for Spare A's answer.

### 4. Show the danger before the first blow

**On the page.** Beside a foe's distance, one word: `weak`, `even`, `dangerous`, `deadly`. A player who sees `deadly` can
talk, sneak or leave, and a loss feels fair.

**Form.** Data on the page, from idea 3's table. No prose, no prompt. The suggested moves could see the word too, since
the player does.

**Cost.** No model calls.

**Cheapest test.** The words must sort the simulated fights: every `deadly` pairing falls more often than every
`dangerous` one, and so on. Then Ryan plays three fights and says whether it helped.

**How it could go wrong.** Little with Gemma, which never sees it. It is a game word in a storybook, so Ryan should like
the look of it. It must not reveal a disguised foe: show it only for foes the page already shows as Hostile.

### 5. Foes want something

**On the page.** Wolves want food and drag off the pack. Bandits want the purse and run when they have it. Now you can
end a fight by giving, hiding or outlasting, not only by killing.

**Form.** Data: a `Goal` enum on a Hostile creature (`Kill`, `Rob`, `Feed`, `Guard`, `DriveOff`, `Capture`). Code sets a
default by creature kind; the model picks only for people. Code reads it in three places that exist: when a foe breaks,
what parley can settle, and what happens to a fallen party (today the Resolver chooses capture or left for dead).

**Cost.** None for beasts. For a person, one more field where the creature is made, or one question once.

**Cheapest test.** Offline first: with goals on, do simulated fights end by something other than a kill or a fall in at
least a third of cases (22 saved fights: 14 won, 1 routed, 4 party fell, 3 unfinished)? Then ten fight stories.

**How it could go wrong.** The Resolver may write the theft and not record it; the loss must be code's. It is the
largest of the five and only pays once idea 1 brings more fights.

## 4. Scores that would show dull DMing

Report only at first. Each needs its noise measured on two head runs, and its own commit.

| Score | What it says | How | Today |
|---|---|---|---|
| `StandOff` | Runs of 3 or more pages with a Hostile foe there and nobody acting | Code | 23 in 96 stories (6 in dev's 48) |
| `LosingRun` | Stories with 4 or more pages in a row where every party roll failed | Code | 23 of 96 (8 of dev's 48) |
| `HelpedRolls` | Party rolls with Advantage, and what gave it | Code | 6 of 2,125 |
| `WaysOn` | Does the page leave two different sensible things to do? | Judge | Unknown |

`WaysOn` needs a judge that agrees with a person first. Our last question of this sort, on agency, was dropped (#232), and
the story judge is not yet calibrated on Ryan's pages. Start with the three that code can count.
None should become a target. A high `HelpedRolls` could just mean we hand out Advantage.

## 5. Rejected

- **Fail forward again.** Five rounds failed on the same step: the model inventing a price.
- **Guide advice in the prompts.** It gives code nothing to check, and our record favours choices.
- **Changing HP or dice in secret during a fight.** The dice are shown, and the player should be able to trust them.
- **Showing DCs before the roll.** It costs a stop in every turn; idea 4 gives most of the value.
- **Paying to save a narrow miss.** It needs a second exchange in a turn, and a price again.
- **Skipping ahead to the next scene by rule.** It moves the party without the player's say.
- **Asking the player a question about the world each page.** It is work for a reader, and answers can cheat (#228).
- **Forcing good and bad turns to alternate.** That is fudging. Count it (`LosingRun`) and fix the causes.
- **"Every won roll must change something."** The 15% is mostly wins that code does not record.
- **Scene kinds.** A good idea, but already designed as the arc's phase 2.

## 6. Sources

Free public pages, read on 21-22 Dec.

- [DW] Dungeon World, the GM chapter: <https://roll20.net/compendium/dw/Rules:The%20GM>
- [Lazy] Sly Flourish, Lazy GM's Resource Document: <https://slyflourish.com/lazy_gm_resource_document.html>
- [Solo] Sly Flourish, combat for one player: <https://slyflourish.com/balancing_combat_for_one_on_one.html>
- [Beats] Sly Flourish, upward and downward beats: <https://slyflourish.com/upward_and_downward_beats.html>
- [Agency] Sly Flourish, player agency: <https://slyflourish.com/avoid_removing_player_agency.html>
- [3C] The Alexandrian, Three Clue Rule: <https://thealexandrian.net/wordpress/1118/roleplaying-games/three-clue-rule>
- [LiR] The Alexandrian, Let it Ride:
  <https://thealexandrian.net/wordpress/38313/roleplaying-games/the-art-of-rulings-part-8-let-it-ride>
- [Pacing] The Alexandrian, The Art of Pacing:
  <https://thealexandrian.net/wordpress/31509/roleplaying-games/the-art-of-pacing>
- [ICI] Chris McDowall, Information, Choice, Impact:
  <https://www.bastionland.com/2018/09/the-ici-doctrine-information-choice.html>
- [Basic] D&D Basic Rules (2014), Building Combat Encounters:
  <https://www.dndbeyond.com/sources/dnd/basic-rules-2014/building-combat-encounters>
- [DDB1] D&D Beyond, one-on-one play:
  <https://www.dndbeyond.com/posts/778-new-players-guide-how-to-play-d-d-one-on-one>
- [DDB2] D&D Beyond, other ways to win a fight:
  <https://www.dndbeyond.com/posts/266-alternatives-to-fighting-creative-win-conditions>
