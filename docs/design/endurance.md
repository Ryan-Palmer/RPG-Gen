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
