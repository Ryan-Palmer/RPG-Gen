# Several readers, one story (#48)

Status: design only, 22 Dec 2026. Nothing is built. No model was used.

Several browsers join one story. Each claims a party member. The quill gathers one line per reader, then the page is
written. The target is two people at home; the design allows four (the largest party).

## 1. The rule that keeps this small

**A story with one reader takes today's path, unchanged.** Gathering lines is server state in front of the turn that
exists now. It is in memory only, like the scribe. Claims and lines never enter the story log, so tear-out, fork,
replay and the Core contract types do not change. A page written by a table is an ordinary page: its `Input` holds the
lines, its `Actions` hold everyone's acts.

There is no mode and no switch. The table exists while two or more members are claimed.

Proof when it is built: `RPGGen.Eval dump` is byte-identical, the `compass` and `skirmish` cassettes replay with no
re-record, and the existing Playwright tests pass unedited.

## 2. What the code does today

| Part | Today | What a table needs |
|---|---|---|
| Turn | `takeTurn` (`Program.fs`) runs in the request of the browser that sent it. If that browser leaves, `ctx.RequestAborted` cancels the page | The round belongs to nobody's request, so it runs on the server's own time |
| Stream | `Sse.streamWith` answers only the sender. Another browser on the same story never learns that a turn is running, or that a page was added | One feed per story, to every reader |
| Lock | `Scribe`: one pen per story. The turn holds it through the picture, the reading, the chronicle and the plot step | Lines gather while the pen is busy. The table takes the pen only when the round closes |
| Fan-out | `Voice.relay` sends all sound to every browser and lets a slow one go; the page reconnects | The same pattern, for the feed |
| Fight | `Commands.fightLine` takes one order per member (`/dodge; bram: /attack wolf`). `CombatOrders.withDefaults` gives a member with no order last round's attack, or Dodge | Nearly enough already |
| Exploration | One text, one Interpreter call, any number of `PlannedAction`s. A command is one member's: `Commands.defaultActor`, the first who can act | Say which member each line belongs to (section 5) |
| What is shown | `StoryView` is already the players' view: no seed, ops, beat or notebook | Nothing |

## 3. Joining, leaving, coming back

- **Read together** is a button beside the quill. It lists the party. A reader picks a free member; that is the claim.
- One claim per reader. A dead member cannot be claimed.
- The claim opens the story's feed (`GET /api/stories/{id}/table`, server-sent events). A reader is **present** while
  their feed is open. Nothing else tracks presence.
- The server marks the browser with a cookie on its first claim. That is how it knows a reader who comes back.
- **Coming back** (reload, sleep, lost Wi-Fi): the browser's `EventSource` reconnects by itself. The first event on
  every connection is a snapshot: who is claimed, who is present, the round's lines, whether a page is being written.
  The page then fetches the story again. The snapshot is the truth; later events only save waiting. No missed events are
  replayed.
- **Away:** a claimed reader with no open feed. The round does not wait for them. They keep their member until someone
  else claims it.
- **Leaving:** the same button. When one claim is left the quill works as it does today. A line already sent is
  played, not lost.
- **A server restart** empties the table. Each reader claims again.

A sleeping phone can look present for a minute or more, because the connection has not failed yet. The feed sends a
comment every 15 s to find this out sooner, and "Write the page" (section 4) means nobody is ever stuck behind it.

## 4. The round

One round is one page. Every line names the page it is for, so a line that arrives late for a written page is refused
and stays in that reader's quill.

1. Each reader writes one line, or presses **Go along** (no line: "I follow the others"). A new line replaces the old
   one until the round closes.
2. A sent line is shown to the whole table at once, under its member's name. Words still being typed are not shown.
3. **The round closes when every present reader whose member can act has sent a line or gone along.** At least one
   line is needed.
4. Any reader who has sent a line can press **Write the page** to close it without the others.
5. The server waits for the last picture (`Pictures.settled`), takes the pen, checks that the story is still at that
   page, and writes the page. If the pen is taken (an `/ask`), or the page fails, the lines are kept, the reason is
   shown and the round is open again.

There is no timer. Two people in a room can say "hurry up".

**The downed.** A member who cannot act has no line to give. The round does not wait for them; in a fight, code rolls
their death save as now.

**Members nobody claimed** are anyone's, as today: a line may move them ("Fenn holds the lantern"). In a fight they get
code's default order.

**Orders for the whole party.** The party never splits, so `/go`, `/rest`, `/flee` and `/yield` are for everyone. The
table shows such a line as "for the whole party", and the round does not close on it until every other present reader
has gone along. "Write the page" is refused too, with the reason. Two different ones cannot both be played: one reader
must change. Plain words ("we make camp") get no such check. The readers see each other's lines and settle it by
talking, and the Interpreter reads the lines as it reads one player's mixed wishes now.

