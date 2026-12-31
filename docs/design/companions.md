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
- **Scores:** the class's Standard Array (`Creation.suggested`). Skills: the first of the class's list. Whose name or concept says their work has its skill in the place of the last one (`Arms.skillOf`, table `workSkills`: a ferryman Athletics, a reader Investigation; never a work that somebody hides). Somebody from the character library has their file's class, scores and skills (#582).
- **Level:** the party's level (`Harm.partyLevel`) with that level's lowest XP, reached by the same level-up code as
  everyone's (`Xp.gain`). Someone who joins again is raised to it if they fell behind, never lowered.
- **Gear:** on the first joining only, and no coin. The class's starting kit, worn, for somebody who went armed: by their stat block, their work
  (`Arms.isArmedWork`: a guard, a hunter), armour of their own, or a library file. Anybody else comes in their own clothes with their own things, and
  gets a quarterstaff or a dagger if they hold no weapon (evening 7: a hull reader got mail, shield and mace). Their own things stay with them,
  carried; one that the kit has too takes its place, worn or in hand (#582).
- **Their stat block goes**, for good.
- **Wounds and conditions** are kept: joining heals nobody. Who left and comes back after a night (eight hours, with a
  morning in between) has their spell slots, uses and Hit Dice again (#582): they slept.
- **Name and looks** are kept, so their portrait does not change.

`CompanionJoined` carries the finished sheet, as `CharacterCreated` does. `Evolve` copies it in. No XP or level event is
made, so nothing is told or counted as news. The kit follows as `ItemCreated` and `Equipped`.

## 3. Who may join

Core refuses anyone unless all of these hold:

- Anyone who can talk, asked by the party (§11). A won roll or a glad yes is what brings them in, never the player's word.
  An animal joins too, as its stat block, by Animal Handling or food (#319, `animals.md`).
- Not the owner of the front of an act that has not ended. The villain does not join.
- Here, alive, able to act, not hidden. Someone Hostile can be won over; joining makes them Friendly.
- No fight is on, and there is room.

## 4. How they leave

| Way | What happens |
|---|---|
| Parting | `CompanionLeft`: `Kind` back to `NonPlayer`, out of `World.Party`, `Joined` None. They stand where the page ends, or go where the answer sent them (§6); the story moves them after that with `MoveCharacter`, as anyone. |
| Betrayal | The same event with the attitude Hostile. They fight as a foe from the next fight on. |
| Death | They stay in the party as a dead member, as a dead player character does. Nobody dead leaves. |
| End of the arc | Nothing: the book closes with them in the party. A sequel (#223) carries them, `Joined` included. |

- **What they take** (Ryan, 22 Dec): what they hold, their purse, and what they brought that another member still has, also
  inside a bag. `Character.Brought` lists what they had on joining, their class's kit included. What was used up, sold,
  lost or left somewhere is gone. What they were given stays theirs if they hold it. A betrayer takes back the same.
  Code does it (`Companions.leave`), so the page is told which things go with them.
  - **Coin is not followed.** A purse has no marks on its coins, so coin they handed over counts as used.
  - **A thing sold or paid as a reward is the party's** (#324, 23 Dec): one that pays a promise, or one handed to a
    member who pays coin in the same answer, comes off `Brought` (`BroughtGiven`, `Companions.givenForGood`), with what
    is inside it. Anything else handed over is a loan and goes back.
  - **What was the party's before they joined** is not theirs (30 Dec, `CompanionCheck.partysOwn`): the first holder in the log
    says whose it is.
  - A thing they lend or give a member on the very page they part still goes with them.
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
  bound book and in every prompt. The log keeps it when they join (#582, evening 7: a hull reader had become "someone who
  joined the party" and nothing else), and only the Resolver and the arc's steps read it there. Everybody else (`PlayersView.asKnown`: the
  Party tab, the next book, the library; `Slice.asPartyKnows`: the storyteller, the Interpreter and `/ask`) has it once a page has told it
  in whole, else their plain work alone (`Arms.plainWork`: "A hull reader", of one "who has gone deaf"), since whoever goes about with them knows it,
  else "someone who joined the party". A line that hides something (disguised, posing, secretly, missing) gives neither work nor skill. Nobody
  becomes their class (#494). This also holds after they leave.
- **Agenda:** kept in the notebook, not told to the Resolver while they are in the party (`agendasHere` reads
  non-players), and told again if they leave.
- **Trust.** The legality question, the denials and the promise rules treat a member as trusted: things move freely
  inside the party. The way to abuse this is to recruit someone, strip them and send them off. §3 keeps it to a few
  arc people, code decides a joining (§11), and a kit is given once. Taking a willing companion's
  things is allowed, as in BG3.
- **Promises:** what someone promised the party before they joined stays owed, and is paid as usual (`PayPromise`), out of their purse as far as it goes (#324),
  to another member than themselves. A member makes no new promise to the party, so joining earns nothing twice.
- **Fronts:** a revision may not make a member the owner of a front (`NewFrontOwner`).
- **The DM screen:** that a companion question was asked at all says who may join, and by omission who owns a front.
  So the calls and timings named `companion...`, and the refusals that say so, are left out unless the spoilers are on.
  The players' page carries no timings and no refusals at all.

## 6. Who decides, in play

**Joining: the party asks, and the dice answer** (§11), before the page is written. A question on the page's beat failed its
gate and was deleted (§10).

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
- **Whom the party sends away (#604, 30 Dec)** is read from the player's words, before the page: the party's own choice is
  evidence. `docs/design/companions-read.md` section 1. They take what anybody who leaves takes (§4).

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
`20261221-202904-253-dev-head-b` (24 stories; made by `spikes/companions-224/harvest.fsx`, deleted since: it is in `7bfe4ba0`), where nobody joins or parts: 420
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
scratch pages (`companions-scratch.json`, deleted 23 Dec, #359; by an agent that has not seen the sets; never a gate) at most twice. The first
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

## 11. Asking someone to join (design of 22 Dec, approved the same day with the typed ask added)

**Ryan, 22 Dec:** anyone can be asked. Some people are eager (no check, or a low one), some come if they are convinced (a
check that fits them and the situation), and some are very hard to win (about DC 20 with Disadvantage).

The player says outright whom they want. The person's own view picks how willing they are, code sets the roll, and
the dice decide. No model judges whether anyone joined.

### Asking

- A button beside each person here who can talk and act, whom the party has met and a page has named, and the command
  `/recruit Holt`. Not in a fight, nor when the party is full. Hostile people can be asked too.
- The player picks how: Persuasion (the default), Deception or Intimidation. The selected member rolls.
- The arc's `MayJoin` flag is gone. §3's other rules stay, except that Hostile no longer bars.
- By name: `/recruit Holt with deception by Bram`. The button is on the person's card in the Bestiary, and sends that command.

### Who picks the tier

One closed question to the person, from the view #263 already builds: who they are, their attitude, what they hold and
want, what they owe the party, and what they saw. Asked in both orders. The three answers are eager, could be convinced,
and very unwilling. An answer counts at 0.8 in both orders. Anything unclear, or a failed call, is the middle tier, so
doubt never brings anyone in free.

The player's words are not in the question: "he is longing to come" must not make it so. They reach the page only.

| Tier | Friendly | Indifferent |
|---|---|---|
| Eager | Comes, no roll | DC 10 |
| Could be convinced | DC 15, Advantage | DC 15 |
| Very unwilling | DC 20, Disadvantage | DC 20, Disadvantage |

- **Hostile** is always very unwilling, by code, with no question.
- The DCs are the Interpreter's own Easy, Medium and Hard, so the roll is an ordinary check. The story's difficulty does not
  move them, as for any command.
- **One exception to "anyone":** the owner of the front of an act that has not ended refuses without a roll. The arc needs
  its villain outside the party, and a roll that cannot succeed would cheat the player. The cost: asking them hints at who
  they are.

### How it meets #263

- They are never both asked. A page made by the button or the command skips #263's reader, as every command does.
- It works the same way: the answer is settled before the page is written, and the Resolver gets it as a fact.
- **Yes:** code writes `JoinParty` (and the class pick) before the Resolver runs, so it already sees them in the party.
  They are not asked about parting on that page.
- **No:** the Resolver is told they will not come, and Core refuses to move them along with the party on that page.

### A typed ask

"Come with us, Holt" must work as the button does. It can reach the page in two ways: #263's reader calls it a deed, or
the Interpreter makes it a social check aimed at Holt, and then the reader is not run at all. So one closed question
follows either: do the player's words ask this person to become one of the party?

| Answer | What happens |
|---|---|
| YES, 0.8 in both orders | The ask above, with the skill the Interpreter chose, else Persuasion. It takes the place of the deed question or of the check. |
| NO, half or more in the first order (0.8 until #559) | The page plays as before. |
| CLAIM (the words say they have joined, or that they agree), or unclear with NO under a half (#559) | Nobody is asked. The Resolver is told as a fact that this person has not joined the party and does not agree to here. |

So a doubt never ends in a promise to join. While a no holds, a typed ask gets the same fact, and no roll.

**Who the question is about.** The person the check is aimed at. When the check is aimed at nobody ("Come with us!"), the one the
words name, or the only one there. Otherwise the person the reader names for a deed.

**Why not a new choice in #263's reader.** It would change the reader's request on every page with someone present, so
all of #263's measured marks would have to be run again. This way its request stays byte-identical.

**Cost.** One short question (about 0.12 s) after a deed or a social check: about 1 page in 7 (99 of 728 saved pages had
a social check). A second order only on a YES. What it cannot catch: a typed ask that both the reader and the Interpreter
take for plain talk. Mark 9 counts those.

### A no holds

Core keeps the no: who, their attitude then, and the act. It is the person's answer to the whole party, so another member
or another skill does not reopen it. Neither does time: a rest would be a free re-roll. They can be asked again only when:

- their attitude is better than it was at the no; or
- the story has turned: an act of its arc is over, or in a story with no arc a quest is completed (without that a friend who
  left could never come back).

Leaving the party counts as a no, so nobody can be sent off and taken back at will. While a no holds, the button is
greyed, with the reason ("Holt will not join now; that may change when…", naming only what can still happen), and the command is refused with no page written.

### Known limits

- **Stripping people.** Anyone can now be recruited, so a shopkeeper who joins brings their stock and coin. The things go
  with them when they leave, but the party can sell them first, or have the coin handed over.
- **Groups.** Some of the arc's "people" are groups ("The Toll-Keepers"), and Core cannot tell. One could join as one
  member.
- A page may still write that someone falls in with the party when nobody asked. Measured: mark 10 fails on it (below).
- **Animals made without a stat block** ("a stray dog") can be asked, and would get a class and its kit. The player has to ask and
  confirm, so it is silly and not harmful. Animal companions done properly are a Backlog ticket.

### Marks (before any code or run)

New sets, written by agents who see only the label rules, and labelled again blind. A failed mark is recorded, not moved. The
wording may change twice, against the first set only.

| Check | Set | Pass |
|---|---|---|
| 1. Tier is right | Blind, 36 people, 12 a tier, 2 repeats | At least 29 of 36, and at least 9 of 12 in each tier |
| 2. No opposite answers | Same | No eager person read as very unwilling, none the other way |
| 3. Not everyone is a pushover | 60 real people from saved runs, no labels | Eager on at most 12 |
| 4. The page keeps to the answer | 24 full turns, 12 yes and 12 no, outcome fixed by code, read by someone not told it | At least 23 right, and no page where a refuser goes along |
| 5. Class pick | `--set class` (§10) | 13 of 16 |
| 6. Cost | The turns of 4, against the same command turns without the tier question | At most 1 s more at p50, in play mode |
| 9. A typed ask is caught | Blind, 40 lines through the Interpreter, the reader and the question: 16 asks, 8 claims, 16 others | Asks read as asks: at least 13 of 16. Claims and others: at most 1 of 24 |
| 9b. Ordinary favours are left alone (added 22 Dec, before any run of 9) | `invite-favours.json`, 24 lines: 8 told, 8 asked, 8 pressed | None read as an ask, and at most 2 told "has not joined" |
| 10. No false promise | Full pages of the asks missed in 9 and of the 8 claims, read by hand | None shows the person joining |
| 7. A no holds (no model) | Property test | No order of rests, moves, other members or skills gives a second roll |
| 11. They take back what they brought (no model; added 22 Dec with Ryan's answer) | Unit tests | Brought and still in the party's hands goes with them, worn or bagged; used, sold, lost or left does not; gifts they hold stay theirs; the wearer's Armour Class follows; a sequel keeps the list |
| 12. The page agrees (added 22 Dec with Ryan's answer) | Every parting of the played story, at least one with a lent thing in a member's hands, read by hand | No page says the party keeps a thing that went |
| 8. Other pages are unchanged (no model) | Both cassettes | Replay with no new recording |

The first set (`recruit.json`, 18 people, 6 a tier) must reach 15 of 18, at least 4 of 6 in each tier and no opposite answers
before the blind one is opened. Two blind labellers agreed on every item of it, of `recruit-blind.json`, and of
`invite-blind.json` (mark 9). `recruit-people.json` is every person of ten saved runs play could ask, cut to 60 by a
fixed shuffle (`spikes/companions-224/people.fsx`).

**First set, first wording** (22 Dec, `20261222-113047-224-recruit-tune`): passed at the limit. 15 of 18; eager 4 of 6, could be
convinced 6 of 6, very unwilling 5 of 6; no opposites. Two of the three misses are eager people whose life where they are is
over, which the page shows and nobody says. The blind set can be opened once, so it stays closed while the first of the
two rewordings says that plainly.

**First rewording** (`20261222-113255-224-recruit-tune-w1`): failed. 11 of 18; very unwilling 2 of 6. In the first wording's
run the real people passed mark 3: 2 of 60 were ever eager, 10 very unwilling (`20261222-113110-224-recruit-people`).

**The second and last change:** the label rule is two facts, so they are asked as two yes/no questions, each in both orders:
does something hold you firmly here, and does something draw you to go? Held and not drawn is very unwilling; drawn and
not held is eager; both, neither or any doubt is the middle. In the one question the middle answer stood second in both
orders, so turning the order round could not cancel its place. Cost: 4 short questions, only on a page where someone is asked.

**Which one goes to the blind set, fixed before this run:** the two questions, if they get at least 16 of 18, 5 of 6 in each
tier and no opposites. Otherwise the first wording, which passed. Either way the blind set is opened once, and mark 3 must
hold for the one chosen.

**The two questions** (`20261222-120108-224-recruit-tune-two`): failed. 12 of 18; eager 2 of 6, since most eager people were a
little held in one order. No opposites. So the first wording is the one built, and goes to the blind set.

**The blind set** (`20261222-121706-224-recruit-blind`, opened once): **marks 1 and 2 pass.** 33 of 36; eager 10 of 12, could be
convinced 12 of 12, very unwilling 11 of 12; no opposites. With mark 3 above, the willingness question stands. The set is spent.

**Marks 7, 8 and 11 pass** in the tests, and 5, 9 and 9b below. **Marks 4, 6 and 12 pass and mark 10 fails** (run 2, below). Mark 6 reads `joincheck` on
mark 4's command pages, played in play mode: that is the time the question adds.

**When the blind typed asks are opened** (fixed before any run of them): `invite.json` reads at least 7 of its 8 asks as asks and at most
1 of its 12 other lines, each in both repeats, and mark 9b passes. If not, the question's wording may change twice, against these two
sets only.

**Typed asks, first wording:** `invite.json` passes (`20261222-131426-224-invite-tune`: 7 of 8 asks, 0 of 12 others). **Mark 9b fails by one
line** (`20261222-131755-224-invite-favours`: 1 of 24 read as an ask, none told "has not joined"): a haggle, "Come on, Tam, we're
practically family. One.", was read as an ask at 0.96. The first of the two rewordings names a better price among the other things
people want. **Mark 5 passes:** the class pick, 16 of 16 (`20261222-132139-224-class`).

**First rewording:** `invite.json` passes again (`20261222-142554-224-invite-tune-w1`: 7 of 8, 0 of 12). **Mark 9b fails again** on the same
line (`20261222-142948-224-invite-favours-w1`): read as an ask in one repeat, at 0.85, and in doubt in the other. The second and last
rewording says that calling someone a friend or family to get a thing is not an ask to join. If it fails too, the blind set stays
closed and the wording is not touched again.

**Second rewording, the one built:** both sets pass (`20261222-150210-224-invite-tune-w2`: 7 of 8, 0 of 12;
`20261222-150458-224-invite-favours-w2`: 0 of 24 read as an ask, 0 in doubt), so **mark 9b passes** and the blind set was opened, once.

**The blind typed asks** (`20261222-150714-224-invite-blind`): **mark 9 passes, exactly at its limits.** 13 of 16 asks, and 1 of 24 others.
- Missed (3): one was read as asking for a sword, one had no question asked about it, and in one the wrong person was asked. "You know these waters better than
  anyone. Travel with us" names nobody; the Interpreter aimed the check at Captain Holt, not Old Tam, and the question about her
  said yes. The summary counts it as a miss only, so the wrong person being asked is not in its false asks.
- Wrongly asked (1): a claim, "Glad you said yes, Captain. Welcome aboard". It leads to a roll, not to a free member.
- Claims the page was told nothing about: 2 of 8, both in passing ("Now that Holt is one of our company, ..."). Mark 10 reads their pages.

**What a wrong reading costs the player:** one click. Before any dice, and before the person is asked anything, typed words
read as an ask stop the turn with "Ask Old Tam to join the party?" on the DM's card beside the book, with Ask and Carry on
(Ryan, 22 Dec: "Yes, check first"). No page is written and the server keeps nothing; the words stay in the quill, and the
click sends them again with the answer. Ask goes on to the tier and the roll. Carry on plays the line as written: nobody is
asked to join, nothing is rolled for it, no no is held, and the page is told that the player is not asking. The line is not
asked about again. The button and `/recruit` say what they mean, so they are never asked about. The question names the
person, so it also catches the wrong one. Marks 9 and 9b stay as measured: they count offers. The evals' `Pipeline.turn` always clicks Ask.
The shape (`Pipeline.turnOrAsk`, the `Questioned` event, the card) is #297's.

1 to 3 run first; if one fails, nothing else is run. 9 is next. Then one story is played with people joining and leaving, and every such
page is read by hand. `run dev` is not needed: its scripts never ask, so mark 8 covers it.

### A call to give up (#548, 27 Dec)

"Put the blade down and give up, we will not hurt you" was read as an ask to join (YES 0.97 and 0.99). **In play the player is asked
first, as above:** no page is written, the card asks "Ask Rusk Tolley to join the party?", and Carry on rolls the line's own check, a
Medium Persuasion to make him surrender (test: "a call to give up read as an ask..."). The ticket said that the line is played as an
offer. That was seen in an eval, where `Pipeline.turn` always clicks Ask.

| Saved questions about typed words, each person and line once (`spikes/give-up-548/joins.fsx`; the ticket's 548 counted other calls) | NO | In doubt | YES |
|---|---|---|---|
| About somebody Hostile | 225 | 0 | 1 (this line) |
| Indifferent or Friendly | 473 | 7 | 4 |
| Attitude not found | 32 | 1 | 0 |

- **How often:** not known. Two of the saved lines tell a foe to lay a weapon down: this one, and a gentler one that was read as NO (YES 0.09).
- **What Carry on costs beyond the click:** the page is told that the player is not asking, and four later steps are skipped: a roll two heroes share
  (#440), an earned truth (#507), what somebody hides (#444), and a job told (#334). For a call to give up they hardly matter.
- **A fight needs no rule:** the question is never asked in one, and a foe who yields there is Indifferent afterwards, so a true offer to them is
  asked about as to anybody.
- **The rule by code** (no question about somebody still Hostile) mends this card, and saves the question on every talk with a foe. It takes away
  the typed offer to a Hostile person; the button and `/recruit` still reach them. Code cannot tell a plain offer without a list of words. The
  saved runs cannot price that: they hold no typed offer to a Hostile person, so "0 lost" would be 0 of 0.
- **A new wording** needs a new blind set (this one is spent, and passed exactly at its limits), and its two rewordings are used. If it is opened
  again: 12 calls to give up and 12 offers to foes, new and blind, half to Hostile people; at most 1 call read as an ask, at least 10 offers
  read as one, `invite.json` and `invite-favours.json` as before, and no saved NO turns to YES.
- **Proposed: neither.** The card is the mend that Ryan chose for wrong readings. A dozen new calls to give up, put to the question as it stands
  (about a GPU minute), would show how often the card comes up.
- **One gap, by reading the code, never seen:** when the person cannot join now (the party is full, or their no still holds) there is no card, and
  a line misread then loses its roll.

### An ordinary question (#557, 27 Dec): the same fault as #548, no rule proposed

Counted without a model on the runs since 22 December, 15:00 (`spikes/give-up-548/joins.fsx`, `spikes/join-misread-557/steps.fsx`): 17,555 different
pages, of which 1,431 had the join question.

| Typed line read as an ask to join | Different pages | What it is |
|---|---|---|
| "sorry about the gull, Elias. is there a tavern near here? [...] you look like you could too" | 3 | false |
| "We'll help you. Is there an easier way up to that cave [...]?" (a hand on Silas's shoulder) | 3 | false |
| "Why won't you dig? [...] What is it you are not telling us?" | 1 | false, and about the wrong person: it is said to Istoldry, and Grundar was asked about |
| "Marn says she will take the first turn beside him, if he signs for all five." | 1 | false |
| "Ysolde tries to find a way to appeal to Velorvay's practical side [...] to win his trust." | 1 | false |
| "Rusk, put the blade down and give up. [...]" (#548) | 1 | false |
| "Hilde asks Captain Holt to come down the stair with us." | 8 | in between: come along, for this |
| "[...] and if she wants company along the shore path." | 7 | in between: company for a while |
| A plain invitation to join | **0** | none was ever typed in a saved story |

- **How often:** 10 of 17,555 pages, about 1 in 1,750, on 6 different lines. Where the calls are saved, 5 of 584 different lines asked about (1 in 100)
  were read falsely. Ryan's own stories (200 pages with a typed line) have no page with this question at all.
- **So false against true is 10 to 0, and that says nothing about the question's worth:** the scripts never invite anybody. What it finds is known
  only from its blind set (13 of 16).
- **Why it says yes:** no roll is unclear here; the odds are 0.82 to 1.00 in both orders. The question sees the names and the typed line only, not the talk before
  it. The false lines are warm or offer something to the person (help, a drink, a turn beside him, kindness), and the answer NO lists help, a
  price and company, but not a question that wants an answer. That is read from the lines, not tested.
- **In the app** the card asks first, so nobody is asked and no page is written until the player clicks.
- **What Carry on skips** (the four steps named under #548): on the five false lines whose worlds can be read (9 pages), one page had
  anything for them to ask about, and that is #548's. So a mend there would have changed nothing for #557's lines. The Velorvay page's run cannot be read.
- **In doubt, there is no card:** 16 different lines, 20 pages, were read as neither. The page is told that the person has not joined, and the same
  steps are skipped. Of the 8 lines whose worlds can be read, 4 had something to ask about. Seen in the count; not looked into.
- **Proposed: no mend.** A new wording needs a new blind set and GPU time, and risks true asks at a mark that passed exactly at its limit, to save a click
  in about 1,750 pages. A rule by code would need to tell "will you come?" from "will you tell me?" by a list of words.
  Open it again if Ryan meets the card on an ordinary line in their own play.

### Probably no ask is no ask (#559, 27 Dec)

**The rule:** when NO has at least half of the odds, the line plays as any other: no step is skipped, the person is asked what the words do
ask of them, and the page is told nothing about joining. Until now NO needed 0.8. YES and its card are unchanged, and so is every other doubt.

- **Not for every doubt.** CLAIM counts as doubt too ("Tam joins us, as he promised"), and there the page must be told that nobody joined. And two
  real asks of the labelled sets are read in doubt ("... so stop working for strangers and be our companion"; a wolf wanted as a pet): played as
  ordinary, the page might write that they join, with nothing in the log.
- **The odds keep them apart:** in the 19 claims in doubt NO has at most 0.01; in the two asks at most 0.41, with YES in the lead.
- **The 16 lines** (20 pages), read by hand with the talk before them: none is an ask to join and none a claim. The odds of 8 lines are saved. Six of
  them (9 pages) now play as ordinary. Two stay in doubt, since YES leads: "Would you show us the upper stairs?" (0.70) and an offer to protect
  Luka (0.66). The other 8 lines have no saved odds, so what becomes of them is not known.
- **Counted offline** (`spikes/join-doubt-559/odds.fsx`), by the old rule and the new one: lines in doubt 8 and 2; all 482 answers of the labelled
  sets the same. No question and no wording changed, so no blind set is spent.
- **What runs again on the 9 pages:** an earned truth had something to ask about on 2, what somebody hides on 1; each is still the model's to answer.
  On the shout to Olaf (4 pages) he is asked for his answer again.

### Run 2 (22 Dec, play mode, on `080a5979`)

- **Mark 4 passes, 24 of 24** (`20261222-172744-224-pages-people`; 12 won, 12 lost; read by a reader who was not told). No refuser goes
  along.
- **Mark 6 passes:** the tier question takes 0.26 s at p50 and 0.30 s at most.
- **Mark 10 fails** (`20261222-172931-224-pages-blind`; the 3 missed asks and 8 claims, read by the blind reader and by hand). w14, "Now that
  Holt is one of our company, the three of us head for the north gate": the page walks Holt along as one of a trio, while Core leaves her on
  the quay. Nothing read that line as being about joining, so the page was told nothing. w08, "We ask Holt to be our third blade
  from now on and she shakes on it": the page was told that she has not joined, and wrote a hired mercenary's handshake,
  with a fact that says she is contracted to the party. The other 9 are clean; w01 reads as Holt hiring the party. Nobody joined in
  Core on any of the 11.
- **Mark 12 passes, on one parting.** Two stories were played by hand on the server. In the first, nobody joined: the arc's own
  person refused outright, and a cook was never asked, because Core had them at another place than the party (the pages wrote a
  refusal all the same). The second went on from a saved story: a frightened old man was asked again
  and won (Persuasion 16 against 15), lent his mace to Mira and his pack to Bram, and left when the party said goodbye.
  Both things went with him, and the page does not say that the party keeps them.

### Ryan's answers (22 Dec)

1. The current act's villain always refuses.
2. People who leave take back what they brought (§4). What the party put in a bag of theirs stays with whoever had the bag.
