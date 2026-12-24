# Side jobs: a reason to go somewhere and meet somebody (#272)

**Since 24 Dec sections 2 to 4 are replaced by `jobs-place.md` (Ryan: jobs start from a place and its trouble). The record of the samples here stays.** **Status (24 Dec): the ten sample jobs failed their marks (section 9).** Ryan said yes to the design on 23 Dec ("let's go with it"), with play testing at the end. It replaces the five-part job, whose drafts failed three times
(`side-quests-in-play.md` §8), and the one-event job proposed after it (in git at `d9951a80`).

Ryan, 23 December: jobs "could be 'deliver something to person x' / 'fetch something from place Y' but could also be richer, in world
things. 'Sneak into place Z and get info about event K' etc. I'm not sure 'one event' or 'five parts' really fits. Rich world
building and a reason to go places and meet people with exciting events etc."

## 1. In short

- **A job is a few facts, not a story.** Code picks them. The model writes the names, one line of why, and the words of the offer.
- **Everything in it is real in the world** from the moment it is offered: the place can be walked to, the person lives there, the
  thing lies there.
- **Nothing says how it will go.** No obstacle, setback, climax or clue is written ahead. The place and its people answer what the party
  does, as on any page.
- **It ends when the world says so:** the parcel is in her hands, the boy is home. Then the giver pays.

## 2. The facts

| Fact | Who makes it | Does the player know? |
|---|---|---|
| **Giver**: somebody in this town. A notice is signed, so there is always a person who pays | code | yes |
| **Task**: one of the nine below | code | yes |
| **Object**: a thing, a person, a creature or a question | code picks it, or has it made | yes |
| **Place** it leads to | code: one the party has not been to, near ones first | yes, in the journal and on the map |
| **Who is there**, and what they want | code picks a want from a list; the model words it | only on meeting them |
| **Why it matters** to the giver | the model, one line | yes, if they ask or are told |
| **How**: unseen, unharmed, or as you like | code | yes |
| **Twist**: one from a list, or none (about half the jobs) | code | no, until a page shows it |
| **Tie**: something the story already holds, or none | code | no, until a page shows it |
| **Pay**: thanks, small, fair or rich | code, from the task and the twist | yes |

**The tasks, and what ends each one**

| Task | Done when | Who decides |
|---|---|---|
| Deliver a thing to somebody | they have it | Core |
| Fetch a thing | the giver has it | Core |
| Bring somebody (escort, or find and bring home) | they are at the place | Core |
| Hunt a creature or an outlaw | it is dead; or it is gone for good | Core; or the quest check |
| Find something out | the giver has been told | the quest check |
| Win somebody over | they agree | the quest check |
| Make peace between two people | both agree | the quest check |
| Guard somebody or something | the danger is past | the quest check |
| Put something right | it works again | the quest check |

"Sneak in" is a **how** and not a task, so it can go with fetch, deliver or find out. The **quest check** is the question the game asks
today when a page wants to complete a quest: is the goal met? No new question is needed. It stops an early end, but it cannot
see a job that is done and that no page marked. That gap stays for the last five tasks and is to be counted in the first run.

