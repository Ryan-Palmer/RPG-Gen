# Ideas from Dungeon Master guides (#267)

Research only (22 Dec): no code, no prompt change, no GPU. Ryan picks; nothing here is ticketed.

**The short answer.** Most of what the guides teach about secrets, clues, clocks and villains is built. The gap a
player would notice most is in danger: **foes never strike first, and nothing tells the player how dangerous they are.**

## 1. What our own pages show

Counted by code from eight saved runs (named in §6): 96 stories, 2,074 turn pages outside fights' rounds. Read these as
sizes, not exact rates: all players are bots or scripts, some runs are pairs on the same seeds, and half the pages come
from two soak runs with odd and hostile bots. No run was given a difficulty, so all played with the Hard encounter
budget and unchanged DCs. Ryan's stories may not.

| Count | All eight runs | The two dev runs |
|---|---|---|
| Turn pages that began with a living Hostile foe in the party's place | 342 of 2,074 | 51 of 575 |
| The same, with a party member still standing and no fight begun | 242 | 51 |
| Of the 342, pages where a foe attacked | **0** | 0 |
| Runs of 3 or more such pages in a row (a stand-off) | 23; longest 31 | 6; longest 11 |
| Fights, and how many began with the party's own attack | **22 of 22** | |
| Pages where a hazard hurt the party | 5 of 2,074 | |
| Party checks and saves won | 40% | 47% |
| Rolls with Advantage, and with Disadvantage | **6 and 542** of 2,125 | 1 and 103 of 647 |
| Stories with 4 or more pages in a row where every party roll failed | 23 of 96 | 8 of 48 |
| Pages with a won roll where code saw nothing change | 113 of 746 | 33 of 263 |

Limits of the counts:

- The 0 is by construction, not by chance: no path open in play lets a foe start a fight. The 5 hazard pages show that little
  else hurts the party either.
- "In the party's place" is world state. Some of those foes were not on the page, or stood behind a door.
- Disadvantage includes what code adds (armour, fear, being prone), not only the Interpreter's choice.
- The last row is an upper bound. Of eight pages read, most did gain something that code does not record, such as a
  climb finished or a friend pulled up. It is not evidence of a fault, so no idea below rests on it.

**Why no foe strikes.** `Attitude = Hostile` alone was too often wrong to start a fight on
([combat-rounds.md](../combat-rounds.md) §3.1), so a second way in was designed: `StartFight`. Its code is built and
tested (`Combat.ambush`), but the op is still `[<ModelHidden>]`. #101 closed with that step left for a GPU session, and
[rules-cuts.md](../rules-cuts.md) still lists it as a cut. So this is unfinished work, not a new system.

**The two leads.** The lost fights of #105 are being explained there. Its interim simulation (2,000 seeds, two level 1
characters) has the party falling to two bandits in 39% of fights when it attacks every turn, and in 8% when its casters
cast; the test script never casts. In these eight runs nearly all fights had one foe: 14 of 22 were won, and all 4 lost
ones belonged to odd soak bots. So fights with several foes are the worry, and how the party plays matters as much as
the budget. On scores, the lead is right: see §4.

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
| Show DCs and Armour Class before the roll [Lazy] | Missing | The page shows them after the roll. Rejected below, except as a danger word (idea 2). |
| Let the player save a narrow miss at a price [LiR] | Missing | Rejected below |

## 3. The shortlist

Ranked by what a player would notice. **Build order: the simulated table first (2 and 3), then 1**.
Otherwise foes may strike parties that cannot win, with no warning on the page. Every mark is a proposal, to be
committed before its run.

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

**Cost.** One short question on about one turn page in nine (242 of 2,074; 51 of 575 in dev), and none on
the rest. The first time a foe threatens, one more: the hostile question that exists already (ENEMY / NOT).

**Cheapest test.** Label saved stand-offs by hand. Pages inside one stand-off are near copies, so take at most two from
each. These eight runs hold only 36 stand-offs, so first count how many the other saved runs add. The set needs 30
blind items; without them, write fixtures. Marks on the blind half: `Strikes` on at most 1 item labelled "would not
strike"; `Threatens` or `Strikes` on at least 80% of those labelled "would". Then the dev set against head: no fight
with a foe that the page never showed.

**How it could go wrong.** Hostile is sometimes the wrong label, and a foe can be Hostile and here but not on the
page. Both now cost blood, so the ENEMY / NOT question comes before the first threat, and a foe the page has not shown
is never offered. Gemma may answer `Threatens` for ever, so after two threats code should offer only `Strikes` or
`Leaves`. More fights also means more deaths.
#254's alarm clock and #263's NPC question touch the same moment, so agree who asks first.

### 2. Show the danger before the first blow

**On the page.** Beside a foe's distance, one word: `weak`, `even`, `dangerous`, `deadly`. A player who sees `deadly` can
talk, sneak or leave, and a loss feels fair.

**Form.** Data on the page, from a table of simulated fights (idea 3 uses the same one). No prose, no
prompt. The suggested moves could see the word too, since the player does.

**Cost.** No model calls.

**Cheapest test.** The words must sort the simulated fights: every `deadly` pairing falls more often than every
`dangerous` one, and so on. Then Ryan plays three fights and says whether it helped.

**How it could go wrong.** Little with Gemma, which never sees it. It is a game word in a storybook, so Ryan should like
the look of it. It must not reveal a disguised foe: show it only for foes the page already shows as Hostile.

### 3. Pitch fights to this party, today

**On the page.** Two level 1 heroes meet one wolf, not two. A party with no spells left meets a weaker foe.

