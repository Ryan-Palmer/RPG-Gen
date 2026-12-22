# Several readers, one story (#48)

Status: design only. Nothing is built and no model was used. First version 22 Dec 2026; split into two slices the same
day on Ryan's answers. The first version is in git at `9f6f9129`.

| Slice | What | State |
|---|---|---|
| 1 | Several people at one keyboard | Works today. Nothing new worth building (section 1) |
| 2 | Guests on their own devices, over the home network | Later: #300 (sections 2 to 8) |

## 1. One keyboard, one computer

People sit together, agree, and one of them types. One line can already name several heroes, and the page plays them all.
Checked offline on 22 Dec through Core (`Commands.ofInput`, `Mechanics.dropUnasked`), with a party of Mira and Bram:

| What they type | Today |
|---|---|
| `Mira climbs while Bram holds the rope` | Both act. Many labelled items are like this |
| `I climb while Bram holds the rope` | Code keeps an act for each |
| `Mira: I climb. Bram: I hold the rope.` | Code keeps an act for each. Whether the model gives each "I" to the right hero is not measured |
| `/dodge; bram: /attack wolf` in a fight | Both orders are read |
| `/flee` or `/yield` in a fight, two heroes able to act | **Always refused.** A fault, for one player too (below) |
| A command beside plain words, or two commands outside a fight | Refused. Write it all as plain words |

**Recommended: build nothing for this slice.** Play it, and use the heroes' names in place of "I". A box per hero, or a
"whose turn is it" marker, would add clicks to something people settle by talking.

Two pieces of work help here, and both stand without #48:

- **Fix `/flee` and `/yield`.** The command gives the order to one hero, code gives the other a default order, and then
  the "party leaves together" rule refuses. Naming both heroes is refused by the parser. The fix is in the fight command:
  a lone `/flee` or `/yield` becomes that order for every hero who can act.
- **#297** (the DM asks when a fight line is unclear) decides what happens when the line leaves one hero out.

If play shows the game mixing up who "I" is, measure the third row then, with a small labelled set.

## 2. Guests: Ryan's two questions

**"How would you enforce 'only play their hero'?"** Each guest picks a hero and writes in their own box, so the server
knows whose line it is without asking the model. Code then throws away any act in that line that belongs to somebody
else's hero. If Mira's player writes "I climb and Bram follows me", Mira climbs and Bram does nothing.

**"Do we have turns per player?"** No. One round is one page, as now. Everyone writes one line, in any order, and when all
the lines are in, one page plays them together. In a fight the heroes and foes act in initiative order inside that page,
as now.

His other two answers are settled here:

- **The host plays the spare heroes.** The host is the person at the PC that runs the game. Their line may move their own
  hero and any hero nobody has picked.
- **Every device reads aloud**, and people mute their own. So it works in several rooms. The sound already goes to every
  browser and the mute button exists: nothing to build. In one room two devices sound slightly out of step; mute one.

## 3. The rule that keeps slice 2 small

**A story with one player takes today's path, unchanged.** Gathering lines is server state in front of the turn that
exists now, in memory only, like the scribe. No type in the story log changes, so tear-out, fork and replay do not change.
There is no switch: a table exists while two or more heroes are picked.

Proof when it is built: `RPGGen.Eval dump` is byte-identical, the `compass` and `skirmish` cassettes replay with no
re-record, and the existing Playwright tests pass unedited.

What is missing today:

- `takeTurn` runs inside the request of the browser that sent it. If that browser leaves, the page can be cancelled. A
  round belongs to nobody's request, so it must run on the server's own time.
- Only the sender gets the page's stream. Other browsers never learn that a page is being written.
- The scribe holds the pen through the picture, the reading and the plot step. Lines must gather meanwhile, and take the
  pen only when the round closes.

## 4. Joining, leaving, coming back

- **Read together** lists the party. A player picks a free, living hero. One hero each.
- Picking opens the story's feed (server-sent events). A player is **present** while their feed is open; nothing else
  tracks it. The feed sends a comment every 15 s, so a lost device is noticed.
- Each pick gets a random token, kept in `sessionStorage`: per tab, so two windows of one browser are two players. It is
  in the feed's address, so the request log must not print it.
- **Coming back:** the browser reconnects by itself. The first event is always a snapshot (who has picked whom, who is
  present, the lines, whether a page is being written), and the page fetches the story again. Missed events are not
  replayed.
- **Away or gone:** the round does not wait for them. They keep their hero until someone else picks it. A line already
  sent is played. When one player is left, the quill works as today.
- A server restart empties the table; everyone picks again.

## 5. The round

1. Each player writes one line, or presses **Go along**. A new line replaces the old one until the round closes.
2. A sent line is shown to everyone at once. Words being typed are not.
3. The round closes when every present player whose hero can act has sent a line or gone along. At least one line is
   needed. Anyone who has sent a line may press **Write the page** to close it early. There is no timer.