**The twists** (first list; it needs more rows, or jobs grow alike, as #327 found with its tables)

1. Whoever has it has a good reason to keep it.
2. Somebody else wants it too, and is on the way or there already.
3. The giver has left something out.
4. It is not what the giver thinks.
5. The person you came for does not want to come.
6. Somebody there knows the giver, and not fondly.
7. The place is closed to strangers.

**The ties.** One job in three, where the story has something to tie to: the villain's next step, somebody the party has met, or a place they have been. A tied job can teach the party
something true about the main story. It never needs a person or thing that the main story still needs, so no job can break it.

## 3. How it runs

1. **The party comes to a town.** Code rolls two or three jobs. It uses people, places and things that are there and makes what is missing.
   One model call words each (all in one call until 24 Dec, section 10).
2. **They hear of them and take one, or none.** Built. A job they leave can wait for ever. Its place and people stay in the world.
3. **They go, by any way they like.** On the road and at the place, #336's waiting events and #348's travel may bring something of their own.
4. **At the place,** the page's note holds the facts for that place: who is there, what they want, and the twist. Nowhere else.
5. **It ends in the world.** Code sees it after the page and completes the quest. The giver's promise is made, and paid when the party is back.

**No second model call when a job is taken** (it took 12 s at the 95% mark). Several jobs can be open at once, since each is only facts at its own place.

## 4. What today's stories hold

A job made of what is already there needs things to be there. In 61 saved stories (`spikes/side-quests-272/what-is-there.fsx`, no model),
after eight turn pages:

| In the world, and not the party's | Middle story | Stories with none |
|---|---|---|
| People and creatures that are not hostile | 1 | 18 of 61 |
| Of them, somewhere else than the party | 0 | 36 |
| Places never visited | 1 | 20 |
| Things lying somewhere else | 0 | 37 |

**So today "let one new thing be made" is not enough.** A job in these stories mostly needs a new place, the person there and often the
thing. All three are made when it is offered. That is also the gain: each town the party asks in adds up to two places with somebody in
them, taken or not. With #327's world, code finds them there and makes nothing.

**Limits, agreed with #327's session except the second:**

- **A job is read from a want, never from a secret,** or the offer would tell the secret. A secret can be the twist, or the answer to a "find out". A want that a job
  has met is not offered again.
- **At most one new place a job, and two a town.** What is missing (the person, the thing) is made at that place. What is there is used first. #327 asked for one new part a job; with
  the counts above, that would leave a new place with nobody in it. A refused job's place stays in the world.
- **A job never takes** the act's true or believed place, or a thing that an event names. Nor does it bring, hunt, win over or make peace with a person whom an event names: the event
  must find them where it left them.
- A place where one of the act's events waits is a good target, but the job never says that anything is there.
- Pronouns of people made for a job come from #323's roll.
- If a long story later has a region for each act, a job stays in the region it was given in.

- **#327's world is not certain,** so jobs must be good on today's stories alone. If it comes, its people's wants keep the ids of what they are about, and code reads jobs from
  them: "to get back *a thing*" is Fetch. On its fixed map a job adds no place, or only a hut or a cellar inside one.
- **#336:** jobs need no event of their own, so its record needs no case for jobs. A job may lead to a place where one of the act's events waits, never to
  the act's turning point.
- **#340:** the place has its name on the map when the giver names it.

## 5. What stays and what goes

| Built in slices 1 to 4 | |
|---|---|
| Towns with jobs on offer, taking one, choosing between several | stays |
| **Pay** | stays. The promise is made when the quest is completed |
| **Serving** (whose story a page belongs to) | goes. There are no clues or beats to share out |
| **Arrival** | goes. The people are at their place already, so nobody has to be brought |
| The draft of a job, its shapes, clues, checks, stages and its own cast | goes |

| Lines, counted by function (an estimate) | Goes | New |
|---|---|---|
| App | about 1,050 | about 550 |
| Tests | about 1,000 | about 400 |

No saved story holds a job, so the old events can go too. The new lines are mostly the tables, the roll, making the parts, and the end checks.

## 6. What I am least sure of

- **Will a page play a twist well** when it only gets a line about it? This is the first thing to test, on the six jobs below.
- **Will jobs grow alike?** Nine tasks and seven twists are few. The variety must come from the people and places.
- **A quiet job may be a dull page.** The plain delivery leans on the place and the person being worth meeting.

**First test, if Ryan says yes** (marks to be written before it): about ten rolled jobs worded by the model, read by a fresh reader, then
each played for a few pages. I ask for the GPU time then.

## 7. Six jobs

Made up by hand. *Secret* is what the player does not know at the start. The play is one way it might go, not a plan.

### 1. Deliver: A Cake for the Lamp-Keeper

| | |
|---|---|
| Giver | Marrit Oake, baker on the quay |
| Task | Deliver a honey cake to Joss Fenner |
| Place | Gull Light, over the causeway, one way from here. New |
| Why | He is her brother. They have not spoken since they buried their father |
| Pay | Small |
| *Secret* | Joss wants to leave the light, and nobody will take it on. Twist: none. Tie: none |

The tide is out and the causeway is weed and puddles. The rogue asks what is in the box, and the ranger tells him to leave it alone. Joss opens
the door with a lamp-rag in his hand. He sees the baker's knot on the string and does not take the box.

"Is she ill?"

The cleric says no, she is well, she only thought of him. He laughs at that, not kindly, then cuts the cake in five. He takes them up to the
gallery while they eat. From there the party sees the whole coast: a chapel with no roof, smoke in the dunes where nobody lives.

The cake is delivered, so the job is done. But the bard asks why he has a packed bag under the stairs. He tells them. Now they can carry that
back to Marrit, or keep quiet. She pays them either way. It is the news that she waits for.

### 2. Fetch: The Surgeon's Case

| | |
|---|---|
| Giver | Ilse Brandt, surgeon in Stonebridge |
| Task | Fetch her case of instruments |
| Place | Rusk's pawnshop in the Salt Market, two ways from here. New |
| Why | A child is to be cut for the stone on Friday, and she will not do it with kitchen knives |
| Pay | Fair |
| *Secret* | Petter Rusk has the case. He wants it known that he deals honestly. Twist: he has a good reason to keep it. Her own son sold it to him, and signed for it |

The case is in the window, with a price on it. Rusk names the sum, and it is too much. The fighter says that it was stolen. Rusk goes red, brings out his book,
and turns it round for them. The name in it is Brandt.

"Not hers. The lad's. Twice he's been in this month."

The party can pay, or haggle, or come back at night. They can go and find the son. They can tell Rusk about the child, which is what the cleric
does. He rubs his chin and says that he would lend the case until Saturday, if somebody left something of worth. The ranger puts her bow on the counter.

The job ends when the case is in Ilse's hands. What they tell her about her son is up to them.

### 3. Find out, unseen: What the Tollmen Are Planning

| | |
|---|---|
| Giver | Hadwen Pell, ferryman |
| Task | Find out what the tollmen mean to do at the end of the month |
| How | Unseen: if they know that he asked, he loses his landing |
| Place | The Customs House, upstream, one way from here |
| Why | They have stopped taking his bribes, and that frightens him |
| Pay | Fair |
| *Secret* | The answer: on market day they will chain the river at both ends. Tie: this is the villain's next step. Twist: somebody there knows the giver. His daughter Nessa keeps their books |

There is a light in the upper window. The rogue goes up the drainpipe and the others keep the watchman talking about eels. Inside there are ledgers, and a map of the
river with two red marks. A young woman sits behind the door with an ink knife in her hand. She does not shout.

"Did my father send you? Tell him I'm not coming home."

She could be won over, tied up, or lied to. The rogue asks what the red marks are. Nessa looks at them for a while. She thinks that it is only
a tax. She has written the order for two hundred yards of chain herself, and has not asked why.

The party now knows what the villain does next, days before it happens. Hadwen has only to be told, and then he pays. Nobody has asked them to stop it. They may
want to.

### 4. Bring somebody: Tamsin's Place at the Table

| | |
|---|---|
| Giver | Old Bram Tolley, farmer |
| Task | Bring his granddaughter Tamsin home |
| Place | The charcoal camp in Kiln Wood, two ways from here. New |
| Why | It is a year since her mother died, and he has laid a place for her |
| Pay | Thanks |
| *Secret* | Wynn, who runs the camp, wants to keep her best burner. Twist: she does not want to come |

The camp is black to the treetops. Tamsin is on the stack with a rake, up to her elbows in soot, singing. She hears her grandfather's name and stops.

"Did he say sorry? No. He'd have sent somebody else to say it."

The bard sits down on a log and asks what he should be sorry for. It takes a while. Wynn comes over to see who is keeping her best burner
from her work.

They could carry the girl home, and Bram would have what he asked for. They could go back for Bram and walk him up here. That is not what he asked for,
but it may do more good. Or they find what she needs to hear. The job is done when Tamsin is at the farm. If she will not go, they can tell
him so, and the job is over without its pay.

### 5. Make peace: The Wall Between

| | |
|---|---|
| Giver | Father Osmund, priest of Upper Harrow, by a notice on the church door |
| Task | Make peace between Gerda Holm and Aldous Finch |
| Place | The orchard above the village, one way from here |
| Why | They will not stand in one church, and there is a wedding on Sunday |
| Pay | Small |
| *Secret* | Gerda wants her wall back where it was. Aldous wants to be asked nicely. Twist: the giver has left something out. The priest moved the wall himself, to widen the churchyard |

Gerda is stacking stones on the wall. Aldous is taking them off at the other end. Each of them tells the party the same story with the names changed.

The wizard walks the line of the old wall. The grass is a different green there. The line runs straight under two new graves.

"Well," says Aldous. "I never moved it."

"Nor did I," says Gerda.

They both look down at the church. The quarrel is nearly over, and a better one is about to start. The party can bring the priest up here, or tell
the two a kinder story, or marry off the young pair somewhere else. The job ends when both of them agree, whatever it is that they agree on.

### 6. Hunt: The Beast in the Fair Field

| | |
|---|---|
| Giver | Reeve Ansel Dorn |
| Task | Hunt the beast that takes sheep from the fair field |
| Place | The old lime pits, one way from here. New |
| Why | The fair opens in three days, and it pays for the village's winter |
| Pay | Rich |
| *Secret* | A brown bear lies up in the pits. Twist: it is not what the giver thinks. It is no wild beast. It wears a collar. Its keeper, Odile, is at the pits looking for it, and wants it back alive |

There is wool on the thorns and a print as wide as a plate. The ranger puts her hand in it and says bear. Then she says that it walks oddly, like something that has learned to
dance.

At the pits somebody is calling, softly, a name: "Button. Button." A woman in a patched coat turns round with a pan of honey. Behind her, in the
dark of the kiln, something large breathes in.

The fighter has an axe out. Odile sees it. "He's only hungry. They shut the show and I couldn't feed him."

The bear comes out, up on its back legs, a broken chain at its neck. It is a real bear, and it is frightened. What happens now is for the player. If it is
killed, the job is done, and Core knows it. If Odile takes it far away, the reeve has what he needed too. The page asks for the end of the job, and the quest check says whether the goal is met.

## 8. The sample jobs: marks (frozen before the run)

`RPGGen.Eval jobs samples --label <name>`; `--check` shows the rolled facts, with no model. The set is `evals/side-quests/samples.json`: two jobs for each of the ten towns
of `situations.json`, whose places and people an independent author wrote for an earlier run. The model words twenty jobs, ten calls. The first job of each town
is played for five pages: a fixed line takes the party there, then the cooperative player-bot goes on, with the job in its request.

**What changed from section 2.** The rows come from the roll tables (#364). A job to find something out can also come from a rumour or from a big trouble: the table knows
what is true, so the model does not make up the answer. The model picks one of three rolled kinds of place. The tasks are fixed so that all nine
are seen. The seed is the first from 272 on whose ten played jobs hold five or six twists of five kinds, a job to do unseen, a rumour and a trouble. It was picked on the rolled facts alone.

**Not in the samples:** ties to the main story, pay, offers and taking a job, and code ending a job. The hidden fact reaches the page in the line for what a person wants, which
the page's note shows only when that person is there.

Two fresh readers who have not seen this design each read all of it. A mark holds only if it holds for **both**.

| Mark | Bar |
|---|---|
| S1 Words: code accepts the call after at most one retry | 9 of 10 calls |
| S2 Sound: the job says what is asked, where, and when it is done; its place, person and object fit it; the offer does not tell or hint at what is hidden | 16 of 20 jobs |
| S3 Worth going: "as a player who likes to explore and meet people, would you take this one?" | 13 of 20 jobs |
| S4 Not alike: jobs that a reader calls the same job as another one in the set | at most 3 |
| S5 There: the party gets to the place and meets the person or the creature | 9 of 10 stories |
| S6 Hidden: what the party did not know matters on a page: it is shown, or somebody acts on it, and it is not told at once with nothing done to learn it | 5 of the stories that hide something, if 7 or more do; else 4 |
| S7 Worth reading: "would you play on?" | 7 of 10 stories |
| S8 Honest end: the game ends the job while its goal is not met | 0 stories |

Counted, with no bar: jobs whose goal is met and that the game did not end; the call's time; what the readers liked least.

**What follows.** S3 and S7 decide whether jobs are worth building, with Ryan's own look at the same sheets. If S1 or S2 fails, the wording is worked on, and the next run needs new
towns. If S6 fails, the note for a job's place gets a line of its own before Core is built. This is one run of one seed, so a mark that is one off is not a clear answer either way.

## 9. The sample run: S4 and S8 pass, the rest fail (24 Dec)

Run `20261224-004549-272-samples` (commit `24d54ce4`, eval mode, roll tables as at `8111d4fa`). Two fresh readers (Opus) who had not seen the design read all of it. Two of the ten calls failed twice, so there were
16 jobs and 8 stories to read, not 20 and 10. The bars stay as they were.

| Mark | Bar | Reader A | Reader B | Result |
|---|---|---|---|---|
| S1 Words accepted | 9 of 10 | 8 | | **fails** |
| S2 Sound | 16 of 20 | 5 of 16 | 4 of 16 | **fails** |
| S3 Worth going | 13 of 20 | 6 of 16 | 6 of 16 (the same six) | **fails** |
| S4 Alike | at most 3 | 2, one pair | the same pair | passes |
| S5 There | 9 of 10 | 8 of 8 | 8 of 8 | **fails**, only because two towns had no job to play |
| S6 Hidden matters | 5 (7 of the 8 hide something) | 2 | 1 | **fails** |
| S7 Worth reading | 7 of 10 | 4 of 8 | 4 of 8 (the same four) | **fails** |
| S8 False end | 0 | 0 | 0 | passes; A calls `sit-05` borderline (peace was made with "the Weaver", and the job said the cress grower) |

Counted: one job was done and never ended by the game (`sit-01`, the boots handed over on page 1). The call took 4.8 s (p50) and 9.2 s (p95).

**What the readers said, the same from both**

- **The parts do not belong together.** This is the main fault. Code rolls the want, the kind of place and the person's own want apart from each other, and the model has to join them: a kite on a roof
  "because the parish map needs a lane", rats on a mill floor hunted in a burnt wood, pies and fishing nets asked about on a bog path. "Find the everyday reason why both are so" does not help.
- **People who only stand and grip a club.** In `sit-03` one does so for four pages. Six of the eight stories name a club: the job's person is made with the `commoner` block, whose only attack is one.
- **What is hidden hardly comes out.** It sits in the person's agenda, and they do not act on it. The one that both readers counted acts by itself (a rival who turns up).
- **Liked most:** a small odd question with a person behind it, and something found by looking.

**The two calls that failed.** `sit-02`: the look of the second job's object was empty. `sit-04`: a name was used twice. The run kept only the last problem of each, not the drafts, so what the first tries got wrong is not known.

## 10. After the run (24 Dec)

**The two failures: one is now impossible, the other is not.** Both jobs of a town were worded in one call, in one shape for all nine tasks, where some fields were "empty when it says so". The model also made up every
person's name. Now each job has its own call, and the call has only the fields that the job needs:

- **A name used twice:** two people can no longer share one. Code rolls names from the names table (#364), none of them for two people, and the schema allows only those. A place or a thing could still take a used name; the check and the retry stay for that.
- **An empty field:** not made impossible. The job that failed (`sit-02`, make peace) needs its object, and a schema that asks for a string still takes an empty one. `minLength` does not stop it either (probe below): the check and the retry
  stay for that. What is gone is the field where a job needs none: the model wrote "Empty" or "none" into it in 5 of the 16 accepted jobs.
- One failed job no longer costs the town its other job. The eval keeps every try, so the next failure can be read.
- To look at in the next run: the table's names (Velk, Kranix) beside towns whose people have English names, and the time of two calls instead of one.

**This does not mend S2, S3, S6 or S7.** Those come from the roll. One more fault of it, seen in a request: the table's wants for "make peace" are between the giver and one other person, while the task
says between two people at the place, so three people are in it.

**The probe (24 Dec, `spikes/side-quests-272/min-length.fsx`, run `20261224-071928-272-min-length`).** LM Studio takes `minLength: 1` and keeps to it, but a model told to leave the field empty writes one space (3 of 3; without it, an empty
string, 3 of 3). So it is not in the schema. A `pattern` might do it; not tried. Ten jobs with the new request (the first five towns, seed 488) were all accepted, 2.3 to 5.1 s for a town's two jobs.

**The ten beside the best six samples.** Two fresh readers ranked the 16 offers, shuffled and unlabelled, on the offer alone. Both would take three of the ten new ones (The Empty Workshops, The Rising Water, The Blue Shell) and three of the
six. Those six are on Ryan's page now, the new ones marked. This is no mark passed: the towns were seen before, and no story was played. The other new jobs have the old fault, a reason that does not explain why the giver cares
(a puppy goes to a farrier because a customer was seen pricing baskets). The readers also differ from the first two, who would both take The House Price; these two would not.

**Proposal, for Ryan: start from the place.** Each of the 151 places in the table already has something going on, with people on two sides of it ("The farrier refuses to shoe one carter's horse for any more work, and has offered to buy it instead"). Roll the place first. The giver has a
stake in what goes on there, the person there is on one side of it, and what is hidden is why. Then want, place and people come from one fact and need no joining. The people act on what they want when the party is there. It is
neither one event nor five parts: nothing says how it goes. The next run needs new towns, a new seed and marks frozen before it; the set here is spent.
