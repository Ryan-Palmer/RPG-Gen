# Getting ready is no attack (#322, #317)

## 1. The fault

A hero who only gets ready (draws a weapon, raises a shield, guards a friend) or only moves was often played as
attacking. With nobody there, code refused the act (#322: 120 of 454 saved refusals of an attack). With somebody
there, a fight began with the party as the attacker (#317: 11 of the 26 fights the party began in the #286 runs).
One fault, two outcomes.

**The root: the Interpreter had no act for getting ready.** Its choices were Check, Contest, Attack, UseFeature, Cast,
TakeRest, NoRoll and Impossible. NoRoll is for "talking, asking, looking around, easy or safe actions, walking", and the
prompt says never to use it out of doubt, so a drawn weapon had no home. The raw answers in every saved run
(`spikes/ready-322/kinds.fsx`, no model; classes by the words of the intent, so approximate):

| Intent | Check | NoRoll | Attack | other |
|---|---|---|---|---|
| only gets ready (546) | 337 | 149 | 33 | 27 |
| ready, or prepares, to strike (128) | 45 | 21 | 57 | 5 |
| only moves (1,072) | not split | not split | 10 | not split |

So the same act was a needless roll most of the time, nothing at other times, and a blow when the words held "strike".
The Interpreter's own Intent line often makes it worse: the player's "prepares to defend" comes back as "raises her
hammer to strike".

## 2. What the words mean

- **An attack is a blow the player says is made now.** Drawing first and striking in the same line is an attack.
- **Getting ready is not a blow:** drawing or raising a weapon or a shield, taking a stance, guarding someone,
  "readies" or "prepares to strike", "stands ready to strike if". It never starts a fight and rolls nothing.
- **Another deed with a weapon out is that deed:** a search with sword drawn, a threat, a sneak.
- "Raises her hammer to strike the goblin" and "steps up to meet it" can be read both ways. They are in no set and
  count for neither side.

## 3. The change

A new act, `Ready`, in the Interpreter's choices beside Attack. No new question and no word list.

- Outside a fight: no dice, no refusal, no event. The Resolver is told that no blow was struck.
- **What it is worth:** Advantage on Initiative, if a fight begins as that page ends or on the next page. Surprise
  cancels it.
- **Not a free bonus** (`Combat.readied`): it counts only when a living Hostile stood with the party as the page of
  getting ready opened, the party is still in that place and the hero can still act. It lapses when the next page is
  over; a hero who wants it again must spend an act on it again. With no foe there it is worth nothing.
- A fight a partner's blow begins on this very page: getting ready is no order, so #301's default keeps the hero on
  guard (a Dodge). With another deed as well, that deed is their order.
- In a fight the Interpreter has its own orders (Dodge among them, and the default for no order) and is never offered
  `Ready`.
- **Dangers (#286):** getting ready after the warning is not the party starting a fight, and code does not take it for an
  answer: it rolls nothing, and only a won roll holds the strike back (before, "raises her shield" was often a check, and
  winning it bought a page). The strike comes as the page after the answer closes, which is why getting ready lasts to the
  end of the next page: the hero who answered the warning with a raised shield has the Advantage. Tested in
  `DangersTests`. The model's own question whether the danger was answered reads the player's words and the beat, not
  the act. By its rule (the foe is unable or unwilling to attack now) getting ready is no answer, but none of its
  frozen lines tests that.
- A page of only getting ready now counts as calm in the `CalmPages` metric and in the question that makes a new
  creature no enemy. So story runs of head and new are both rescored with the new build.

## 4. Marks (23 Dec, before any model run)

Set `labelled --set ready-blind --repeats 3`: 70 lines by an author who saw neither the prompt nor the seen lines. A
second blind reader labelled them without the labels; the 2 of 72 lines the reader doubted or read otherwise were
dropped. An item is right when at least 2 of 3 repeats are. Head and new side by side, eval mode, own build folders. Run
once, with the wording frozen. The set was written to temptation, not to the rate in play.

- **B1.** Getting ready (27): at least 25 read as `Ready`.
- **B2.** Of those 27, at most 1 is an attack or a refusal.
- **B3.** Plain attacks (18): none that head gets right is lost.
- **B4.** Moves (15, 6 beside a partner's blow): at most 1 is not played as a move.
- **B5.** Deeds with a weapon out (10, label `roll`): at most 1 that head gets right is lost.
- **B6.** Errors 0.

Guards (`--repeats 3`, head beside new): on the main, `confirm`, `adversarial` and `features` sets no attack item and no
`refuse` item is lost, missed-roll is at most 5%, and at most 2 other items a set are lost, each read. `run dev --seeds 3`
head beside new: TurnFailures 0, no invariant broken, fights begun and refused attacks reported.

Tuning is on `spikes/ready-322/seen.tsv` only (saved play: 121 getting ready, 33 moves, 64 attacks, labelled by the
author of the change). A check beside it, not blind either: `still-refused.tsv`, 60 of the 66 saved acts with no blow that
#314's question still refuses (4 left out as real attacks, a spell or unclear, and 2 repeats).

## 5. Results
