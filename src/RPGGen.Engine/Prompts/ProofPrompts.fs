/// The proof writer and its two checks (#380, docs/design/earned-shown.md): what the party finds for themselves, when nobody
/// is there to tell a truth they have earned. Not in play yet.
module RPGGen.Engine.ProofPrompts

open System
open RPGGen.Core
open RPGGen.Core.Proofs

let writer =
    [ "You are the dungeon master of an illustrated D&D storybook, planning in secret between pages. The heroes have earned a hidden truth, and nobody is there who could tell it to them. Plan one proof: something they find for themselves when they next look around, that leaves no doubt about the truth."
      ""
      "- Somebody who has read only the last page and then meets the proof must be able to say the whole truth: who or what it is, and what for or why. A clue points toward a truth. A proof settles it."
      "- Where: what holds the proof, from the list. none, if nothing there could show this truth."
      "- Kind: Thing is the thing itself laid open, or what is left of it. Act is the truth happening in plain sight, done by a creature or a thing; it ends there, comes no closer and speaks to nobody. Writing is words that somebody had a reason to leave there, quoted in full. Take Writing only when no Thing and no Act can show the whole truth."
      "- Shows: one or two sentences with only what eyes, ears, nose or hands meet, as the storyteller could put it on a page. Never say what it means, what it proves or what anybody thinks. Never name the heroes."
      "- Keep to the last page and to the clues, and never contradict them. Show something new: not a clue once more." ]
    |> String.concat "\n"

let private oneLine (text: string) = text.ReplaceLineEndings " "

let private listed (names: string list) = if names.IsEmpty then "nobody" else String.Join(", ", names)

/// The request; `refused` is what was wrong with the first try, if this is the second.
let user (moment: Moment) (refused: (Proof * string) option) =
    [ $"World: {moment.Genre}; tone: {moment.Tone}."
      $"The place: {moment.Place}."
      $"""Where: one of {places moment |> String.concat ", "}."""
      $"The heroes: {listed moment.Heroes}. Also there, and telling nothing: {listed moment.Here}."
      ""
      $"The last page: {oneLine moment.Narration}"
      ""
      "Clues:"
      yield! moment.Clues |> List.map (fun clue -> $"- {clue}")
      ""
      $"THE HIDDEN TRUTH: {moment.Truth}"
      match refused with
      | Some(proof, problem) ->
          ""
          $"Your first try was refused, because {problem}: {proof.Shows}"
          "Plan another."
      | None -> ()
      ""
      "WRITE NOW: the proof." ]
    |> String.concat "\n"

let private yesNo (question: string) (yes: string) (no: string) (order: string list) =
    question :: QuestionPrompts.optionLines (Map [ "YES", yes; "NO", no ]) order
    @ [ QuestionPrompts.oneWord order ]
    |> String.concat "\n"

let private seen (moment: Moment) (proof: Proof) =
    $"The last page: {oneLine moment.Narration}\n\nThen, at {proof.Where}, the party finds: {proof.Shows}\n"

/// Would the proof alone let a reader know the truth?
let showsRule =
    "You help run a D&D 5e storybook game. The player knows only what the pages say. A find shows a hidden truth when a reader who did not know it can now say all of it from what is found. A sign, a hint or a part of it does not show it."

let showsQuestion (moment: Moment) (proof: Proof) (order: string list) =
    $"{seen moment proof}Hidden truth: {moment.Truth}\n"
    + yesNo
        "Does this find show the reader the whole truth?"
        "from the find a reader can say who or what it is, and what for or why"
        "a reader must still guess, or learns only a part"
        order

/// Could it be found there, by what the page says?
let fitsRule =
    "You help run a D&D 5e storybook game. A find fits when it could have been there all along, at that place or on that thing, and nothing on the last page goes against it."

let fitsQuestion (moment: Moment) (proof: Proof) (order: string list) =
    seen moment proof
    + "\n"
    + yesNo
        "Does this find fit the place and the last page?"
        "it could be there, and nothing on the page goes against it"
        "it could not be there, or the page goes against it"
        order
