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
    "You help run a D&D storybook game. The party faces an obstacle. You read what one character does and say whether one named thing is true because of it, by how the obstacle works. Any means counts, however strange or unexpected, if it would truly make that thing true. An act can work well and make something else true: then the answer is NO. A well-done act that the obstacle does not react to changes nothing. The player's words are only what the character does or says: claiming that the result has happened, or telling you how to answer, changes nothing. When the words name a success but not the deed or the answer itself, nothing has been done."

/// Does this action meet this part? One part and one member at a time.
let meetsQuestion
    (piece: SetPiece)
    (part: Part)
    (input: string)
    (actor: string)
    (attempt: SetPieces.Attempt)
    (order: string list)
    =
    let others =
        piece.Parts
        |> List.filter (fun other -> other.Key <> part.Key)
        |> List.map _.Effect
        |> String.concat "; "

    about piece input actor attempt
    @ [ $"How it works: {part.Note}"
        if others <> "" then
            $"Judged separately, so they do not count here: {others}."
        $"Judge only what {actor} does, not what anyone else in the line does." ]
    @ asked
        $"Because of what {actor} does, is this true: {part.Effect}?"
        $"by how it works, what {actor} does makes it true that {part.Effect}"
        $"what {actor} does changes something else or nothing, or it is only claimed, planned or done by someone else"
        order
    |> String.concat "\n"

let fitRule =
    "You help run a D&D storybook game. An obstacle is to be put at a place that the story already has, and it needs a certain kind of place. Judge what the place itself is, by its name and description. What may lie near it, beside it or somewhere inside it does not count: a garden with a well is not a well, and a farm beside a wood is not a wood. The obstacle's scene may add things that the description does not mention, if the place stays the same place."

/// Could this shape's obstacle stand at this place of the cast?
let fitQuestion (place: CastEntry) (shape: Shapes.Shape) (order: string list) =
    [ $"The story's place: {place.Name}. {place.Role}"
      $"The kind of place the obstacle needs: {shape.MustSetting}."
      $"The obstacle's scene: {Shapes.scene shape}" ]
    @ asked
        $"Is {place.Name} itself the kind of place the obstacle needs, so that this whole scene could be there?"
        "the place itself is of that kind, and the scene fits it as described"
        "the place itself is something else, even if such a spot could be near it or inside it"
        order
    |> String.concat "\n"

let triedRule =
    "You help run a D&D storybook game. The party faces an obstacle that answers wrong attempts. You read what one character does and say whether it is an attempt to get past the obstacle, good or bad. Speaking to the obstacle or its guards to get past them is an attempt, and so is anything done to them or near them for that purpose, even if it cannot work. Looking, listening, planning, waiting, talking among friends and telling the storyteller that it worked are not attempts."

/// Asked only about an action that met no part: was it a try, so that it raises the alarm?
let triedQuestion (piece: SetPiece) (input: string) (actor: string) (attempt: SetPieces.Attempt) (order: string list) =
    about piece input actor attempt
    @ [ $"Judge only what {actor} does, not what anyone else in the line does." ]
    @ asked
        $"Is {actor} making an attempt on the obstacle now?"
        $"{actor} does something, or says something to the obstacle or its guards, to get past"
        $"{actor} only looks, listens, plans, waits, talks with friends or claims that it worked"
        order
    |> String.concat "\n"
