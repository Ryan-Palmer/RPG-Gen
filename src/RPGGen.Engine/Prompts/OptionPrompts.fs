/// The prompts of the options panel (#298, docs/design/options-panel.md): a few suggested actions for the player. Not in
/// play: only the evals call it. Both calls read only what the players know (`TablePrompts.playersKnow`).
module RPGGen.Engine.OptionPrompts

open System

/// The writer: one move of each kind it is asked for.
let writer =
    """You suggest what the party might do next in a D&D storybook game. The player picks one of your moves, or writes
their own. You see only what the players know.

For each move give who does it, what it is about, and the words: one plain sentence of at most fourteen words that
starts with that hero's name and says what they try to do, in the present tense. Each move must be something they could
start right now with what is here and what they carry. Say only what they try, never how it turns out, and never state as
fact anything the page has not shown.

Each move follows from what is happening on the latest page or from what the party is after. Each is a deed that would
make the next page different, not getting ready for one. No two moves are about the same person, thing or place, and each
would take the story a different way."""

/// What each kind of move is, as the writer is told.
let kindLine =
    function
    | "Talk" -> "Talk: say or ask something particular to someone here."
    | "Search" -> "Search: look closely at something to learn what the party does not know yet."
    | "Act" -> "Act: do something with hands, strength, a tool or a skill that changes the scene."
    | "Go" -> "Go: the party leaves here by one of the ways out, for something they want there."
    | _ -> "Surprise: something playful or daring that few would think of, and that still fits."

/// The writer's request: what the players know, the names each kind may be about, then the kinds asked for.
let writeUser (known: string) (named: (string * string) list) (kinds: string list) =
    [ known
      ""
      "WHO AND WHAT A MOVE CAN BE ABOUT (id: name):"
      yield! named |> List.map (fun (id, name) -> $"- {id}: {name}")
      ""
      "Write one move of each of these kinds:"
      yield! kinds |> List.map (fun kind -> $"- {kindLine kind}") ]
    |> String.concat "\n"

/// The rule of the ranking question.
let rankRule =
    "You help the player of a D&D storybook game choose what the party does next. You see what the players know and the "
    + "moves on offer, and name the one most players would enjoy most now: it answers what is happening, it leads "
    + "somewhere, and it makes sense here."

/// The ranking question: the moves in the order given, each with its letter; answered by one letter.
let rankQuestion (known: string) (moves: (string * string) list) =
    [ known
      ""
      "THE MOVES:"
      yield! moves |> List.map (fun (letter, words) -> $"{letter}: {words}")
      ""
      $"""Answer with one letter: {String.Join(", ", moves |> List.map fst)}.""" ]
    |> String.concat "\n"
