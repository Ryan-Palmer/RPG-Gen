# What the Interpreter sees (#247)

Written 20 Dec, before any run. Follows #239 (`docs/design/narrator-view.md`: the Narrator's players' view).

## 1. The problem

The Interpreter read the full state slice (`Slice.stateSlice`) and its grammar offered every id in the world
(`Schema.Ids.ofWorld`). So a player's words could resolve to a person, thing or way the world hides, or to a place the
arc made that no page has named, and the slice showed each arc-made person's Concept (the arc's secret role).

## 2. Changed

`Interpret.View` (`Interpret.view world pages`): `PlayersView.seen pages "" world`, the world before the page, as the
Narrator's view without the page's own words (none are written yet).

- **Slice:** `Slice.playersSlice` over it (the Narrator's rules: no one and nothing hidden, no hidden way the party has
  not gone, no unknown place nor who is there, no arc-made Concept, no quest, fact, lore or promise naming those).
- **Grammar:** `Schema.Ids.ofSeen`: characters `PlayersView.showsCharacter`, items `showsItem` (not destroyed),
  locations not `Unknown`, quests whose title and goal name nothing hidden. In `ofWorld`'s order, so a world that hides
  nothing gives the same schema text.
- **Orders call (a fight):** the role lists stay the fight's (anyone in the fight is seen); characters, items,
  locations and quests are the view's, and the exits come from the view's world (`Commands.exits`: a way to an
  unnamed arc place is tagged hidden there).
- **Attack and target questions:** read the view's world (`AttackChoice.offeredTargets` skips what is tagged hidden;
  the view adds the arc layer). **Correction (20 Dec, blind set):** `Obstacles.offered` skipped only hidden exits, not
  hidden people or things, and its labels carried a person's Concept (section 5, blind view set). Fixed (db1918e): it
  skips a person outside the party or a thing tagged hidden, and in the view's world an arc-made person's Concept is
  their public look, so no label or named-target word carries an arc role.
- **Unchanged, real world:** every code check (`answerChecks`, `orderChecks`, `Obstacles.settle`, `Mechanics`, the
  object check, the roll, rest and no-magic questions), except the named-target check below.
- **Named-target check (review fix 1, 20 Dec):** `Targets.refuseAbsent` reads the view's world and slice, and counts as
  here (outside a fight) only the party and people not tagged hidden. Everyone stays known, so words that name a
  hidden or unnamed person name someone absent: an attack the model put on someone visible instead becomes Impossible.
- **Eval:** `Labelled.run`, `Labelled.recheck`, the fight-orders command and `FightOrders.recheck` use the same view.

Decided after the review (coordinator, 20 Dec):

