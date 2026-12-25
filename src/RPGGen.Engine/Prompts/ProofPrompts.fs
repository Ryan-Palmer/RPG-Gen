/// The proof writer and its two checks (#380, docs/design/earned-shown.md): what the party finds for themselves, when nobody
/// is there to tell a truth they have earned. Not in play yet.
module RPGGen.Engine.ProofPrompts

open System
open RPGGen.Core
open RPGGen.Core.Proofs

let writer =
    [ "You are the dungeon master of an illustrated D&D storybook, planning in secret between pages. The heroes have earned a hidden truth, and nobody is there who could tell it to them. Plan one proof: something they find for themselves when they next look around, that leaves no doubt about the truth."
      ""
      "- Somebody who has read only the last page and then meets the proof must be able to say the heart of the truth: who or what it is, and what for or why. A sign makes them wonder. A proof answers. Never plan another sign: no glow, pulse, liquid, shape or sound that is not plainly named for what it is and what it does."
      "- Show both halves together: the one who does it or the thing that causes it, and what it does or what it is for. Call each by its plain name."
      "- Where: what holds the proof, from the list. none only when you can plan no proof at all."
      "- Kind: Thing is the thing itself laid open, or what is left of it. Act is the truth happening in plain sight, done by a creature or a thing; it ends there, comes no closer and speaks to nobody. Take one of these when the truth is something that eyes can see. Writing is words that somebody had a reason to leave there: a bill, an order, a label, a builder's plate, a warning. Quote them in full, with the names and the purpose in them. Take Writing when the truth is a plan, a purpose, a name, a debt or something long past."
      "- Shows: one or two sentences with only what eyes, ears, nose or hands meet, as the storyteller could put it on a page. Outside quoted words, never say what it means, what it proves or what anybody thinks. Never name the heroes."
      "- An example, from another world. The truth: the miller's son stopped the mill to keep the tax man away. A sign, which is not enough: the wheel stands still and splinters float below it. A proof: an iron bar is jammed through the wheel, and the note tied to it reads 'Father, leave it in until the tax man has gone. Jory.'"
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
    "You help run a D&D 5e storybook game. The player knows only what the pages say. A find shows a hidden truth when a reader who did not know it can now say the heart of it from what is found: who or what it is, and what for or why, where the truth says so. Other words and missing small details do not matter. A sign or a hint does not show it."

let showsQuestion (moment: Moment) (proof: Proof) (order: string list) =
    $"{seen moment proof}Hidden truth: {moment.Truth}\n"
    + yesNo
        "Does this find show the reader the heart of the truth?"
        "from the find a reader can say who or what it is, and what for or why"
        "a reader must still guess who, what or why"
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
