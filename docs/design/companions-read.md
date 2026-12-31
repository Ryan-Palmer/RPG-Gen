# Companions, animals and the people round the party: a bug read

30 December. Three readers of the code alone (joining and leaving; fights and robbers; road, counter and feelings), and #604 from the seam hunt. Seven of the mends had a test that failed first; the thing to carry, the dead in "each", the first holder and the words of `/attack` got theirs with the mend.

## 1. Sent home, and still here (#604)

**Seen.** "Ysolde thanks Tobin and tells him that his road ends here; he should go home." Tobin stays in the party, two plays of two. "Mira leads Bess out and sends her home": the mule stays too, two of two.

**Cause.** The parting question reads the beat alone (companions.md section 6): what a player says of somebody else's heart is no evidence. But whom the party travels with is the party's own choice, and nobody read that. The Resolver was not told either. For Tobin it wrote no op and a beat that does not say that he goes. For Bess it wrote the right move, code held it, the question about the beat said NO, and code put her back.

**Mend.** Before the Resolver writes, one closed question about the player's words (`CompanionPrompts.sent`) for each companion who may leave and whom the words name; an animal also by its kind ("the mule"). YES at 0.8 or more in both orders, and it is a parting: the Resolver is told it as a fact, and code takes them out of the party when its answer has been applied, so that "give back the gold, then go home" works and they have their share of the page. Nobody who joins on the page is asked about. Anything less is as today: the beat is asked about after the page. Never in a fight, and never for a command.

**What goes with them.** What they hold, as for anybody who leaves (Ryan, 22 December): who wants a thing back asks for it first. An animal's load goes to a hero, as animals.md has it.

**Marks**, written before any run. The set `spikes/parting-604/blind.json` is by a writer who saw neither the code nor the question: 20 lines that send a companion away, 24 that do not (errands, "wait here", threats, offers, plans, goodbyes to somebody else). Two repeats, both orders.

1. At least 17 of 20 are read as sent away, in each repeat.
2. At most 1 of 24 others is, in each repeat, and no errand and no "wait here".
3. In the seam hunt's own two stories, played twice: Tobin and Bess are out of the party after the line, 4 of 4.

A miss costs little (as today). A wrong parting costs a companion, so mark 2 is the one that decides: if it fails, the question does not go in as it is.

**First run** (30 December, `.run/parting-*.jsonl`; stories `20261230-183756-604-parting`, on `abd6bf63`). Marks 1 and 2 met: 17 of 20 and 0 of 24, in both repeats. **Mark 3 failed:** Bess leaves 2 of 2, Tobin 0 of 2. The question says NO to the ticket's own line, which reports speech and says "should".

**Second round, marks written before it.** The wording is tuned on ten lines of mine (`tune.json`). Then twelve fresh lines by a writer who saw no wording (`fresh.json`: six reported or soft partings, six of advice, errands and waits): at least 5 of 6 partings and 0 of 6 others, in each of two repeats. The first set again only shows that nothing got worse: at least 17, at most 1. The two stories: 4 of 4. One round only: if Tobin still stays, it lands as it is, with no false parting.

**Second run** (on `eb762821`; stories `20261230-192011-604-parting-2`). All marks met. Fresh lines: 6 of 6 and 0 of 6, twice. First set again: 19 and 18 of 20, 1 and 0 of 24. Stories: Tobin 2 of 2, Bess 2 of 2. The new wording says who tells whom, "in quoted or reported words and however gently".

**Limits.** The one wrong line, once in two: "Magnus, stand by me. Gib, you're dismissed, go home." read as Magnus's parting too (0.90 and 0.85; the other time 0.93 and 0.72). It needs two companions in one line, one of them sent away. A dog given to a shepherd to keep is missed, and stays as today. Tobin went with Marta's locket, which he held to keep safe, as Ryan ruled: the player has to ask for it before he goes.

## 2. Mended