4. The server waits for the last picture, takes the pen, checks that the story is still at that page, and writes. If the
   pen is taken or the page fails, the lines are kept and the round is open again, with the reason.

- **A downed hero's** player is not waited for. In a fight, code rolls the death save as now.
- **In a fight,** a hero with no order gets what they get at one keyboard: code's default today, or whatever #297 decides.
- **Whole-party orders** (`/go`, `/rest`, `/flee`, `/yield`): silence and Go along join them. Only a different line that
  has been sent blocks them; the round then stays open and says why.
- **`/ask`** works between rounds for anyone. **Tear-out and fork** are the host's. After any of them the feed says "the
  story changed" and the others fetch it again; a tear-out clears the lines.
- When the page begins, every player's book turns to it. After that each pages alone.

## 6. Lines to acts

The lines become one text, the turn's input and the page's `Input`:

```
Mira: I climb to the ledge. Fenn holds the lantern.
Bram: /check athletics
```

The host's line is first. A player who went along is written `Bram: (goes along)`, so Bram does not look like a spare.
One pure Core function reads the text back into heroes and words. The text holds everything because the offline tools
(`labelled-rescore`, `harvest`) work again from it. `Pipeline.turn` keeps its `string`.

- **A command** is parsed by code for that line's hero. `Commands.parse` takes an actor already. Completions,
  `commands/check` and the sheet answers of `/ask` use that hero too.
- **Plain words:** one Interpreter call for each line. Code then keeps only the acts of that line's hero (and, for the
  first line, of the spares). In a fight the call's member list holds only those heroes, so it cannot name another.
- The kept acts are joined into the one `PlannedAction list` the pipeline plays now.

This replaces the first version's single call for all lines. One call cannot tell whose words moved whom, so it cannot
enforce "only their hero". The cost is one more call for each extra player who uses plain words (Interpret's budget is
2.5 s at p95).

**What code cannot promise.** The Resolver and the Narrator read the lines as well as the acts. They could still write
that Bram followed. So a line that lost an act is given to them as its remaining acts, not its words; round pages already
work that way (`Commands.roundSaid`). The prose may still move a hero a little, as it does today.

**Side effect for one player:** a text whose every line starts with a hero's name and a colon would be read this way,
whoever typed it. A search of the frozen labelled, exploit and scenario inputs on 22 Dec found none.

**Gate,** written before any run: a frozen set of about 40 hand-labelled turns with two or more lines, half in a fight,
and a blind set of the same size. Measure the noise first. Marks on both: no act for another player's hero (code's part:
0); the line's own hero acts on at least 95% of lines; the Resolver moves another player's hero no more often than on
ordinary two-hero pages.

## 7. Being on the network

**Nothing about addresses or the firewall changes without Ryan.** His answers want guests "eventually"; he has not yet
said yes to opening the server.

The server has no sign-in and checks nothing about who is asking. Tried on 22 Dec against the fake engine on 127.0.0.1,
with curl (not from a real web page), on a build of 20 Dec: a new story, a turn and a tear-out sent with
`Origin: http://evil.example` were accepted; so were the voice socket with that origin and any `Host` name. **That
matters today, with one player,** so the check on `Origin` and `Host` is worth its own small ticket now.

For guests:

- A request from the PC itself is the **host** and can do everything, as today.
- A **guest** types a join code once: eight random characters, shown to the host, good for one story until the server
  stops, kept as a cookie (`HttpOnly`, `SameSite=Strict`). Without it they get the join page and nothing else.
- A guest may read that story with its pictures and sound, pick a hero, send lines, ask the DM and check commands. Nothing
  else: no library, no other story, no new story, fork or tear-out, no DM screen, notebook or arc. It is a list of what is
  allowed, so a new route is closed until someone opens it.
- The check stands in front of everything, because `/story-files` is served before the routes. The voice socket must send
  a guest only their story's sound.

Ryan would start the server with a second address (`--urls` exists) and add one firewall rule: inbound TCP 5080, Private
networks, local subnet. Never a port forward on the router. LM Studio, ComfyUI, the voice sidecar and the dashboard stay
on 127.0.0.1.

It is plain http, so someone already on the home Wi-Fi who records traffic could copy the cookie. Browsers also refuse the
microphone to such a page, so push-to-talk (#45) would work only on the host's PC.

Everyone sees the same book: all dice, sheets and sent lines. Private pages would be a different feature.

## 8. Tickets

| Ticket | Size | When |
|---|---|---|
| Refuse requests from other sites (`Origin` and `Host`) | S | Now, whatever happens to #48 |
| `/flee` and `/yield` for a party of two or more | S | Now, whatever happens to #48 |
| Slice 2: #300, in Backlog. When it starts, it splits into: the table on the server (M); the table on the page (M); lines to acts and its gate (M, GPU); join code and guest rule (M) | L | Later; needs both tickets above, and Ryan's yes to opening the server |

Slice 2 is worth starting only with the join code: without it, it is two windows on one PC, and one keyboard does that
better.
