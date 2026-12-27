// #425 and #493: each case's page with #537's ties put in: would the plan's own being now come instead of a new one, and do the
// notes to the storyteller call for somebody who is in the story already? No model.
//   dotnet fsi spikes/known-already-425/notes.fsx <cases.json> <sample.json> [<sample.json>]     (cases or samples of the ignored folder)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Case = { N: int; Run: string; Story: string; Page: int; First: string; Made: string }
type Row = { N: int; Run: string; Story: string; Page: int; Kind: string; Who: string list }

let orFail result = result |> Result.defaultWith (fun error -> failwith $"{error}")
let args = fsi.CommandLineArgs |> Array.toList |> List.tail

let storyOf =
    let read (run: string) =
        Images.readSet $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl" |> orFail |> List.map (fun (scenario, seed, pages) -> $"{scenario} s{seed}", pages) |> Map.ofList

    let cache = System.Collections.Concurrent.ConcurrentDictionary<string, Map<string, Page list>>()
    fun run story -> (cache.GetOrAdd(run, read))[story]

/// The story's pages before `number`, each with the ties that today's rule makes and the saved page lacks.
let tiedBefore (pages: Page list) (number: int) =
    pages
    |> List.filter (fun page -> page.Number < number)
    |> List.fold
        (fun (world, past, extra) page ->
            let events = Evolve.pageEvents page
            let after = Evolve.fold world page.Events
            let saved = events |> List.choose (function CastBound(key, _, _) -> Some key | _ -> None)
            let ties = StoryArc.bind after page.Number page.Events |> List.filter (function CastBound(key, _, _) -> not (List.contains key saved) | _ -> false)
            Evolve.fold (Evolve.fold world events) ties, past @ [ { page with Events = page.Events @ ties } ], extra + ties.Length)
        (Evolve.empty, [], 0)

let calls (world: World) (past: Page list) (names: string list) =
    let keys = names |> List.map Names.nameKey
    (NotebookPrompts.notebookNote world past false false).Split '\n'
    |> Array.filter (fun line -> names |> List.exists (fun name -> PlayersView.named name line) || keys |> List.exists (fun key -> (Names.nameKey line).Contains key))
    |> Array.toList

for case in File.ReadAllText args.Head |> Json.deserialize<Case list> |> orFail do
    let pages = storyOf case.Run case.Story
    let page = pages |> List.find (fun page -> page.Number = case.Page)
    let world, past, extra = tiedBefore pages case.Page

    let comes =
        page.Requested
        |> List.choose (function CreateCharacter spec when Names.nameKey spec.Name = Names.nameKey case.Made -> Decide.castNamesake world spec | _ -> None)
        |> List.map _.Name

    printfn $"#{case.N} {case.First} => {case.Made}: new ties {extra}; comes instead: {comes}"
    for line in calls world past [ case.First ] do printfn $"     {line.Substring(0, min 330 line.Length)}"

for file in args.Tail do
    for row in File.ReadAllText file |> Json.deserialize<Row list> |> orFail do
        if List.contains (row.Run, row.Page) [ "20261225-201338-399-talk2-head", 12; "20261225-030531-493-new", 12; "20261225-060727-492-tune2-new", 16; "20261225-075548-492-gate-new", 12; "20261225-084311-400-head3", 10 ] then
            let world, past, extra = tiedBefore (storyOf row.Run row.Story) row.Page
            printfn $"ARRIVES {row.Run} {row.Story} p{row.Page} {row.Kind} {row.Who}: new ties {extra}"
            for line in calls world past row.Who do printfn $"     {line.Substring(0, min 330 line.Length)}"
