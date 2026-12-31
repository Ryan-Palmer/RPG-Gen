# Side jobs read as a whole (31 December)

A side job (#227, #334) from the offer to its end, in every order that a player may try. No model was used. What `money-and-things.md`, `rewards-rest-time.md`, `act-turn-read.md` and `jobs-in-play.md` section 4 say already is not repeated here.

## How often it matters

`spikes/jobs-read/ends.fsx` reads the saved stories since 24 December: 68 jobs were taken, 30 were done, 3 failed (each by the party's own no) and 35 were still open at the last page. In none did the asker die or become an enemy, and in none had the party been at the place before it took the job. So the counts do not say how often these faults come up in play. The scenes are scripted, in `JobsReadTests.fs`.

## Mended, worst first

Each has a test that failed before the mend, except number 3, which is a new rule: there was no code to fail.

1. **What the party saw to before it took the job did not count.** They heard of a job, went, put it right, came back and only then said yes. The job then read "the party has never been there", and no report of theirs could ever end it. Now pages at the job's place count from before the yes too.
2. **The refusal named a person whom the players had not met.** A job claimed as done by a party that had never been to its place was refused with the name of whoever stands in the way there. The page's repair was told to bring them in, and the DM screen showed the name without spoilers. Now the name is used only at the place.
3. **A job whose asker is dead stayed open for ever.** Once the party has been with the body, a job to bring something to them fails, and the Quests ribbon says why. Any other job goes on, with a note that nobody is left to pay for it. The dead are never called back in this game, so this is final.
4. **An enemy paid.** An asker who had become an enemy still handed over the pay, or promised it. Now they pay nothing while they are one. If there is peace later, the pay is owed as usual. Until then no note says that they have paid. A promise that they made before they became an enemy is still a promise, and one who gives up may keep it.
5. **Coin from a dead asker or an enemy was taken for the job's pay** and refused if it came to the same sum. It is a find.

## The Quests ribbon at each step

| Step | It shows |
|---|---|
| Dealt, not told | nothing; the place and its people are not on the map or in the book until a page names them |
| Told, not taken | nothing. The page has told it |
| Taken | the title, "Under way", the goal, who asked, why, and the pay |
| Told as done, and doubted | no change; the page says what is missing |
| Done | "Fulfilled" and the outcome |
| Refused to the asker | "Failed" and the reason |
| Asker dead | "Failed" and the reason, or a note (3 above) |

## Decisions, worst first

1. **A no that the asker does not hear.** The party decides against a job while the asker is elsewhere: it stays "Under way" until they tell them. I would leave it: they may change their mind, and the asker does not know.
2. **A gift of the very sum of an open job, with the asker away.** If nothing on the page says whose coin it is, it is refused as the job's pay. It goes through when the player names the giver or it comes out of a purse. I would leave it: without it a job could be paid twice.
3. **The Resolver may fail a job by itself.** No rule stops it. It has not done so in 68 jobs, so I would add no rule.
4. **A look round before the yes, then the same claim twice.** The second report of a party that has been at the place is believed (`jobs-in-play.md` 4e). A visit before the yes now counts for that too, and nobody stood in their way on it. I would leave it: it is the same rule, and the honest player needs it.
5. **A job to bring a thing that is destroyed** stays open until the party tells the asker. I tried a rule that failed it by itself and took it out: the asker may have wanted the thing destroyed, and the players may not know that it is.
6. **A job told and not taken is nowhere in the ribbon.** A slow player may forget who asked. A line "Heard of" is possible, but it is a new feature.

## Traced and right

- Two jobs of one asker that end on one page are each paid once.
- After a no, whoever is pleased by it may give the party something, also in front of the asker. The asker pays nothing.
- An asker who is dead or an enemy offers nothing.
- A job in a land left behind stays open, and can be ended there on return.

## The fresh reader

One reader, who saw only the commit. It found that an enemy who yields on the page that ends the job could pay twice; that an enemy's coin was still refused while the job was on offer; and that words about a visit made before the yes could move the party back there. All three are mended. The reason that the last one gives the repair now says that "the party stays where it is", as "has never been there" was no longer always true. No model has read the new words. It also led to the destroyed thing's rule being taken out.
