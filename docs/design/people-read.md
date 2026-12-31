# People and talk: a bug read

30 December. Three readers of the code alone (who answers and speaks; names and the people's page; attitude, lies and tries again), each find traced again by hand. No model was used. Each mend had a test that failed first.

## 1. Mended

| Play | What was wrong | Mend |
|---|---|---|
| The plan of the story makes Mirelle Voss where the party stands, and no page speaks of her | She was listed as met, or as met pages too early | For whom the plan made, the people's page begins with the first page that names them (`Bestiary.people`, as the night's events do). Whom a page shows and none names is listed as before |
| Gull comes to the party, which then walks on | "Left the party's sight", and he "fled" | Only somebody who goes from the party's side has left it |
| `/say tam` with Old Tam and Tam's Widow here | The widow was picked without a word | Whole words of a name count before the start of a name, and two that fit are asked about. "Tam" no longer means Tamsin either |
| `/give` or `/recruit guard`, with one guard dead on the floor | The two were a doubt, or the dead one was meant | A living namesake first. "Tam" stays Old Tam when he is dead, and is never Tamsin |
| "I ask Vane what he wants", with Vane's Clerk here | Vane's name was the clerk's too: he could be struck, answered for or known by it | A name is known by its own words, not its owner's (`Cues.ownNamingWords`). "Marta's" alone is still a name |
| Somebody called Bo, Old Bo or Zoë | Never "named" in any text, since only words of three plain letters counted | A name with no longer word keeps its short ones, and letters with accents are letters |
| The party beats Orra at a job's place, she gives up, "Mira takes the box" | She still stopped them once, and the answer's gain was refused | Whoever was beaten and is no enemy now, or is held, stands in nobody's way (`JobVisit.canStand`) |
| A robber tied up in the corner is still Hostile; the party strikes a wolf there | He joined the fight, took turns, and the fight was not won while he lay there | A captive by his tag is no foe of a new fight. A sleeper wakes, and whoever is struck joins |
| "We ask around for work", and the only one with a job lies senseless | She told of it, and it counted as told | Only somebody who can act tells of a job |
| A night's visitor lives behind a way that a campaign file keeps shut | They came straight through | The event waits until the way is open |
| "I talk her down on the sword", then the same for the shield, then the counter | A bargain in words took no notice of the day's one bargain, nor of a trader who has gone cool | Once a day for both roads. A price that she named on an earlier page stands. A sum in the player's own words still stands with no roll at all, as before (trade-1b.md) |
| "Mira reads Harl's face while Pip lifts the key", read well and stolen badly | The won Insight counted as won against him, so the key was handed over | Only a roll that takes or sways, or a hit, wins something of somebody |

## 2. To decide, worst first

1. **A foe who is talked down gives XP or not by which hand wrote it.** When the Resolver writes that the bandit calms down after a won Persuasion, the party gets his XP. When it leaves that to code (`Dangers.yielded`), they get none, and nothing pays later. I would pay both the same: one call in the closing of the page. Not done, since it gives more XP than play has now.
2. **A lost roll can warm somebody.** Bram flatters Holt, who said no to joining, and loses; the Resolver may still write "Friendly", which opens the question again. A refusal for a warmer attitude after a lost roll against that same person is a small rule. But a kind loser may please too: that is a matter of taste.
3. **Any won roll pays the XP for a foe who calms down**, also when the plea to him was lost and somebody else won a look at the bushes. Needs the roll's aim beside the roll; seldom, since the Resolver has to reward a failure first.
4. **Talk may be tried again without end.** A secret is kept for the day after a lost roll; anything else ("lend us the boat") can be asked again by each hero on each page. A lost sway could close that favour for the day.
5. **Any won roll of a member lifts somebody's plain no to a deed**, a won Perception too.
6. **A captive has no mark in the state.** Being tied is the Resolver's own tag, or Restrained, which ends after a minute if no time is given. A real "captive" would settle who may answer, walk off, fight and threaten.
7. **Tags such as "asleep" do not stop somebody from answering**, trading or being asked along. Conditions do.
8. **Somebody told of by a look, and named by the state.** The page says "a hooded man", and the people's page has his name at once. And no event renames anybody, so a false name cannot be found out.
9. **An enemy still pays what he owes.** Promises, trade and care ask for attitude; paying for a finished job does not.
10. **Two pleas in one line by one hero with one skill** ("persuades Harl, then persuades Tom") are read by hero and skill, so one's luck can count for the other.
11. **A shop's mood is set when it opens** and does not follow what the party does to the trader later, other than at the counter.
12. **"Mira asks Hob if he has work"**, when only Marta has a job: Marta answers, and Hob may not. It follows the rule that the person with the job tells of it (#334).

## 3. What the fresh reader changed

One reader of the finished mends found six faults in them, all mended with a test that failed first: people shown but never named fell out of the people's page; "Vane's clerk", in small letters, no longer named Vane's Clerk; a gift to the dead Tam went to Tamsin; a bargain with the sum in the words did not count as the day's; "Old Bo" was still not Bo; Al was named by "two ales".

A command such as `/go north` or `/use potion` now asks which one is meant when the word stands in two names, where it took the name that begins with it.
