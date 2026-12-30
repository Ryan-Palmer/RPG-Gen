/// The beat written after code has settled the page (#582, docs/design/beat-after-log.md): the Resolver writes its beat
/// before its ops, so the two do not always agree, and the storyteller follows the beat.
module RPGGen.Engine.RetoldPrompts

open RPGGen.Core

/// Field order is the reasoning order.
type Retold =
    { Beat: string
      Says: string
      Summary: string }

let teller =
    """You keep the record of an illustrated D&D storybook. A page has been played: the player wrote what the heroes
do, the dice fell, and the rules settled what came of it. You write down what happened, for the storyteller who writes
the page after you.

Beat: two to four plain sentences, present tense, saying what happens on this page, including how people react.
- WHAT IS SO holds every change of this page. Tell each one that a player would want to know: coin with its sum and who
  pays whom, who gives a thing and who has it now, a wound, a cure, a place they reach, a promise, a new person or thing.
- What WHAT IS SO does not hold has not changed. Nobody pays, gets, loses or makes anything beside it, nobody is hurt or
  healed, nobody arrives or leaves.
- The dice hold: a failure fails and a success succeeds. When the player's words ask for something that did not happen,
  say that it did not.
- Bring in no new person, thing, place or event. How people feel, speak and move is yours.
Says: only what the person named under WHO ANSWERS says aloud, one or two short sentences in their own voice; empty when
nobody is named.
Summary: one sentence, past tense, for the table of contents."""

/// The spoken words alone: the call often begins them with the speaker's name, as in a play.
let spoken (speaker: string) (says: string) =
    let says = says.Trim()

    if says.StartsWith(speaker + ":", System.StringComparison.OrdinalIgnoreCase) then
        says.Substring(speaker.Length + 1).Trim().Trim('"')
    else
        says

/// What the first answer wrote, before anything was settled.
type First =
    { Beat: string
      Reply: (Character * string) option }

let user (slice: string) (said: string) (dice: string) (facts: string list) (notes: string) (first: First) =
    let changes =
        match facts with
        | [] -> "- nothing has changed"
        | facts -> facts |> List.map (fun fact -> "- " + fact) |> String.concat "\n"

    let reply =
        match first.Reply with
        | None -> ""
        | Some(person, words) ->
            $"\n\nWHO ANSWERS: {person.Name}. Before the outcome was settled they were to say: \"{words}\"\nKeep what these words tell the party: news, a name, a way, a reason, a price, a refusal. Change what WHAT IS SO does not bear out: they do not hand over, sell, take or thank for anything that has not changed hands. As long and as lively as before."

    // What is so comes after the draft, to be read last.
    $"{slice}\nTHE PLAYER WRITES:\n{said}\n\nFIRST DRAFT of the Beat, written before the outcome was settled:\n{first.Beat}\nKeep every piece of news in it that a player would want: a clue, a name, a way onward, a reason, what somebody is like. Change or leave out what WHAT IS SO and the dice do not bear out.{reply}\n\nTHE DICE:\n{dice}\n\nWHAT IS SO:\n{changes}{notes}\n\nWrite the Beat, Says and the Summary."