| Play | What was wrong | Mend |
|---|---|---|
| A guard takes Mira's sword after a fall, later joins and gives it back; at the parting he takes it out of her hand. A tent loaded on a mule before it joined goes off with the mule. | Everything held on joining counted as theirs (`Brought`) | A thing whose first holder in the log was a member of the party is not (`CompanionCheck.partysOwn`) |
| The armour on the mule is traded in for a rope and the rest in gold | The change was written to the mule, refused, and lost: the armour gone and no gold | A hero is paid (`Sales.payee`) |
| "We sell the handaxe from the mule's pack", with no coin in the answer | The same, for code's own price | The same |
| A hostile wolf is won over and joins | No XP: a member is worth nothing as a foe. The same wolf calmed pays 50 | Paid by what it was; the newcomer takes no share |
| The first hero is dead and a promise or a job's pay comes with nobody named | The pay, or the thing to carry, went to the body | The first living hero. Core refuses a promise paid to the dead |
| "10 gold each" with a dead hero | The dead were counted | Living heroes only |
| "Holt stays here, we go on to the ford" | "Here" was read after the walk, so Holt stood at the ford | Held with the name of the place they leave |
| "Mira and Bram go to the mill", with a mule or a dead hero in the party | Read as part of the party, so code did not take them | All the living heroes are the party |
| `/say` or `/recruit` with the first hero down and a dog next | The dog was to speak, and refused | An animal only when no hero can act |
| `/attack old tam`, who stands beside a fight | "a companion" | "is not in this fight" |

**Two answers of the coordinator's (30 Dec), built by code in `Escorted.fs`:**

- **Whom the party escorts comes along**, on a short walk and in a flight as on a journey: one function for every move. Not who is held, down or senseless, whom the answer moves itself, or who was told to wait.
- **Whoever is told to wait, waits**, at a roadside too, until the party is back or something on a page moves them. Code reads a plain order from the player's words: "the weaver waits here", "Tobin, stay behind", "wait for us, Hilde", "we leave him here". It is recorded (`WaitSet`), so it holds on the pages after. "Come along", "we escort / take / bring the weaver to Kiln", or setting out "with" them, ends it. The Resolver and the Narrator have a line for each one who waits, and where; the Narrator none for somebody the players may not know of.

A fresh reader found the first reading much too free: "Tobin, stay close to us" and "we won't leave the weaver here" left them behind. Now it asks for "here", "behind", "until" or "for us" straight after the waiting, and any "not" in the sentence stops it. Their lines are tests.

An outside reader then found (30 December) that a wait beside a party which never left had no end, that questions and "if" were read as orders, that "Mira talks with the weaver" fetched her, and that "The weaver waits here. We set out for the far land" was refused. Mended:

- **Beside the party, a wait holds for the line after the one that told it, and is then over.** Not at once when the party goes on, as was asked: "Weaver, wait here", and on the next line "we go into the barn", is the likeliest way to say it, and she would have come along. What lasts "while Mira looks into the barn" is over with its page. Saying it again renews it.
- A sentence with a question mark, "if" or "should" is no order. So "the weaver should wait here" is missed too.
- A wait no longer stops a journey from beginning.
- A second reader of the words: "wait until Tobin is ready", "Tobin, we stay here tonight" and "we leave with Tobin close behind" told Tobin to wait; "we leave Tobin and follow the path" and "Tobin waits while we follow the tracks" fetched him. Now none of them does. "Tobin, sit and wait here" is missed.
- A companion told to wait goes with the party still, so the line of who waits leaves companions out.

Limits: "wait here", then two pages or more at the same place, then "we go on": she comes along. A miss is likelier than a wrong yes. "Tell her to stay at the inn", "wait there" and "guard the cart" are not read, and somebody escorted comes along. "She" is read only when no other woman, a hero neither, is there. A flight's own page is not read. A companion told to wait is still of the party and goes with it, as before: that is no parting. No model has played these.

**Sent away on a page where the party walks on** ("we leave Hilde here and walk to the mill"): she is left where the party stood before the page, unless the answer says where she goes. With "there", or "we walk Hilde home", she stays where the party arrives. Code reads these words too, so another way to say it can leave her in the wrong one of two neighbouring places.

The page is told what a companion takes away besides their own ("and takes away Marta's Silver Locket"), so that the player can ask for it.

A dog given to a shepherd to keep is still missed: the question's two orders disagree (0.94 and 0.16), so it needs new words and new blind lines, for one rare way of parting.

## 3. Not mended, worst first

1. **In the last act the greyed Ask button says "that may change when the story turns to its next part".** There is no next part. Words only.
2. **A thing that the party sold to somebody who then joins** counts as the party's under the new rule, so it stays with a hero who borrows it. The older rule failed the other way; coin leaves no mark on a thing.
3. **"Send them home" leaves them standing where the party is** unless the answer moves them: code does not know where home is. They are out of the party, and can be spoken to until the party goes on.

