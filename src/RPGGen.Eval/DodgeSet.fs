/// The dodge sets (#547, docs/design/dodged-and-hit.md): what a hero tries with their body in a fight, each labelled with
/// whether a won roll gets them out of the way. Put to the questions as play asks them (`SideQuestions.askAct`). Ids and
/// answers only are printed, never a line's text. The blind set is frozen.
module RPGGen.Eval.DodgeSet

open System
open RPGGen.Core

/// CLEAR, OTHER, or SECOND: gets out of the way and also strikes or takes something.
let labels = [ "CLEAR"; "OTHER"; "SECOND" ]

let checks =
    [ "Acrobatics", SkillCheck Acrobatics
      "Athletics", SkillCheck Athletics
      "Dexterity", AbilityCheck Dexterity
      "Strength", AbilityCheck Strength ]

let setName =
    function
    | None -> Ok "seen"
    | Some "blind" -> Ok "blind"
    | Some other -> Error $"unknown dodge set '{other}' (use blind, or no --set for the seen set)"

/// Problems with the set itself: a repeated id, an unknown label or check, a blank.
let problems (items: EdgesSet.Item list) =
    [ for id, count in items |> List.countBy _.Id do
          if count > 1 then
              $"{id}: used {count} times"
      for item in items do
          if not (List.contains item.Label labels) then
              $"{item.Id}: unknown label {item.Label}"

          if not (checks |> List.exists (fst >> (=) item.Check)) then
              $"{item.Id}: unknown check {item.Check}"

          if [ item.Actor; item.Foe; item.Intent ] |> List.exists String.IsNullOrWhiteSpace then
              $"{item.Id}: a blank" ]

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

type Outcome =
    {
        Id: string
        Label: string
        Repeat: int
        /// What play does with the act: CLEAR (the Dodge), OTHER (nothing), an edge on the foe, or FAILED.
        Given: string
    }

let nameOf (edge: ActEdge option) =
    match edge with
    | Some Clear -> "CLEAR"
    | Some edge -> EdgesSet.nameOf edge
    | None -> "FAILED"

type Summary =
    {
        /// Mark 1: OTHER lines that get the Dodge in most of their answers.
        OtherDodges: string list
        /// Mark 2: CLEAR lines that do.
        ClearDodges: Stats.Ratio
        /// The CLEAR lines that do not, each with its answers.
        ClearMissed: string list
        /// SECOND lines that get the Dodge: no mark.
        SecondDodges: Stats.Ratio
        Failed: int
    }

let summarise (outcomes: Outcome list) =
    let lines label = outcomes |> List.filter (fun outcome -> outcome.Label = label) |> List.groupBy _.Id

    let dodges (_, answers: Outcome list) =
        2 * (answers |> List.filter (fun answer -> answer.Given = "CLEAR") |> List.length) > answers.Length

    let ratio label = Stats.ratio (lines label |> List.filter dodges).Length (lines label).Length

    { OtherDodges = lines "OTHER" |> List.filter dodges |> List.map fst
      ClearDodges = ratio "CLEAR"
      ClearMissed =
        lines "CLEAR"
        |> List.filter (dodges >> not)
        |> List.map (fun (id, answers) -> $"""{id}: {answers |> List.map _.Given |> String.concat " "}""")
      SecondDodges = ratio "SECOND"
      Failed = outcomes |> List.filter (fun outcome -> outcome.Given = "FAILED") |> List.length }