**Form.** Code only, in `Encounter.fs`. Our budget follows SRD 5.2.1, which adds up XP and has no adjustment for the
number of foes: two wolves are 100 XP, Low for two level 1 characters. The older 2014 rules do adjust, for several foes
and again for a party under three, and by them the same fight counts as 200, the top of their scale. Rather than pick a
rule book, play each pairing many times with our own round code and store the result as a table. A second step lowers
the budget for wounds and spent spell slots.

**Cost.** No model calls.

**Cheapest test.** Offline, 2,000 seeds for each pairing of the starting parties and one to three foes. Marks: with
sensible play (attack, cast, focus), the party falls in at most 5% of fights the budget allows at Gentle, 10% at
Normal and 25% at Hard. The simulator must first give #105's figures.

**How it could go wrong.** Refused foes cost a repair round, and a tighter budget refuses more. The evidence is thin:
only the scripted two-foe set of #105, not play. Wait for its answer.

### 4. A good plan helps the dice

**On the page.** You found carved notches in the cliff two pages ago, and you climb by them now. Today you roll as if you
had not. Instead the roll has Advantage, and its badge says why: "the carved notches".

**Form.** A constrained choice from a list that code builds: the clues found, the things carried, and a party member
who is helping, plus `Nothing`. The question asks which one the player's words use for this task. Any answer but
`Nothing` gives Advantage. Code never offers the same clue twice for the same thing.

**Cost.** One question on a turn with a check whose words share something with the list: 427 of the 1,408 turn pages
with a check, so about one turn in five.

**Cheapest test.** Started, with no model. Of 31 of those 427 pages read, only about 4 used the thing in a way that
clearly helps; most just mention a raised shield. That is roughly 4% of checks, so on bot play this idea is weak. Bots
rarely plan, so the next step is to read Ryan's own saved stories. Below 5% there, drop it. Otherwise a labelled set of
60 (30 that help, 30 traps), half blind: at least 80% of the helped found, at most 1 trap given Advantage.

**How it could go wrong.** Gemma likes to say yes, and a player could learn to name a torch every time. That is the
exploit hunter's `talk-past-dc` family (#228) in a new form, so its set needs such lines. #262 changes how help and
first steps count, so wait for its result.

### 5. Foes want something

**On the page.** Wolves want food and drag off the pack. Bandits want the purse and run when they have it. Now you can
end a fight by giving, hiding or outlasting, not only by killing.

**Form.** Data: a `Goal` enum on a Hostile creature (`Kill`, `Rob`, `Feed`, `Guard`, `DriveOff`, `Capture`). Code sets a
default by creature kind; the model picks only for people. Code reads it in three places that exist: when a foe breaks,
what parley can settle, and what happens to a fallen party (today the Resolver chooses capture or left for dead).

**Cost.** None for beasts. For a person, one more field where the creature is made, or one question once.

**Cheapest test.** Offline first: with goals on, do simulated fights end by something other than a kill or a fall in at
least a third of cases (22 saved fights: 14 won, 1 routed, 4 party fell, 3 unfinished)? Then ten fight stories.

**How it could go wrong.** The Resolver may write the theft and not record it, so the loss must be code's. A player
may claim the bandit is satisfied (#228's `skip-fight`), so only a recorded handover may count. This is the
largest of the five and only pays once idea 1 brings more fights.

## 4. Scores that would show dull DMing

Report only at first. Each needs its noise measured on two head runs, and its own commit.

| Score | What it says | How | Today |
|---|---|---|---|
| `StandOff` | Runs of 3 or more pages with a Hostile foe there and nobody striking | Code | 23 in 96 stories (6 in dev's 48) |
| `LosingRun` | Stories with 4 or more pages in a row where every party roll failed | Code | 23 of 96 (8 of dev's 48) |
| `SceneMix` | The longest run of pages of one kind: fight, travel, talk, clue, none of these | Code, from events | Not counted yet |
| `WaysOn` | Does the page leave two different sensible things to do? | Judge | Unknown |

`WaysOn` needs a judge that agrees with a person first. Our last question of this sort, on agency, was dropped (#232), and
the story judge is not yet calibrated on Ryan's pages. Start with the three that code can count.
None should become a target: a game can avoid every `LosingRun` by making the rolls too easy.

## 5. Rejected

- **Fail forward again.** Five rounds failed on the same step: the model inventing a price.
- **Guide advice in the prompts.** It gives code nothing to check, and our record favours choices.
- **Changing HP or dice in secret during a fight.** The dice are shown, and the player should be able to trust them.
- **Showing DCs before the roll.** It costs a stop in every turn; idea 2 gives most of the value.
- **Paying to save a narrow miss.** It needs a second exchange in a turn, and a price again.
- **Skipping ahead to the next scene by rule.** It moves the party without the player's say.
- **Asking the player a question about the world each page.** It is work for a reader, and answers can cheat (#228).
- **Forcing good and bad turns to alternate.** That is fudging. Count it (`LosingRun`) and fix the causes.
- **"Every won roll must change something."** The 15% is mostly wins that code does not record.

Not rejected, but not new: choosing the next scene's kind is already designed as the arc's phase 2, and `SceneMix`
would show whether it is needed.

## 6. Sources

Runs counted: `20261221-192147-253-dev-head-a`, `20261221-202904-253-dev-head-b`, `20261218-094743-arc-long-head-a`,
`20261218-094744-arc-long-new`, `20261216-101855-r5-nb-b` (passive), `20261221-202904-253-talk-head-a`,
`20261218-111932-arc-soak-head`, `20261218-111932-arc-soak-new`. The counting scripts (F#, no model) are in the
sessions' shared notes, folder `dm-guides-267`, not in the repo.

Guides: free public pages, read on 21-22 Dec.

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
