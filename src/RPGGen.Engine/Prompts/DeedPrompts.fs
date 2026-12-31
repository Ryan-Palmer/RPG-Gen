/// Is one hero's act a deed at the story's great moment (docs/design/deed-turns.md)? Asked after the dice and before the page is
/// told, for each act apart, in both option orders. The roll stays out: whether the deed came off is the dice's to say. The
/// moment and the danger are the DM's own plan: these questions are never shown to the players.
module RPGGen.Engine.DeedPrompts

open RPGGen.Core

/// What stands before the heroes. `Danger`: who or what is behind it and what it wants; "" for none.
type Moment =
    {
        What: string
        Danger: string
        /// The question the whole story answers, in its last act alone: there a deed must act on what that turns on.
        Settles: string option
    }

let rule =
    "You help run a D&D storybook. At a great moment of the story you read what one character does, and say whether it is a deed that may change how the moment goes. Judge what is tried, not whether it can work. Words count when they are meant to make somebody do or stop something. Looking, listening, searching, asking to learn something, planning, waiting, hiding, leaving, only helping somebody else to do the deed, and saying that it is already over are not deeds."

let private lines (moment: Moment) (input: string) (actor: string) (intent: string) =
    [ $"What stands before the characters: {moment.What}"
      if moment.Danger <> "" then
          $"The danger behind it: {moment.Danger}"
      match moment.Settles with
      | Some question -> $"The question it will settle: {question}"
      | None -> ()
      $"The player typed: {input}"
      $"What {actor} does: {intent}"
      "" ]

let question (moment: Moment) (input: string) (actor: string) (intent: string) (order: string list) =
    let asked, yes, no =
        match moment.Settles with
        | None ->
            $"Does {actor} act on something or somebody that the moment put there?",
            $"{actor} does something to it, against it or for it, or helps somebody whom it struck",
            $"{actor} only looks, asks, plans, waits or leaves, or does something that has nothing to do with it"
        | Some _ ->
            $"Does {actor} act on the very thing that the question turns on?",
            $"{actor} acts on the danger, on whoever is behind it, or on the person or thing whose fate is at stake, so that the question may be answered by it",
            $"{actor} only looks, asks, plans, waits or leaves, or does something useful beside it that leaves the danger and what is at stake as they were"

    lines moment input actor intent
    @ asked :: QuestionPrompts.optionLines (Map [ "YES", yes; "NO", no ]) order
    @ [ QuestionPrompts.oneWord order ]
    |> String.concat "\n"
