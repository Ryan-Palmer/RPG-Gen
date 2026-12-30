// #581, docs/design/epilogue.md: saved stories made into ended books, as #569's trial did (spikes/last-page-569/play.fsx): the
// acts after the last one that ended are cut off. No model. dotnet fsi spikes/epilogue-581/books.fsx  prints counts only.
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

type Book = { Run: string; Scenario: string; Seed: int; Ready: Page list; Line: string }

let cut (pages: Page list) (number: int) =
    let world = Evolve.ofPages pages
    let arc = world.Arc.Value
    let act = arc.Acts |> List.find (fun act -> act.Number = number)
    let leads = arc.Beats |> List.filter (fun beat -> beat.Act > number) |> List.map _.Lead |> Set.ofList
    let fronts = arc.Acts |> List.filter (fun act -> act.Number > number) |> List.map _.Front.Name |> Set.ofList

    let short =
        { arc with
            Ending = act.Question
            Acts = arc.Acts |> List.filter (fun act -> act.Number <= number)
            Beats = arc.Beats |> List.filter (fun beat -> beat.Act <= number) }

    let notebook =
        { world.Notebook with
            Secrets = world.Notebook.Secrets |> List.filter (fun secret -> not (leads.Contains secret.Truth))
            Clocks = world.Notebook.Clocks |> List.filter (fun clock -> not (fronts.Contains clock.Name)) }

    let last = List.last pages

    List.take (pages.Length - 1) pages
    @ [ { last with
            Plotted = Some notebook
            Arced = Some((last.Arced |> Option.defaultValue []) @ [ ArcDrafted short ]) } ]

let isReady (pages: Page list) =
    let world = Evolve.ofPages pages

    StoryArc.closing world && world.Combat.IsNone && world.Serving.IsNone
    && not (World.allDown world) && not (World.partyDead world)

/// The last page whose act ended and whose next page is a turn that the player typed, the story cut there.
let bookOf (run: string) (story: StoryJudge.Story) =
    let pages = story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd

    pages
    |> List.rev
    |> List.tryPick (fun page ->
        match
            StoryArc.eventsOf page |> List.tryPick (function ActEnded(act, _) -> Some act | _ -> None),
            List.tryItem (page.Number + 1) pages
        with
        | Some act, Some next when next.Round.IsNone && not (next.Input.StartsWith "We go ") ->
            let ready = cut (List.truncate (page.Number + 1) pages) act
            if isReady ready then
                Some { Run = run; Scenario = story.Scenario; Seed = story.Seed; Ready = ready; Line = next.Input }
            else None
        | _ -> None)

let hash (text: string) = Convert.ToHexString(Security.Cryptography.MD5.HashData(Text.Encoding.UTF8.GetBytes text))

/// Closed as it stands, for a count before its last page is played.
let closed (pages: Page list) =
    let last = List.last pages
    List.take (pages.Length - 1) pages
    @ [ { last with Arced = Some((last.Arced |> Option.defaultValue []) @ [ BookClosed last.Number ]) } ]

/// One book of each opening: the longest.
let all =
    Directory.GetDirectories runs
    |> Array.filter (fun folder ->
        let name = Path.GetFileName folder
        String.CompareOrdinal(name, "20261224") >= 0 && String.CompareOrdinal(name, "20261230") < 0)
    |> Array.Parallel.collect (fun folder ->
        let path = Path.Combine(folder, "pages.jsonl")
        try
            if File.Exists path && File.ReadAllText(path).Contains "\"ActEnded\"" then
                StoryJudge.readStories folder |> Result.defaultValue [] |> List.choose (fun story -> try bookOf (Path.GetFileName folder) story with _ -> None) |> Array.ofList
            else [||]
        with _ -> [||])
    |> List.ofArray
    |> List.groupBy (fun book -> book.Ready.Head.Narration)
    |> List.map (snd >> List.sortBy (fun book -> -book.Ready.Length, book.Run) >> List.head)
    |> List.sortBy (fun book -> hash $"{book.Run}/{book.Scenario}/{book.Seed}")
