// #383: the counts of docs/design/waiting-dangers.md, from pages.tsv and the saved stories. No model. Build first.
// dotnet fsi count.fsx <runs folder> [scenes]   "scenes" prints the plan's scene questions (story text: never commit it)
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Row = { Build: string; Story: string; Danger: string; Kind: string; Page: int; Act: string; Dice: string; Did: string }

let rows =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "pages.tsv"))
    |> Array.skip 1
    |> Array.map (_.Split('\t'))
    |> Array.map (fun cell -> { Build = cell[0]; Story = cell[1]; Danger = cell[2]; Kind = cell[3]; Page = int cell[4]; Act = cell[5]; Dice = cell[6]; Did = cell[7] })
    |> List.ofArray

let isAbout row = row.Act <> "other"
let cameOut row = isAbout row && (row.Dice = "won" || row.Dice = "none")

let runs =
    [ "old", "20261222-080325-288-head1"
      "new", "20261225-144023-rehearsal-bell"
      "new", "20261225-152554-rehearsal-greyhollow"
      "new", "20261225-160514-rehearsal-compass" ]

let turns =
    [ for build, run in runs do
          match RPGGen.Eval.StoryJudge.readStories (Path.Combine(fsi.CommandLineArgs[1], run)) with
          | Ok stories -> for story in stories do for turn in Saved.turns (run, story) do (build, turn.Story, turn.Page.Number), turn
          | Error error -> failwith $"{error}" ]
    |> Map.ofList

let turnOf row = turns[(row.Build, row.Story, row.Page)]

/// A signal code has with no model: a hero's roll won, no roll needed, or a blow at nobody here.
let signal row =
    let turn = turnOf row
    turn.Page.Rolls
    |> List.exists (function
        | Checked(actor, _, _, _, won) | Contested(actor, _, _, _, won) -> won && List.contains actor turn.Before.Party
        | Unrolled _ -> true
        | Refused(_, why) -> why.Contains "nobody here is its target"
        | _ -> false)

for build in [ "new"; "old" ] do
    let here = rows |> List.filter (fun row -> row.Build = build)
    let about = here |> List.filter isAbout
    let out = here |> List.filter cameOut
    printfn $"""## {build}: {here.Length} pages, {about.Length} about the danger"""
    for dice in [ "won"; "none"; "lost"; "refused" ] do
        let some = about |> List.filter (fun row -> row.Dice = dice)
        printfn $"""  {dice}: {some.Length}, nothing came of {some |> List.filter (fun row -> row.Did = "same") |> List.length}"""
    printfn $"""  acts: %A{here |> List.countBy _.Act}"""
    printfn $"""  code's own signal: {about |> List.filter signal |> List.length} of {about.Length} about it, {here |> List.filter (isAbout >> not) |> List.filter signal |> List.length} of {here.Length - about.Length} others"""
    let nudged = here |> List.filter (fun row -> let turn = turnOf row in turn.Page.Round.IsNone && (NotebookPrompts.notebookNote turn.Before turn.Earlier false false).Contains "This scene has run")
    printfn $"""  told to end the scene: {nudged.Length}"""

for (build, story, danger, kind), pages in rows |> List.groupBy (fun row -> row.Build, row.Story, row.Danger, row.Kind) do
    let first = pages |> List.tryFind cameOut |> Option.map _.Page
    let after = first |> Option.map (fun page -> pages |> List.filter (fun row -> row.Page > page) |> List.length) |> Option.defaultValue 0
    let foes =
        [ for row in pages do
              let turn = turnOf row
              let asked = Dangers.question (turn.Earlier @ [ turn.Page ])
              match asked with
              | Some(Dangers.Threatens foe) -> $"asked {foe.Name}"
              | Some(Dangers.Answered foe) -> $"answered {foe.Name}"
              | None -> "no" ]
        |> List.countBy id
    printfn $"""{build} {story} | {danger} | {kind} | {pages.Length} pages, {pages |> List.filter isAbout |> List.length} about it; first came out p{first}, {after} pages after | #286 today: %A{foes}"""
    if fsi.CommandLineArgs.Length > 2 then
        for question, on in pages |> List.choose (fun row -> (turnOf row).Before.Notebook.Scene |> Option.map (fun scene -> scene.Question, row.Page)) |> List.groupBy fst do
            printfn $"""      p{on |> List.map snd |> List.min}-{on |> List.map snd |> List.max}: {question}"""

/// From which page the plan's scene question is about the danger (my reading; `scenes` prints the questions).
let aboutIt =
    Map
        [ ("new", "the Gutter-Snakes"), 10
          ("new", "the Iron Scavenger"), 13
          ("new", "the thing below"), 15
          ("old", "the Sergeant, and the boots behind him"), 9
          ("old", "the thing that drags"), 16
          ("old", "the thudding on the stairs"), 12
          ("old", "the stranger with the lantern"), 19
          ("old", "the thudding in the surf"), 1 ]

printfn "## the first page that would end it: the scene is about it and in its third page or later, and an act about it came out"
for (build, danger), pages in rows |> List.groupBy (fun row -> row.Build, row.Danger) do
    match aboutIt.TryFind(build, danger) with
    | None -> printfn $"{build} {danger}: the scene asks about something else"
    | Some from ->
        let ends =
            pages
            |> List.tryFind (fun row ->
                let turn = turnOf row
                row.Page >= from && turn.Page.Round.IsNone && cameOut row
                && (turn.Before.Notebook.Scene |> Option.exists (fun scene -> Notebook.sceneAge turn.Earlier scene >= 2)))
        let last = pages |> List.map _.Page |> List.max
        match ends with
        | Some row -> printfn $"{build} {danger}: p{pages.Head.Page} to p{last}, would end on p{row.Page} ({row.Act}, {row.Dice}); {last - row.Page} pages of the stall after it"
        | None -> printfn $"{build} {danger}: p{pages.Head.Page} to p{last}, never"

printfn "## scenes in the six new stories"
for (build, story), pages in turns |> Map.toList |> List.map (fun ((build, story, page), turn) -> (build, story), (page, turn)) |> List.groupBy fst do
    let scenes = pages |> List.choose (fun (_, (page, turn)) -> turn.Before.Notebook.Scene |> Option.map (fun scene -> scene.Question, page)) |> List.countBy fst
    printfn $"{build} {story}: {scenes |> List.map snd}"