`/flee` and `/yield` need a fix first. Today, with two members able to act, a lone `/flee` is always refused ("the party
leaves together, by one way out"), because code gives the other member a default order. Checked 22 Dec by playing the
line through `Commands.ofInput` and `Combat.playRoundWith`. This is a fault for one reader too, so it is its own ticket.

**`/ask`, tear-out and fork** stay as they are, for any reader, between rounds. After an answer or a tear-out the feed
says "the story changed" and the others fetch it again. A tear-out clears the round's lines.

## 5. Several lines, one turn

The pipeline already plays a `PlannedAction list` with an actor on each act. The only new step is making that list.

- **A command** (`/attack wolf`) is parsed by code for its reader's own member: `Commands.parse` takes an actor
  already. No model call. The quill's completions and `commands/check` use the same member in place of the default one.
- **Plain words** from all readers go to one Interpreter call as one text, each line under its member's name:

  ```
  Mira: I climb to the ledge.
  Bram: I hold the rope.
  ```

- The two lists are joined. If a reader sent a command, acts the Interpreter gave that member are dropped: the command
  is their line. Acts are in party order; a fight reorders them by initiative as now.
- `Page.Input` keeps the lines as written, a line each. The book, the Journal and the bound book show them that way.
- The Resolver and the Narrator read the same lines, with a command given as its plain words (`Commands.said`). On a
  round page they read the orders as played, as now.
- A line is at most 500 characters, so four fit in today's limit of 2,000.

**One call is a guess that must be measured.** The labelled sets hold many inputs that move both members ("Mira
climbs while Bram holds the rope"), but none with a name before each line and an "I" in both. Known weak points, from
the code:

| Check | Risk with labelled lines | Fix |
|---|---|---|
| `Mechanics.dropUnasked` | "I" counts as one unnamed speaker, so with three or more members an act for someone nobody mentioned can stay | On a table's text the names say who speaks: turn the "I" guess off |
| `Spellcasting`, `Jumps`, `Targets.refuseAbsent` | They read the whole text, so one reader's words can refuse another's act | None now: the same is true when one player writes for two. Count it in the gate |
| Rest check | "I rest my hand on the door" beside another act | As today |

**Gate** (written before any run): a frozen set of about 40 hand-labelled two-reader turns, half of them in a fight,
some with a command beside plain words. Measure the noise first. Marks: the right member acts on at least 95% of lines;
no line is lost on more than 5%; refusals are no higher than for the same acts written as one player's sentence.

**If it fails:** one Interpreter call per reader, with code setting the actor. It is surer about who acts and costs one
more call for each extra reader who used plain words (Interpret's budget is 2.5 s at p95). It is not the first choice
only because of that wait.

## 6. What each reader sees

- **The same book.** Everyone sees the whole story, all dice, all sheets and every sent line. There are no private
  pages or secret notes. That would need a view per member and a Narrator told what each may know: a different feature.
- **The DM screen** is for the host. Its live events are never sent on the feed (they carry what players must not
  see). A guest cannot open it at all (section 8). On a shared PC it works as today.
- **Suggested moves** and the quill's choices are for the reader's own member where the code already splits them by
  member (`Completions.Actors`); suggested moves stay the party's.

## 7. Page turns and sound

- **The table turns the page.** When a round closes, every claimed browser goes to the new page and shows it being
  written, as the sender's does today. Words in an unsent quill are kept.
- After that each reader pages back and forth alone. Nobody's paging moves anyone else.
- **One device speaks.** The live sound already reaches every browser, so two devices in one room would both read
  aloud, a little out of step. A browser that joins a table someone else opened starts muted. The mute button and its
  memory exist; a reader in another room unmutes. Browsers allow sound only after a click, and the claim is one.
- Nothing keeps two devices in exact step, and nothing should try. Music (#47) should follow the same mute.

## 8. Beyond this PC

Sections 1 to 7 work with two browser windows on this PC. A second device needs the server to listen on the home
network. **This section is a proposal. Nothing about addresses or the firewall changes without Ryan.**

**What stands there now: nothing.** The server has no sign-in and no check of who is asking. Tried on 22 Dec against the
fake engine on 127.0.0.1:

| Request | Answer |
|---|---|
| New story, then a turn, sent as `text/plain` with `Origin: http://evil.example` | 200, page written |
| `POST .../undo` with no body, same origin header | 200, page torn out |
| `/api/voice` WebSocket, same origin header | 101, accepted |
| Any request with `Host: evil.example` | 200 |
| The same with `--AllowedHosts 127.0.0.1` (built into ASP.NET Core) | 400, refused |

So this matters **today, with one reader**: the server gives a web page open in a browser on this PC no reason to be
refused when it takes a turn or tears out a page. (Some browsers now ask before a site may reach the local machine; the
server should not rely on it.) Ticket A fixes that alone and is worth doing whatever happens to #48.

**The smallest rule for the home network:**

- A request from this PC is the **host** and can do everything, as today.
- Anyone else is a **guest**. A guest types a join code once. The code is eight random characters, shown to the host
  under "Read together", good for that one story and until the server stops. It becomes a cookie (`HttpOnly`,
  `SameSite=Strict`). With no cookie a guest gets the join page and nothing else.
- A guest may read that story, its pictures and its sound, claim, send lines, ask the DM and check commands. A guest may
  not see the library or other stories, begin, fork or tear out, or open the DM screen, notebook or arc. This is a list
  of what is allowed, so a new route is closed to guests until someone opens it.
- The voice relay sends every story's sentences to every browser. For a guest it must send only their story's.
- `Host` must be an address the server was started with, and `Origin` must match it, on every request that changes
  something and on the WebSocket.

**What Ryan would do himself:** start the server with both addresses
(`--urls "http://127.0.0.1:5080;http://<this PC's address>:5080"`; the setting exists), and add one Windows Firewall rule:
inbound TCP 5080, Private networks only, local subnet only. Never a port forward on the router. LM Studio (1234),
ComfyUI (8188), the voice sidecar (8766) and the dashboard (18888, no password) stay on 127.0.0.1.

**Limits of this.** It is plain http: someone already on the home Wi-Fi who records traffic could read the story and
copy the cookie. That is fair for a storybook at home and not fair for a café. Browsers also refuse the microphone to a
page on plain http from another device, so push-to-talk (#45) would work only on this PC. A tunnel such as Tailscale
would solve both and is a new install; it also makes remote requests look local, so "from this PC is the host" would
have to change first.

## 9. What stays the same for one reader

The quill, `POST /turns` and its stream, the scribe, commands, the default actor, the voice, tear-out, fork, every
model request, the log format, the evals and the cassettes. The only visible change is the "Read together" button.

While two or more members are claimed, `POST /turns` is refused (409, "the table is writing this page together"), so a
third window cannot write around the round.

## 10. How it is built

- **`Server/Table.fs`**: one `MailboxProcessor` per story, like `Scribe`, so a round closes exactly once. State: the
  page number, and for each claim the reader, member, open feeds and line. Pure `step` function, tested without a server.
- **Routes** under `/api/stories/{id}/table`: the feed (GET), and `claim`, `leave`, `line`, `write` (POST).
- **Feed events:** `Table` (the snapshot), the turn's own events through `StoryView.eventForPlayers`, and `Changed`. A
  bounded queue per listener; a full one is let go and reconnects, as in `Voice.relay`.
- **`takeTurn`** splits into the request part and `writePage`, which the table also calls. A table's page runs with a
  token of the server's, not a request's. One reader's turn keeps `RequestAborted`. Both send to the feed, so a reader
  who joins during a page learns of it.
- **`Backend.Turn`** takes the lines (`{ Member: CharacterId option; Words: string } list`) in place of one string. One
  reader is a single line with no member, and gives today's request.
- **Page:** `play()` in `main.ts` splits into "send" and "show the page being written"; the feed drives the second.

Left out on purpose: timers, chat, reader names, private views, spectators, votes, a reader with two members, saved
claims, matching page positions.

## 11. Tickets

| # | Ticket | Size | Needs |
|---|---|---|---|
| A | Refuse requests from other sites: `Host` and `Origin` checks on changing requests and the voice socket | S | Nothing. Do it now |
| B | `/flee` and `/yield` work for a party of two or more | S | Nothing. Do it now |
| C | The table on the server: claims, lines, closing, the feed, a page on the server's time (fake engine) | M | B |
| D | The table on the page: Read together, whose line is in, following the page, joining muted (Playwright, two browser contexts) | M | C |
| E | Lines to actions: commands by member, one labelled text, the frozen set and its gate | M, GPU for the gate | C |
| F | Guests on the home network: join code, what a guest may do | M | A, D, Ryan's yes to question 1 |

C, D and E give two windows on one PC. F gives a second device on the sofa.
A real check of fun comes after E: Ryan and one other person play ten pages.

## 12. Questions for Ryan

1. **May the server be opened to the home network, under the guest rule in section 8?** Recommended: yes, http and a
   join code, Private network only. Without it the feature is two windows on this PC, and C to E are hardly worth it.
2. **With a party bigger than the readers, who plays the rest?** Recommended: anyone may move them in their line, and
   in a fight they get the default order. The other way is that a reader claims two members and writes two lines.
3. **Does one device read aloud for the room?** Recommended: yes, the one that opened the table; the others join muted.
