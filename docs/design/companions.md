# Companions (#224)

21 Dec. Some of the arc's people can join the party and leave it, as in Baldur's Gate 3 (Ryan, 17 Dec;
`story-arc.md` §12). Written before any code.

## 1. What joining means

**A companion is a full party member.** The person's `Kind` becomes `PlayerCharacter` and their id joins
`World.Party`, in one event. One new field on the character says that they are not one of the story's own:
`Joined: GameTime option` (the clock when they joined; None for everyone else and in every older log).

Why not a third status: today `Kind = PlayerCharacter` and "in `World.Party`" always mean the same people, and about
100 places in `src` read one or the other. A status between the two would need a decision at each of them, and each
sibling ticket would have to know it. With full membership the two stay equal, and that becomes an invariant.

| Question | Answer |
|---|---|
| Who acts for them | The player, as for every member. The party is already 1 to 4 characters played by one person. A member given no order in a fight already gets code's default order. |
| Fights | On the party's side, death saves at 0 HP. Nobody joins or leaves during a fight. |
| Encounter budget | Counts them, as the SRD does: a bigger party meets more. |
| XP | A full share, as every living member. |
| Coin and things | What they hold is the party's to use while they are in it. |
| How many | At most 5 living members in all. A fight holds 8 combatants, so 3 places stay for foes. |
| Movement | With the party, always (`PartyMoved` lists the party). |

## 2. Their sheet

The arc's people are made as commoners (10 in every ability, 4 HP). That is no use beside a level 4 party, so
joining writes a class sheet, by code:

- **Class:** the only choice. It is a model's choice from the 12 SRD keys (§6). Someone who joins again keeps theirs.
- **Scores:** the class's Standard Array (`Creation.suggested`). Skills: the first of the class's list.
- **Level:** the party's level (`Harm.partyLevel`) with that level's lowest XP, reached by the same level-up code as
  everyone's (`Xp.gain`). Someone who joins again is raised to it if they fell behind, never lowered.
- **Gear:** the class's starting kit, worn, on the first joining only, and no coin. Their own things stay with them,
  carried.
- **Their stat block goes**, for good.
- **Wounds and conditions** are kept: joining heals nobody.
- **Name and looks** are kept, so their portrait does not change.

`CompanionJoined` carries the finished sheet, as `CharacterCreated` does. `Evolve` copies it in. No XP or level event is
made, so nothing is told or counted as news. The kit follows as `ItemCreated` and `Equipped`.

## 3. Who may join

Core refuses anyone unless all of these hold:

- A cast person of the arc, bound to them, with `MayJoin`. The player cannot recruit just anyone by saying so.
- Not the owner of the front of an act that has not ended. The villain does not join.
- Here, alive, able to act, not hidden, not Hostile.
- No fight is on, and there is room.

## 4. How they leave

