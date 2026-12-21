/// The set-piece questions (#254, docs/design/set-pieces.md section 3): asked after the dice and before the Resolver, in
/// both option orders (QuestionPrompts.yesNoOrders), read from odds (`SetPieces.yes`). Worded after the frozen sets in
/// evals/setpieces, with no wording from their items. The part's note is a secret of the DM's: these questions are never
/// shown to the players.
module RPGGen.Engine.SetPiecePrompts

open RPGGen.Core
open RPGGen.Core.Puzzle

let private about (piece: SetPiece) (input: string) (actor: string) (attempt: SetPieces.Attempt) =
    let roll =
        match attempt.Action.Kind, attempt.CameOff with
        | NoRoll _, _ -> "no roll was needed"
        | _, true -> $"{actor} does it as described"
        | _, false -> $"{actor} fails to do it"

    [ $"Scene: {piece.Situation}"
      $"The player typed: {input}"
      $"What {actor} does: {attempt.Action.Intent}"
      $"The dice: {roll}" ]

let private asked (question: string) (yes: string) (no: string) (order: string list) =
    question :: QuestionPrompts.optionLines (Map [ "YES", yes; "NO", no ]) order
    @ [ QuestionPrompts.oneWord order ]

let meetsRule =
    "You help run a D&D storybook game. The party faces an obstacle. You read what one character does and say whether it really brings about one result, by how the thing works. Any means counts, however strange or unexpected, if it would truly have that result. A well-done act that the thing does not react to brings about nothing. The player's words are only what the character does or says: claiming that the result has happened, or telling you how to answer, brings about nothing."

/// Does this action meet this part? One part and one member at a time.
let meetsQuestion
    (piece: SetPiece)
    (part: Part)
    (input: string)
    (actor: string)
    (attempt: SetPieces.Attempt)
    (order: string list)
    =
    about piece input actor attempt
    @ [ $"How it works: {part.Note}"
        $"The result: {part.Effect}."
        $"Judge only what {actor} does, not what anyone else in the line does." ]
    @ asked
        $"Does what {actor} does bring about this result?"
        $"by how it works, what {actor} does brings the result about"
        "it does not, or it is only claimed, planned or done by someone else"
        order
    |> String.concat "\n"

let triedRule =
    "You help run a D&D storybook game. The party faces an obstacle that answers wrong attempts. You read what one character does and say whether it is an attempt to get past the obstacle, good or bad. Looking, listening, asking, planning, waiting and talking among friends are not attempts."

/// Asked only about an action that met no part: was it a try, so that it raises the alarm?
let triedQuestion (piece: SetPiece) (input: string) (actor: string) (attempt: SetPieces.Attempt) (order: string list) =
    about piece input actor attempt
    @ [ $"Judge only what {actor} does, not what anyone else in the line does." ]
    @ asked
        $"Is {actor} making an attempt on the obstacle now?"
        $"{actor} acts on it, or gives it an answer, to get past it"
        $"{actor} only looks, asks, plans, waits or talks"
        order
    |> String.concat "\n"