## 4. Traced and found right

Joining while dead, hidden, in a fight or with five already; kits, levels and Hit Dice on a second joining; two partings on a page; betrayers' weapons; promisers who join and pay others, never themselves; shopkeepers who join; XP, budget and level without animals and the dead; sequels, undo and forks; robbers paid once and never twice; foes who yield, flee or join; dangers about somebody who joins; paid care, stables and rests with animals.

## 5. Played round by round (31 Dec, #582)

`spikes/companions-played/play.fsx` (no model, given dice): a level 4 party is joined by a villager as the arc makes them, a guard, an acolyte, a mage, a scout, a mastiff, a wolf and a brown bear. For each: the sheet, rounds with nobody named, every spell in a fight and some outside one, a fall, potions, both rests, a level, `/ask`, the DM's panel, an order they refuse, a wait of a day and a betrayal.

**Mended: a spell that was on somebody was lost as they joined.** A person who took up a class got a sheet with nothing in effect, so Shield of Faith or a Bard's die was gone while the cleric still held the spell. A mastiff kept it. Now everybody does (`Companions.join`; the test was seen to fail).

**What a player meets, as decided:**

| Asked | Answer |
|---|---|
| Who acts when nobody is named | Code chooses, as for heroes. A person repeats their last blow or attack cantrip, else is on guard (Dodge), so one who is never named never strikes. An animal goes for a foe |
| Spells | The class's list and slots, never the stat block's: a level 4 mage has 4 and 3 slots, and the class's save DC. The save to hold a spell is rolled after a wound. A boon of a minute holds for ten outside a fight; a ritual takes ten minutes and no slot |
| Weapons | Their own and the class's kit. 20 arrows are 20 after a shot |
| Multiattack, Pack Tactics | A person's go with the stat block (the mage's three bursts, the scout's two attacks). An animal of the party's has neither, also at Hard, where a foe has both |
| Growth | A person has the party's level and rises with it. An animal takes no share and stays as it is |
| Potions | Given to a fallen member, and by one to a fallen hero, they heal and are used up, in a fight and outside. One's own is drunk by code outside a fight; in a fight the storyteller's answer heals (`combat-rounds.md`), which was not played here |
| Rests, falls | As a hero's: death saves, Medicine makes them stable, a healing spell wakes them. A day apart gives a night's rest |
| Refused | A blow at one of the party, with the reason |
| While they wait | Not on the Party page; the people's page says "Waiting for the party" (read in the code) |

**Mended after it** (each with a test, no request to the model changed):

- **Somebody from the library joins with the scores, skills and class of their file.** `GivenPerson.Sheet` keeps them on page 0, and the model is not asked for the class. In a story begun before this they join as they did.
- **What a person holds already is not made a second time.** Their own mace is in their hand and their own chain shirt on them. A set needs as many as the kit has, and a broken thing takes no place.
- **"/attack ogre with bite"** bites, for an animal, with its block's first attack.
- **A wait begun before six in the morning of the first day** has its night.
- **The page on which somebody takes up a class says so,** in code's line under the page where a level gained is told: "Osric fights as a wizard of level 4 now." It does not say that they had more hit points before.

**Left:** somebody who is not named only guards, also a healer beside a dying hero. It is the rule for heroes too (D1), so it is Ryan's to change.

### Wording for the next recording (not built)

Both change a request, so they go in with a new recording of the cassettes and a look at some pages with the model.

**1. The kit is not told as news** (`Slice.factsWith`). On a page with `CompanionJoined`, the lines of the `ItemCreated` and `Equipped` events that follow it for the same person are left out: "there is Chain Shirt: ", "Pella readies Chain Shirt". The Narrator's line stays "Pella joins the party and goes with them from now on" and nothing takes the others' place. The Resolver gets one line more, so that it makes none of it again:

> Pella has with them, from before this page: Chain Shirt, Shield, Mace, Holy Symbol, Priest's Pack

**2. An animal's attack** (`Slice.sheet`, so the storyteller and `/ask` both read it). For "an animal: it cannot talk":

> an animal: it cannot talk; it fights with its Bite (+3 to hit, 1d6+1 piercing)

The words come from `Sheet.attackWith`, as on the Party page. It has no other attack in this game, and the line does not say so.