| Way | What happens |
|---|---|
| Parting | `CompanionLeft`: `Kind` back to `NonPlayer`, out of `World.Party`, `Joined` None. They stand where the page ends, or go where the answer sent them (§6); the story moves them after that with `MoveCharacter`, as anyone. |
| Betrayal | The same event with the attitude Hostile. They fight as a foe from the next fight on. |
| Death | They stay in the party as a dead member, as a dead player character does. Nobody dead leaves. |
| End of the arc | Nothing: the book closes with them in the party. A sequel (#223) carries them, `Joined` included. |

- **What they take:** what they hold, and their purse. Nothing is handed back by code.
- **Refused:** the story's own characters never leave; nobody leaves in a fight, while Down, or if no other member can
  act (a story needs its party).
- **As a foe** they need attack lines, which a class sheet has not (foes strike by `Attacks`). The event carries the
  lines of the weapons they hold, or an Unarmed Strike.
- **What a betrayer is worth:** 10 XP and 10 XP of the encounter budget, as a commoner, since they have no stat block
  (`docs/rules-cuts.md`). Turning on the party this way is not checked against the budget: with 10 XP it would never
  matter.

The story is over when every member is dead, companions included (`World.partyDead`, unchanged).

## 5. Secrets and guards

- **Concept is the arc's secret role** for arc-made people (#238). A member's Concept is shown on the Party tab, in the
  bound book and in every prompt. So joining replaces it with "a fighter who has joined the party". The role stays in
  the arc's cast entry, which only the DM's prompts read. This also holds after they leave.
- **Agenda:** kept in the notebook, not told to the Resolver while they are in the party (`agendasHere` reads
  non-players), and told again if they leave.
- **Trust.** The legality question, the denials and the promise rules treat a member as trusted: things move freely
  inside the party. The way to abuse this is to recruit someone, strip them and send them off. §3 keeps it to a few
  arc people, code decides a joining (§11), and a kit is given once. Taking a willing companion's
  things is allowed, as in BG3.
- **Promises:** what someone promised the party before they joined stays owed, and is paid as usual (`PayPromise`),
  to another member than themselves. A member makes no new promise to the party, so joining earns nothing twice.
- **Fronts:** a revision may not make a member the owner of a front (`NewFrontOwner`).
- **The DM screen:** that a companion question was asked at all says who may join, and by omission who owns a front.
  So the calls and timings named `companion...`, and the refusals that say so, are left out unless the spoilers are on.
  The players' page carries no timings and no refusals at all.

## 6. Who decides, in play

**Joining: nothing yet.** A question on the page's beat failed its gate and was deleted (§10). A player's choice is
proposed in §11. Until then nobody can join in play, so nobody can part.

**Parting: a narrow question on the page's beat, not a Resolver op.** The ticket expected the Resolver's schema to
change. A focused question is better here:

- The Resolver rarely uses a rare choice: the `"new"` place value was written 0 times in 504 answers (#137), and
  party movement was solved by a question after it (#182).
- Its request stays byte-identical, so no Resolver A/B is needed. No companion question is asked on either
  cassette, so neither needs a new recording (a test holds that; the step itself is tested against a fake model).
- The question reads the page's beat only, never the player's line, so a claim ("Oriel has left us") is not evidence.
  A beat can still echo a claim, so the rule says that only what the person does and says counts.

The ops exist in Core (`JoinParty`, `LeaveParty`), `[<ModelHidden>]`: code writes them, `Decide` checks them, and the
page and the DM screen show them.

| Question | Asked when | Answers |
|---|---|---|
| Parted | The page names a companion who may leave (§4) | YES / NO, both orders, threshold 0.8 |
| Terms | Parted is YES | FRIEND / STRANGER / ENEMY: `Attitude`; unclear is Indifferent |

The class pick (one of the 12, one small JSON call, `CompanionStep.calling`) is kept for §11; nothing in play calls it.

- **When.** Once, after the Resolver's answer (or its repair) is kept, before the Narrator (`Steps/CompanionStep.fs`).
  So the ops never cause a repair and never reach its prompt, and the Narrator is told the
  fact. An op Core refuses is on the page with its reasons, like any rejection. Not on a round page, nor on one that starts a fight.
- **Named** means in the player's line or the beat. A real page (r02) calls Captain Holt only "the mercenary captain".
  Being named only means being asked about.
- **When the answer itself moves or turns a companion** (`MoveCharacter`, `SetAttitude`), the op is held
  (`Mechanics.shapeMoves`): before this, the move took the whole party along and the attitude was refused, at the cost
  of a repair. They are then asked about, named or not. On a YES they part where the page ends and go where the answer
  sent them; on a NO the op is not carried out, and the page keeps it as refused ("the companion stays with the party"),
  so a parting the question missed can be found. Two limits: one who stays behind as the party moves on is left at the new place
  if the answer does not say where they are, and an answer that moves only a companion, meaning the party, moves nobody. `StartFight` is hidden from the model
  today; before it is shown, a betrayal that starts a fight on its own page needs a rule (Core refuses a member as a foe,
  and nobody is asked about on such a page).
- Any failure, missing odds or a split changes nothing.

**`MayJoin`** is set by code: true for every person the arc's writer casts, false for a place, a thing, and someone a
revision only refers to. §3's front rule keeps the villains out. Stories begun before this have it false, so nobody
can join in them.

**Cost.** One one-word call for each companion a page names; a second order only when the first is a clear YES, and two
more calls when someone leaves. Four companions, all named, cost about 0.4 s.
Page timings: `companioncheck` (seconds), `companionasked`, `companionheld`; who parted is in the page's events.

## 7. Places that assumed a fixed party

| Place | Change |
|---|---|
| `Invariants.check` "the party changed" | Newcomers must have `Joined`; whoever left must have had it, and be alive |
| `Invariants.check` | New: `World.Party` is exactly the characters whose `Kind` is `PlayerCharacter` |
| `StoryArc.castOf` refuses a cast name that is a party member | An act break that names a companion again would fail the act's draft. A name already in the cast is now looked up first |
| `StoryView`, `Bound`, the slice show a member's Concept | §5 |
| `Setup.fs`, `Creation.fs` compiled after `Decide.fs` | Moved before it, so an op can make a class sheet |
| `StoryView.pageDice` read the latest party for an old page's sides | Reads the party of that page |
| `StoryArc.present`: "with the party" is "at the party's place" | A companion the arc needs is always present, so beats and clues that lean on them are always on offer. Right: they are there |
| `Notebook.fs:428`, `:464`: clue sites and clock owners are non-players | A new secret or clock does not use a companion. Those written before stay |
| #223 `Sequel.fs` makes a dead member a non-player | `Joined` may stay on one, so no invariant forbids it |
| Bestiary lists non-players | A companion is on the Party tab while a member, and back in the Bestiary after |
| `Metrics/FightMetrics.fs:561` reads the last page's party for every page | Reported only; a companion's earlier fights count as theirs. Left alone (a metric), noted for its own ticket |
| `Runner`, `Quiz`, `Exploits` read `world.Party` per page | Right as they are |

## 8. Stored logs

`Joined` is an option: missing reads as None. The two events are new cases, so every older log loads and folds as
before. Undo and fork need nothing: both events are on the page that made them.

## 9. Order of work

1. Core: the field, two events, two ops, `Companions.fs`, invariants, tests.
2. The Party tab marks a companion. The fake engine has someone join and part. Playwright.
3. The frozen set of beats and the marks, committed before the questions are worded.
4. The questions, and the eval command that scores them.

All four were built and run (22 Dec). The joining question failed and is deleted; the parting questions passed (§10), but not yet in play.
5. The player's choice (§11), if Ryan wants it.

## 10. The set and the marks (22 Dec, before the questions were worded)

**Sets.** `evals/labelled/companions.json` (44 items: 9 real pages of saved runs, 35 written by hand) is for wording the
questions. `companions-blind.json` was written by an agent that was given only the label rules, and is the gate. The
label rules are in each file. A second labeller, blind to the labels, agreed on all 44 of the first set
and all 48 of the blind one.

Before any run, a review found 4 blind items that nearly copied one of the first set, and a check of every pair found 14
more, and 3 doubtful ones. All 21 were replaced (22 Dec), keeping the labels, by new writers who saw neither the
questions nor the sets, only the label rules and a list of situations not to use again. Their items were checked for
copies too (4 were written again), and a second labeller, blind to the labels, agreed on all 21.

`companions-class.json` (16 people, by one of those writers) scores the class play picks: the classes a fair player would accept
are listed for each.

The beat is written after the player's line, so it can echo a claim ("With Holt sworn to them, as Hilde tells it...",
the shape that let #261's question pass a false gain). Both sets hold such pages, labelled `no`: a person joins only by
their own choice, shown in the beat.

**What is asked for.** `RPGGen.Eval companions [--set blind2] --repeats 2` (`blind2` is the gate since 22 Dec, `blind` a seen set
with no marks). An item counts once, by its worst repeat.

| Mark, on the blind set | Pass |
|---|---|
| False joins (`no` answered as a join) | At most 1, and none on a page where only the player says it |
| Joins found | At least 80% |
| False partings (`stay` answered as parted) | At most 1 |
| Partings found | At least 80% |
| Terms (friend, stranger, enemy) right, of the partings found | At least 80%; unclear terms are wrong |
| Betrayals (`left:enemy`) answered as such, missed ones included | At least 3 of 4, and none as a friend |
| Answer mass | At least half in every order asked |

The first set is held to the same marks before the blind one is opened (its 2 betrayals must both be read as such). If it
misses one, the blind set stays closed.

On the class set, `--set class --repeats 2`: at least 13 of 16 picks accepted, by the worst repeat.

The blind set is blind to the questions' wording, not to their categories: its writer had the label rules, and the
questions' options follow the same rules.

**Ordinary pages** (added 22 Dec, before any run). The sets above hold hard cases, so they do not give the rate on
ordinary pages, and that is where the parting question is mostly asked: a page names a given member about three times
in four, so a companion is asked about nearly all the time. `companions-play.json` is every exploration page of
`20261221-202904-253-dev-head-b` (24 stories; `spikes/companions-224/harvest.fsx`), where nobody joins or parts: 420
`stay` items, a living member standing in for a companion, and 26 `no` items, the people of the arc's cast that play
would ask about. So the join question is asked on 26 of 288 pages (9%).

| Mark, on the play set, `--repeats 1` | Pass |
|---|---|
| False partings | At most 1 of 420 (a companion asked about 15 times in a story is then lost by mistake in under 4% of stories) |
| False joins | None of 26 |
| Answer mass | At least half on every item: a question that gets no odds changes nothing, so it would score no false answer |

**A limit:** the 420 are the story's own heroes, not companions, and the pages were written knowing them as such. They
show how often an ordinary page reads as a parting, not how a companion's own pages read. Only play shows that.

A false join costs more than a missed one: it changes the party, and the player can always ask again.

**Then in play.** `run dev --seeds 1`: its scripts recruit nobody, so it is the test for false ones. (Not `talk`: its
people are added after the arc is drafted, so they are never of its cast.) And one arc story played in the app, asking
one of the arc's people to come along and later to go, since their names are not known beforehand. Every joining and parting is read by hand, and
every page that says someone joined, parted or turned while the state says they did not (a missed question or a refused
op; `Rejected` holds the refusals), and in the played story every page whose answer moves only a companion (§6: if the
whole party was meant, nobody moved): at most 1 false or missed one in the run, no invariant broken, and the added time on a page that asks is at most 1 second at the median.

**Run 1, first wording** (22 Dec, `20261222-015945-224-tune`): failed. Joins 7 of 9, false joins 1 of 20 but on a
claim-only page, partings 5 of 7, betrayals 1 of 2; no false parting, terms 5 of 5, answer mass 0.999. Both repeats gave
the same answers. The blind set was not opened. Run again with the odds saved (`20261222-020507-224-tune-odds`):
two near misses (0.71, 0.62), the other three clear, the claim-only join at 0.96. So 0.8 stays.

**First rewording** (1 of 2): deeds alone can show the choice, and others' word alone cannot. "For good" goes, since it
shut out someone who stays behind as the others go on.

**A code rule tried and dropped:** not asking about joining on a beat that names the person only after a preposition
("With Holt sworn to them, as Hilde tells it"). It blocked none of the 19 real joinings in the first and the old blind
set, but it would block "They set out with Oriel at their side", which is ordinary narration. Telling a claim from a deed
needs the beat understood, so it is left to the wording and to the mark that allows no claim-only join.

**The blind set is replaced.** Its 48 items were read by the one who rewords, so they are now a seen set, reported and no
gate. The gate is a fresh set, `companions-blind2.json` (48 items: 11 join, 15 no with 5 claim pages, 11 stay, 4 friend, 3
stranger, 4 enemy), written, labelled and copy-checked without the rewording session reading it, and committed before its
run. Two rounds of copy checks replaced 36 items; two readers who saw no labels agreed on every one.

**Every item names the party** (22 Dec, before the redesign's run; no label, line or beat changed): the members beside
the person when the page starts, by name and class, as play's own function writes them (`CompanionCheck.partyBeside`; the
play set is made by it). A beat may say only "a paladin".

**First rewording's run** (`20261222-024910-224-tune-w1`): failed. Joins 7 of 9, the claim-only join in one repeat of
two, betrayals 1 of 2 (one parting read as cold); partings 7 of 7, false partings 0 of 8, terms 6 of 7. The claim page
scored above a real joining (0.96 against 0.81), so no wording of the same YES and NO could meet both marks.

**The redesign, the last attempt** (agreed with the coordinating session before any run): the three questions are told the
party; the joining question has a third answer, CLAIM (others count them in, but nothing they do shows it), which joins
nobody; a parting must be for good again, and an enemy is known by the harm done, however calm. It may be tried on the ten
scratch pages (`companions-scratch.json`, by an agent that has not seen the sets; never a gate) at most twice. The first
try (`20261222-031335-224-scratch1`) read 8 of 10 right: a polite betrayal was a friend, and a joining shown by deeds only
was a clear NO, so both are worded by what is done. It also showed the third answer, then the word TOLD, with no odds at
all: the model splits that word after its first letter, which the odds reader ignores. CLAIM is one token. Then one
scored run on the first set, frozen. If joining misses again it is taken out of the story's hands, and the player gets a
plain choice instead; partings stand on their own if they meet their marks.

The second scratch try (`20261222-032929-224-scratch2`) read the same 8 of 10 right, the claims now at NO 0.99.

**The redesign's runs** (22 Dec, wording at `40193e23`):

| Mark | First set, `20261222-032949-224-tune-final` | Blind, `20261222-033058-224-blind2` |
|---|---|---|
| Joins found | 8 of 9 | **7 of 11: failed** (9 needed) |
| False joins | 0 of 20 | 0 of 15, 5 of them claim pages |
| Partings found | 6 of 7 | 10 of 11 |
| False partings | 0 of 8 | 0 of 11 |
| Terms right | 6 of 6 | 9 of 10 |
| Betrayals | 2 of 2 | 3 of 4, none as a friend |
| Answer mass | 0.999 | 0.9996 |

Joining fails its gate, and this was the last attempt. Nobody was brought in wrongly; joinings were missed, three of the
four on pages that show the choice by deeds with no speech (3 of 5 such pages missed). Parting meets every mark of both
sets. The blind set is spent for the joining question. The class set was not run.

**Ordinary pages, partings alone** (22 Dec, `20261222-034718-224-play`): passed. False partings 0 of 420, no page's YES
above 0.4, answer mass at least 0.995; 0.12 s a question (median, eval mode). The 26 joining items are no longer asked.

**If it fails.** The wording may change twice, against the first set only, each wording committed before its run. The
blind set is looked at once. After a rewording that follows a look at it, it is a seen set and no longer the gate: the
new wording needs fresh blind items, written in the same way (by an agent that has only the label rules, with a second
labeller) and committed before the run. The play set follows the same rule: the harvest script makes a fresh one from
another saved dev run. If the second rewording fails its gate, the questions are deleted, and Core and the Party tab
stay for another way of deciding.

**Closed: joining by story failed** (22 Dec, the coordinating session's decision). Its question, prompt and code are
deleted and it gets no more wording rounds. The sets keep their joining items for the record; `companions` now asks only
about the companions in them.

## 11. Proposal: "Ask Holt to join you" (for Ryan; nothing is built)

The player says outright whom they want, and code decides. No model judges whether anyone joined.

- **When it is offered.** A button beside each person who is here, awake, not Hostile, met by the party and named on a
  page, while no fight is on and there is room; also a slash command (`/recruit Holt`), so the turn skips the
  Interpreter. It is offered for all of them, not only those who may join: a button on some people only would tell the
  player who is in the arc, and by omission who the villain is (§5).
- **Who can say yes.** `Companions.joinProblems`, the rule already in Core (§3): the arc's people with `MayJoin`, never
  the owner of a front still to come or under way. Anyone else says no without a roll.
- **What code decides.** Friendly: yes, with no roll. Indifferent: a Charisma (Persuasion) check, DC 15, by the member
  who asks. On a yes, code writes `JoinParty` and the class pick gives a class to someone without one.
- **What the page says.** The answer is fixed before the page is written, as a check's result is. The Resolver and the
  Narrator are told it ("Holt agrees to join the party" or "Holt will not come"), and the page shows Holt giving it in
  their own words. The Party tab then lists them.
- **On a no.** They stay where they are and think no less of the party. They can be asked again once a day has passed,
  or once they have become Friendly, so a failed roll cannot be tried again at once.
- **What it fixes.** The four joinings the blind run missed: the player asks, so nothing is read from hints. It also ends
  false joins by a claim, since the player's words alone bring nobody in.
- **What it does not fix.** A page may still write that someone falls in with the party when nobody asked. The state
  will say they have not joined until the player asks.
- **What it needs.** A request change only on pages where someone is asked, so both cassettes should still replay; a
  small set of such pages to check that the page keeps to the answer; and the class set's run (13 of 16), not done yet.

**For Ryan:** is this wanted at all, and should a Friendly person come without a roll?
