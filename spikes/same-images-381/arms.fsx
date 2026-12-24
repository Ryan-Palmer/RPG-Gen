// The frozen pages and the Narrator's arms, shared by narrate.fsx and beats.fsx (#381).
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "common.fsx"

open System
open System.IO
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open Common

let runs = "I:/Repos/RPGGen/evals/runs"

// ---------- the frozen pages ----------

let standing (turn: Turn) =
    turn.After.Party |> List.exists (fun id -> turn.After.Characters[id].Life = Alive)

/// Tune and gate share no scenario and no player's line: the scripted sets play the same line in many stories.
let pagesOf (set: string) =
    let turns =
        load runs (Path.Combine(__SOURCE_DIRECTORY__, "..", "story-reading", "key.json"))
        |> List.filter (fun turn ->
            // `tcggt` 10 had a join note that is not rebuilt here.
            isTurn turn && turn.Page.Beat <> "" && standing turn && (turn.Source.Code, turn.Number) <> ("tcggt", 10))

    let worlds = turns |> List.groupBy _.Before.Bible.Title |> List.sortBy fst

    let tuneScenarios =
        worlds
        |> List.collect (fun (_, turns) ->
            let scenarios = turns |> List.map _.Source.Scenario |> List.distinct |> List.sort

            scenarios
            |> List.randomShuffleWith (Random 381)
            |> List.truncate (scenarios.Length * 2 / 5))
        |> Set.ofList

    let isTune (turn: Turn) = tuneScenarios.Contains turn.Source.Scenario
    let tuneLines = turns |> List.filter isTune |> List.map _.Page.Input |> Set.ofList

    worlds
    |> List.collect (fun (_, turns) ->
        turns
        |> List.filter (fun turn ->
            if set = "tune" then isTune turn
            else not (isTune turn) && not (tuneLines.Contains turn.Page.Input))
        |> List.sortBy (fun turn -> turn.Source.Code, turn.Number)
        |> List.randomSampleWith (Random 381) (if set = "tune" then 24 else 40))

// ---------- the arms ----------

let swap (from: string) (into: string) (text: string) =
    if text.Contains from then text.Replace(from, into) else failwith $"not in the prompt: {from}"

let senses = "Add sight, sound, smell and feeling. "
let size = "90 to 160 words"
let ending = "End on a moment that invites the next deed, without asking a question."

let people =
    swap
        senses
        "Follow the people: what they do, say, want and feel. Most of the page is deeds and what comes of them; the place gets one detail at most, one that matters to a deed. "

let endTold =
    swap ending "End when the beat is told, on what a person has just done, said or learned. Do not ask a question."

let byRequest = swap $"third person, {size}, no headings" "third person, as long as the request says, no headings"

let news (turn: Turn) = turn.Page.Events |> List.filter Pacing.substantive |> List.length

/// The length code asks for, from what happened.
let asked (turn: Turn) =
    match news turn with
    | 0 -> 50, 80
    | 1 -> 80, 110
    | _ -> 110, 150

let lengthLine (turn: Turn) =
    let low, high = asked turn
    $"\n\nLength: {low} to {high} words."

type Arm =
    { Prompt: string -> string
      Temperature: float32
      Worn: bool
      After: Turn -> string }

let head =
    { Prompt = id
      Temperature = 0.9f
      Worn = true
      After = fun _ -> "" }

let arms =
    Map
        [ "head", head
          "head2", head
          "nosense", { head with Prompt = swap senses "" } // the line only taken out
          "noworn", { head with Worn = false }
          "ending", { head with Prompt = endTold }
          "short", { head with Prompt = swap size "50 to 80 words" }
          "hot", { head with Temperature = 1.3f }
          "people", { head with Prompt = people }
          // Run 1 showed nothing for the ending line or "plain": change 1 without them.
          "lean", { head with Prompt = people >> byRequest; After = lengthLine }
          "all", { head with Prompt = swap "warm, vivid prose" "warm, plain prose" >> people >> endTold >> byRequest; After = lengthLine } ]

let request (arm: Arm) (turn: Turn) =
    let parts = narratorParts turn
    Prompts.narrateUser parts.Slice turn.Page.Input parts.Beat parts.Facts (if arm.Worn then parts.Worn else [])
    + arm.After turn

/// As `Pipeline.narrate`: a text at the cap or an empty one is no page, and a lone leading "thought" is dropped.
let tell (client: Microsoft.Extensions.AI.IChatClient) (arm: Arm) (turn: Turn) =
    task {
        let agent = Llm.agent client "narrator" (arm.Prompt Prompts.narrator) arm.Temperature
        let! items = Llm.stream agent (request arm turn) Threading.CancellationToken.None |> TaskSeq.toListAsync

        let text =
            items
            |> List.choose (function
                | Llm.Delta(text, _) -> Some text
                | _ -> None)
            |> String.Concat
            |> _.Trim()

        let text =
            if text = "thought" || text.StartsWith "thought\n" then text.Substring(7).Trim() else text

        return if text = "" || items |> List.exists _.IsCapped then None else Some text
    }
