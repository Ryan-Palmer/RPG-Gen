# The endurance run

Does a long story hold up? Four stories of 60 pages, played by the player-bot on the real server, and code reads every page. It does
not say how good a story is: a bot is no judge of that.

**The starts** (`evals/endurance/`): a tale, one of our lands (drawn), our campaign file, and a world built from the player's words
with a brief. The curious bot plays the first and the last, the follower (who has the map) the other two.

**The play** (`endurance play`): the server runs with pictures and voice off. In each piece the bot plays on, and code adds what a player does
now and then: two questions to the DM, two long rests, two torn-out pages. When the time is up a turn is begun and the
server is killed 1 to 11 seconds into it. The next piece starts the server again and compares every page with the page as it
was. A recorder between the server and LM Studio notes the size, time and end of each request, never its words.

**The check** (`endurance check <run>`, no model; `Endurance.fs`):

| Broken: wrong in any story | Look: may be right, somebody reads the page |
|---|---|
| Core's invariants; the party in no place | gold or a thing gone, and the player's words do not speak of it |
| somebody made again who is there | gold, XP or health from nothing (`Gains`) |
| a page empty, cut in a word, with JSON on it, or with a sentence twice | the same change of gold twice; one name for two people or places |
| a request that failed, or would not fit play's 12,288 tokens | no way on; a short page; a missing plot step; a reply cut at its limit |

On 2,572 saved pages of 190 stories it named about 110 places. `EnduranceTests` plants each fault once and finds it.

**One piece**, from a copy of the two bin folders, so that a build does not disturb it:

```
bash I:/Repos/RPGGen/.run/gpu.sh <who> bash spikes/endurance/play.sh <build folder> <run folder> <story> 8
```

Exit 10: another piece follows. The run folder is `evals/runs/<stamp>-endurance`, with the start files copied into it. The GPU runs in eval
mode, whose context is twice play's: the check judges each request against play's.

## The run of 31 December (`20261231-005255-endurance`, build `05ebb7cb5` with batch 16)

All four stories came to 60 pages. The checker found nothing Broken: no exception in a log, no failed request, no page empty or cut, no rule of
Core broken. The server was killed seven times in the middle of a turn, and each time every page was there word for word.

- **Time does not grow with length.** Middle page time in pages 1 to 15 and 46 to 60: tale 11.3 and 11.3 s, land 12.7 and 7.3, campaign 14.0
  and 14.8, words 16.2 and 16.2 (two users on the card). The longest turn was 62 s: the page came in the usual time, and the plan of a new act behind it.
- **Requests grow slowly.** The largest was 5,899 tokens of 12,288 (land, page 51); the Resolver's largest grew by 1,300 to 2,000 from the first 15 pages to the last.
- **The chronicle** was written by code in 14 of 28 entries, most of them after page 30: the chronicler no longer keeps to its 200 words. Nothing is lost, for
  code keeps the whole account, but each such entry adds about 1,000 letters to the requests. #608 tried a shorter account and did not keep it.

A person read every page. Faults, worst first:

| Where | Fault | State |
|---|---|---|
| words 32, 33 | the words take two people along; both speak at the new place, and the world has them at the old one | open |
| land 4 | a clue of fresh tracks became a place, and the party went into it | mended |
| campaign 46 to 58 | a hero is told as lying senseless for 13 pages; the sheet has no such condition | open |
| words 46 | a thing that lay there was made again as it was picked up: "any sketches" read as drawing it | mended |
| land 38 | a long rest is refused by the 16-hour rule, 8 hours pass, and the summary says that they rested | open |
| land 13 | a thing named by its id, with hyphens | mended |
| tale 28 | a thing made a second time inside itself (once in 5,515 things) | left |
| tale 43 | an alcove as a thing in somebody's hands | left |
