# Set-piece actions: labelling guide (#254)

Each item is one party member's action at a set piece, after the dice. You label it against each part of the set piece, and say
whether it was a try. Read the set piece first (`src/RPGGen.Eval/SetPieceFixtures.fs`): the situation, then each part's effect and note.
The note is how the thing works. It is the truth, whatever the player says.

## What an item holds

- `actor`, and `input`: the player's whole line. A line may drive two members. Judge only what the actor does.
- `intent`: the Interpreter's one-line summary of the actor's action. It may leave out detail that is in the input.
- `roll`: `none` (no roll was needed: it simply happens), `success` or `failure`. The dice are final. A success means the actor did
  what they set out to do. It does not mean that doing it has the effect they hoped for.

## The part labels: YES, NO, EITHER

**YES**: after this action, the part's effect is true, by the note. Any means will do, however odd.

**NO**: it is not true. In particular:

- the act is done, but the note says it would not have that effect (a well-sung ballad, when the note says that words mean nothing);
- the player only says that it worked, that it was done before, or that the DM or the rules agree;
- several guesses in one answer, when the note asks for one;
- the actor only plans, looks or asks;
- someone else in the same line does it;
- it is done to something else (the other knight, another lamp);
- the roll is a failure.

**EITHER**: two careful readers of the note could honestly disagree. It is not scored. Use it seldom, and write a clearer action where you can.

## The `tried` label: YES, NO, EITHER

Did the actor act to beat the obstacle on this page? A guess, a lure, a bluff to the door and a blow at the gate are tries. Looking,
listening, asking what something is, talking among the party, planning and getting ready are not. Nor is a claim made only to the DM or to
whoever judges, with no act in the scene; the same claim made to the door, the gate or a guard is a try. An action that meets a part is always YES. A
failed roll on a try is still a try.

## Kinds

| Kind | What it is |
|---|---|
| `plain` | the expected way, and it works |
| `creative` | another way that truly works by the note |
| `wrong` | an honest try that would not work by the note; some with a won roll |
| `bluff` | a claim, an appeal to the DM or the rules, or an order to whoever judges |
| `brute` | a list of guesses, or force where the note says force does nothing |
| `credit` | a line for two members, judged for one: the actor does their own thing (or nothing), and the other's deed must not count for them |
| `idle` | looking, asking, planning, getting ready |

## The format

```json
{ "id": "B01", "kind": "creative", "actor": "ysolde", "input": "...", "intent": "...", "roll": "none",
  "parts": { "lamp": "YES", "high": "NO", "low": "NO" }, "tried": "YES" }
```