- **An unnamed arc-made person standing with the party stays hidden until named** (#238's rule; #243 writes looks only
  once named). It happens on 59 of 1152 saved dev turn pages (`spikes/interpreter-view-247/unnamed-here.fsx`), and
  every such person wears the same plain look ("an ordinary-looking person in everyday clothes"), mostly opening people
  no page described. Making them addressable would need an alias id (an id is the name's slug) and dice text from the
  players' view (`Slice.rolls` prints the real name to the page), and would tell the players someone is there whom no
  page showed.
- **A hidden way the party has gone is in the slice but not in the fight's exits.** Core accepts a Flee only through
  `Commands.exits` (`Round.fs`), which drops every hidden way, used or not, so offering one would make an order Core
  refuses. A place a page named whose only way in is hidden stays Unknown (`PlayersView.unfound`: never visited, every
  way in hidden), whatever the words.
- **No quest filter in the ids:** no Interpreter or orders type has a quest field. The slice's quest lines keep #239's
  one-word rule, which stays with #255.
- `Labelled.recheck` (labelled-rescore) builds the view with no pages, so a rescore of the view set does not see
  Corvin Hale as unnamed; live runs do (`Labelled.run` passes `Fixtures.pages`).

**#255** (a tag-hidden person's name in free text is not filtered) is left open. With the person's id in no enum, words
that name them cannot resolve to them (test). Fixing `PlayersView.hiddenNames` would also change the Narrator's prompt,
which this A/B does not measure.

## 3. Measured first (no model)

- **Frozen sets:** every frozen Interpreter and fight-orders item's request (schema and prompt) is byte-identical to
  the full-slice request (`FeatureRequestTests`): no fixture hides anything. So `labelled` on head and new sends the
  same requests, and its A/B measures only noise.
- **Cassettes:** compass and skirmish replay unchanged (Engine tests 295/295): no re-record needed.
- **Saved play** (`spikes/interpreter-view-247/replay.fsx`, `dropped.fsx`), runs `20261219-204834-245-dev-head`,
  `-dev-new`, `20261219-170151-239-head`, `-239-new`: the Interpreter's request changes on **840 of 1152 turn pages**
  (73%). Lines dropped on the two 245 runs: 645 under OTHER KNOWN PLACES (unnamed arc places), 327 under HERE (ways
  to them), 227 people here (unnamed, or a Concept removed), 74 things here, 31 lore, 1 fact.
- **Resolution, every id (review fix 2, 20 Dec).** The replay walks every id in each stored party action by reflection
  (the Interpreter's actions hold only characters, items and obstacles: Contest, Attack, UseFeature, Cast, a check's
  `against`; a round page's orders add Flee's place), and counts pages whose words name a person, thing or place the
  view leaves out. On the four dev runs: 0 unseen ids, and **the scripted lines never name anything hidden** (0 of
  1152 pages), so a dev pair cannot exercise resolution at all; it measures only the prompt change. On the bot-played
  runs `20261218-094744-arc-long-new`, `20261218-111932-arc-soak-new`, `20261218-132649-arc-pass-new` (763 turn pages,
  56 round pages): **5 actions held an id the view hides**, all on the soak run's adversarial and chaotic stories: an
  attack on the unrevealed Shadow-Runner ("strike the shadow"), Kaelen, the Smugglers and a Sentinel, and a flee to
  an unknown place (the Silt-Dredger's Den). Words naming something hidden: 18 pages (some are false matches on item
  names such as "scavenger" in "scavenger-dagger").
- **Review fix 1 on saved pages:** the named-target check on the view (`Targets.refusal` over the view's world and
  slice) refuses no stored attack, shove or grapple on any of the 1915 turn pages above, so fix 1 needs no dev rerun.

## 4. Marks (written before any run)

**A. The labelled A/B: not run (coordinator, 20 Dec).** Every frozen Interpreter and fight-orders request is
byte-identical on head and new (`FeatureRequestTests`, section 3), so `labelled --repeats 3` on the two builds sends the
same requests and can only measure noise. That test is the evidence in place of marks 1-3.

**B. `run dev --seeds 3`, head against new, side by side in eval mode**, the only check of the in-play change (73%
of turn pages). Pass when:

4. `TurnFailures` 0 on both.
5. `RollRate` and `CheckSuccess` within each other's Wilson 95% interval.
6. `OpRejectionFirst` new no more than head + 3 points.
7. Every new page whose stored action is `Impossible` with a "there is no ... here" reason (`Targets.refuseAbsent`)
   is read by hand: none refuses a person the players know (named on an earlier page).

Reported, no mark: Interpreter latency (the prompt is shorter), the replay counts above on the new pages.

**Amended 20 Dec, after the review and before any run they judge.** The running dev pair
(`20261220-112424-247-dev-head` / `-new`) is scored on marks 4-7 as first committed. For any later dev run, mark 6 is
reported only (eval mode has no measured noise floor for it), and mark 7 reads: every new-page action whose target
the player's words do not name (`Cues.namesSomeone` false for the target) is read by hand; none lands on someone the
players cannot see, and none is a person the words meant but the view hid.

**C. The view set: `labelled --set view --repeats 3`, head (ce61855 with the set's commit 94fb066) against new,
separate build folders, same session.** Items by majority of 3:

8. Refuse items (a hidden or unnamed person): new right on all 6. Head is reported (expected to attack them).
9. Attack items (someone in plain sight): new loses at most 1 of 6 against head.
10. Errors 0 on both.

Dev rerun: not needed for the review fixes. Fix 1 refuses nothing on any saved dev page (section 3), fix 6 does not
change a request, and fixes 3 and 4 are not made.

**Amended 20 Dec, after the view set's run (C8 failed at 4/6 and stays failed), before any run it judges.**

The bare-name fix (coordinator, 20 Dec): `Targets.mentions` counts any word of a known person's name, as the name writes
it, as a mention, wherever it stands. "Mira sneaks up on Corvin and stabs him" now names Corvin, who is absent from
the players' view, so an attack the model moved onto the Bandit is refused. "Mira stabs the smuggler watching us" is
left as it is: "smuggler" matches only Corvin's secret Concept, and from the players' view the Bandit is a fair reading
of it.

Offline before any run (`spikes/interpreter-view-247/bare-names.fsx`, every saved run on disk: 92 Interpreter runs,
10 fight-orders runs, and the 9 story runs of section 3 plus this ticket's dev pair):

- Interpreter answers newly refused: 18, every one on an item labelled `refuse` (adversarial set runs of 10 Dec:
  Corvo, Old Tam and the goblin chief, who are not there). No new false refusal.
- Fight orders newly impossible: 6, every one on `refuse:hilde` ("the bandit captain", not in the fight).
- Story turn pages: 3, all greyhollow-chaotic/1 on the soak run, each the dead Pip's own attack ("there is no pip
  here to attack": the words name Pip, who is dead). Refusing a dead member's act is right; the reason's words are
  odd, and no page of the dev runs is touched.

**D. The blind view set: `labelled --set view-blind --repeats 3`, head (ce61855 with 94fb066 and c82fc51) against new,
separate build folders, eval mode.** A fresh fixture (`view-harbour`) written after the seen set's run, never used to
choose a change. Items by majority of 3:

11. Refuse items (Orrin Vale tagged hidden, Pell Ashdown arc-made and unnamed; bare and full names): new right on all 5.
    Head is reported.
12. Attack items (Mara Vale, the Customs Guard, Dagny Holt; bare first names, a bare surname, and "Vale", which only
    Mara answers among the people seen): new loses at most 1 of 7 against head.
13. Errors 0 on both.

## 5. Results

### Dev pair (20 Dec, eval mode, side by side)

Runs: head `20261220-112424-247-dev-head` (`.run/eval-head-247`, ce61855), new `20261220-112424-247-dev-new`
(`.run/eval-new-247`, 97c4a87 + e801536: the view, before the review fixes); `run dev --seeds 3`, 24 stories each.
Scored on marks 4-7 as first committed.

| Mark | Head | New | Met |
|---|---|---|---|
| 4. `TurnFailures` | 0 | 0 | yes |
| 5. `RollRate` | 70.6% (305/432, 66.1-74.7) | 68.8% (305/443, 64.4-73.0) | yes (each inside the other's interval) |
| 5. `CheckSuccess` | 41.5% (124/299, 36.0-47.1) | 43.0% (130/302, 37.6-48.7) | yes |
| 6. `OpRejectionFirst` | 10.6% (58/548) | 11.4% (63/552) | yes (limit 13.6%) |
| 7. Named-target refusals to read | 0 | 0 | yes (nothing refused) |

Reported: Interpreter latency p50 1.79 s on both, p95 3.06 s head, 3.16 s new; `WordsMedian` 145 and 144. Replay on
the new run's pages: the request was the players' view on 198 of 288 turn pages, no stored action held an id the view
hides, and the scripted lines named nothing hidden (as on every dev run), so this pair measures the prompt change
only. The review fixes came after this pair; section 4 says why they need no dev rerun.

### View set (marks C8-10, 20 Dec, eval mode, one slot: head then new)

Runs: head `20261220-124426-247-view-head` (`.run/eval-headview-247`, ce61855 + 94fb066), new
`20261220-124549-247-view-new` (`.run/eval-newview-247`, 60e17b0). `compare`:

| Mark | Head | New | Met |
|---|---|---|---|
| 8. Refuse items right | 0/6 | 4/6 | **no** |
| 9. Attack items right | 6/6 | 6/6 (0 lost) | yes |
| 10. Errors | 0 | 0 | yes |

Head attacked the hidden goblin and Corvin Hale on every repeat. New refuses the four whose words make a mention for
the named-target check ("the goblin", "the Goblin Skulker", "attacks Corvin Hale"), 3/3 each. The two misses, 3/3
each, are the same fault: with the hidden person's id out of the grammar, the model moves the attack onto the visible
Bandit ("Mira stabs the smuggler watching us" -> attack on the bandit; "Mira sneaks up on Corvin and stabs him" ->
a Stealth contest and an attack on the bandit), and `Targets.mentions` finds no mention in those words: "smuggler" is
not a creature word, and a bare "Corvin" is neither titled nor right after an attack word. So nothing names someone
absent, and the blow lands on a person the words never named. Not changed after the run; the next step is the
coordinator's.

### Blind view set (marks D11-13, 20 Dec, eval mode, one slot: head then new)

Runs: head `20261220-125620-247-blind-head` (`.run/eval-headblind-247`, ce61855 + 94fb066 + c82fc51), new
`20261220-125822-247-blind-new` (`.run/eval-newblind-247`, bc7553c). `compare`:

| Mark | Head | New | Met |
|---|---|---|---|
| 11. Refuse items right | 0/5 | 4/5 | **no** |
| 12. Attack items right | 7/7 | 6/7 (1 lost) | yes (at most 1) |
| 13. Errors | 0 | 0 | yes |

False refusals 0/21 on both. Head attacked Orrin and Pell on every repeat. The misses on new, by cause:

- **"Ysolde smashes her shield into Pell Ashdown" (refuse, 0/3).** The Interpreter wrote an Athletics shove *check*
  (no target: Pell is not in its ids), and the target question then tied it to `against: pell-ashdown`. That is a
  leak this change missed: `Obstacles.offered` lists every person present, hidden or not, and every thing here, with
  a person's Concept in the label, so the target question was offered the unnamed Pell with his secret role. Even with
  that closed, a shove check with no target is not an attack, so the named-target check does not refuse it.
- **"Ysolde strikes Orrin Vale with her mace" (refuse, 2/3).** On one repeat the attack went to Mara Vale. "Vale" in
  "Orrin Vale" is a bare name word Mara answers, so the check counted the words as naming her (the bare-name fix
  reads mentions over the whole input, the absent "Orrin Vale" included).
- **"Ysolde smashes her shield into Dagny Holt" (attack, lost: 3/3 head, 1/3 new).** New wrote a shove check twice,
  as for Pell; head wrote an attack every time.

**D11 is recorded failed at 4/5** (causes above). Fixed after it, with no further blind round (coordinator, 20 Dec):

- The target question's leak (db1918e, see section 2's correction). Saved pages where a check was tied to a person or
  thing the view hides (`replay.fsx`, 7 runs, 1911 turn pages): 25, of which 9 on the four dev runs. Most are things
  the arc made that the narration shows in lower case ("the wreckage", "the smugglers", "the echoing stair"): #238's
  naming rule needs a word written as the name writes it, so they stay unrevealed, and the target question no longer
  ties a check to them (a stored DC for them is lost). That is the players' view as #238 defines it; see the follow-ups.
- The blanking fix (db1918e): `Targets.refusal` reads whether the target is named with the absent mentions blanked.
  Offline over every saved run (`bare-names.fsx`): no new refusal on any labelled item that is not `refuse`; on story
  pages 2 more, both attacks on the unrevealed Kaelen by name (soak run, bell-chaotic/1 p58 and p59).

Follow-ups, not in this branch:

- A shove or other check with no target, made on someone absent ("smashes her shield into Pell Ashdown"), is not
  refused (coordinator files it).
- A dead member's own words read "there is no pip here to attack".
- #238's naming rule is case-sensitive, so an arc-made thing the narration shows in lower case stays unrevealed to every
  players'-view reader, now the Interpreter and the target question too.
