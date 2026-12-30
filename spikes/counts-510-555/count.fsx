// #510 and #555 on saved pages since a day: each ordinary quest that ended, and each page where somebody outside the party gains gold
// that no hero pays. Story runs, and the sheets' single turns. No model.
//   dotnet fsi spikes/counts-510-555/count.fsx [from] [to]
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let arg at other = fsi.CommandLineArgs |> Array.tryItem at |> Option.defaultValue other
let from, until = arg 1 "20261229", arg 2 "20261231"

let folders =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun folder -> Path.GetFileName folder >= from && Path.GetFileName folder < until)
    |> Array.sort

type Turn = { Where: string; Before: World; Earlier: Page list; Page: Page }

let stories =
    [ for folder in folders do
          if File.Exists(Path.Combine(folder, "pages.jsonl")) then
              match StoryJudge.readStories folder with
              | Ok found ->
                  for story in found do
                      for turn in Saved.turns (Path.GetFileName folder, story) do
                          { Where = $"{turn.Run} {turn.Story} p{turn.Page.Number}"
                            Before = turn.Before
                            Earlier = story.Pages |> List.filter (fun page -> page.Number < turn.Page.Number)
                            Page = turn.Page }
              | Error error -> eprintfn "not read %s: %s" (Path.GetFileName folder) (error.ToString()) ]
    |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)

let sheets =
    [ for folder in folders do
          let file = Path.Combine(folder, "outcomes.jsonl")

          if File.Exists file then
              for line in File.ReadLines file do
                  let read =
                      match RPGGen.Engine.Json.deserialize<MechanicsSheet.Outcome> line with
                      | Error error -> eprintfn "WHY %s" (let text = $"{error}" in text.Substring(0, min 260 text.Length)); None
                      | Ok outcome ->
                          try Some(outcome, (MechanicsScenes2.scene outcome.Scene).Page) with _ -> None

                  match read with
                  | None -> eprintfn "a line of %s is not read" (Path.GetFileName folder)
                  | Some(outcome, first) ->
                      yield!
                          outcome.Pages
                          |> List.mapFold (fun (pages: Page list) page ->
                              { Where = $"{Path.GetFileName folder} {outcome.Id} r{outcome.Repeat}"
                                Before = Evolve.ofPages pages
                                Earlier = pages
                                Page = page }, pages @ [ page ]) [ first ]
                          |> fst ]

let one (text: string) = text.Replace("\n", " ")
let ordinary (world: World) quest = not (World.isJob world quest)

let show name (turns: Turn list) =
    printfn "=== %s: %d turn pages" name turns.Length

    for turn in turns do
        let events = Evolve.pageEvents turn.Page
        let party = turn.Before.Party

        for event in events do
            match event with
            | QuestEnded(quest, outcome) when ordinary turn.Before quest && turn.Before.Quests.ContainsKey quest ->
                printfn "QUEST | %s | %A | GOAL %s | IN %s | BEAT %s" turn.Where outcome turn.Before.Quests[quest].Goal (one turn.Page.Input) (one turn.Page.Beat)
            | _ -> ()

        let paid = events |> List.exists (function GoldChanged(who, gold) -> gold <= 0 && List.contains who party | _ -> false)

        for event in events do
            match event with
            | GoldChanged(who, gold) when gold > 0 && not (List.contains who party) && not paid ->
                printfn "PURSE | %s | %s %d | IN %s | BEAT %s" turn.Where (Id.character who) gold (one turn.Page.Input) (one turn.Page.Beat)
            | _ -> ()

show "stories" stories
show "sheets" sheets

// #510: the lines where the goal is not met: how often played, how often the quest ended, and what today's rules make of each end:
// the hand-over question is put (GOODS), or code itself ends it (CODE).
let isTold (turn: Turn) =
    [ "quest-05"; "quest-06"; "own-n5"; "own-n6"; "own-k"; "own-f4"; "own-f5"; "own-r10"; "own-p7"; "quest-13"; "quest-15"; "own-n3"; "own-n4" ]
    |> List.exists (fun id -> turn.Where.Contains($" {id}"))

printfn "=== not met"

for id, some in sheets |> List.filter isTold |> List.groupBy (fun turn -> (turn.Where.Split ' ')[1]) do
    let ended =
        some
        |> List.filter (fun turn ->
            Evolve.pageEvents turn.Page |> List.exists (function QuestEnded(quest, _) -> ordinary turn.Before quest | _ -> false))

    printfn "%s | played %d | ended %d | %s" id some.Length ended.Length (one some.Head.Page.Input)

    for turn in ended do
        let goods = (QuestTerms.asked turn.Before turn.Page.Requested).IsSome
        let quest = turn.Before.Quests.Values |> Seq.head
        printfn "   %s | GOODS %b CODE %b | %s" turn.Where goods (QuestPaid.isDone turn.Before turn.Page.Requested quest) (one turn.Page.Beat)

let tried (turns: Turn list) =
    turns |> List.filter (fun turn -> turn.Page.Requested @ (turn.Page.FirstOps |> Option.defaultValue []) |> List.exists (function CompleteQuest(quest, _) -> ordinary turn.Before quest | _ -> false))

for turn in tried stories do
    printfn "TRIED %s | %s | %A" turn.Where (one turn.Page.Input) (Evolve.pageEvents turn.Page |> List.exists _.IsQuestEnded)

for turn in stories do
    for event in Evolve.pageEvents turn.Page do
        match event with
        | QuestEnded(quest, _) -> printfn "ENDED %s | job %b | %s" turn.Where (World.isJob turn.Before quest) (one turn.Page.Input)
        | _ -> ()
