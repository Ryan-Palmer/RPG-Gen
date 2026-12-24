/// #329: do small whole sums make the rules refuse more? Every saved page's ops go through Core again (`Decide.applyInOrder`)
/// from the world before the page, and each refused op is written as a line. Run it with this build and with a build from
/// before the change (the same file with the other folder's DLLs), then compare the two lists. No model.
/// dotnet fsi spikes/gold-only-329/replay.fsx <runs folder> <out file>   (build tests/RPGGen.Engine.Tests first)
#r "../../tests/RPGGen.Engine.Tests/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../tests/RPGGen.Engine.Tests/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../tests/RPGGen.Engine.Tests/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../tests/RPGGen.Engine.Tests/bin/Debug/net11.0/RPGGen.Engine.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let context (world: World) (page: Page) : Decide.Context =
    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      MayStopFighting = Set.empty
      RoundPage = page.Round.IsSome
      Budget = Decide.Budget.Unchecked
      Denials =
        if page.Round.IsSome then
            None
        else
            Some(Denials.ofPage world (page.Actions |> List.map (fun action -> action, page.Rolls))) }

let field (name: string) (element: JsonElement) =
    match element.TryGetProperty name with
    | true, value -> Some value
    | _ -> None

/// A run's file holds many stories, each line naming its own; a plain page is a line of the file's one story.
let stories (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line ->
        try
            use document = JsonDocument.Parse line
            let root = document.RootElement
            let page = field "Page" root |> Option.defaultValue root
            let named = [ "Key"; "Scenario"; "Seed"; "Arm" ] |> List.choose (fun name -> field name root |> Option.map string)
            Some(String.Join("/", Path.GetRelativePath(runs, file) :: named), Json.deserialize<Page> (page.GetRawText()))
        with _ ->
            None)
    |> Seq.toList
    |> List.groupBy fst
    |> List.map (fun (story, pages) -> story, List.map snd pages)

/// The refused ops of one story whose pages all read and start at the opening.
let replay (story: string, read: Result<Page, string> list) =
    let pages = read |> List.choose Result.toOption

    if pages.Length < read.Length || pages.IsEmpty || pages.Head.Number <> 0 || pages |> List.exists (fun page -> page.Number >= pages.Length) then
        None
    else
        let worlds = pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty

        List.zip (List.take pages.Length worlds) pages
        |> List.filter (fun (_, page) -> page.Number > 0 && not page.Requested.IsEmpty)
        |> List.map (fun (world, page) ->
            let applied = Decide.applyInOrder (context world page) world page.Requested

            applied.Rejected
            |> List.map (fun rejection ->
                let index = page.Requested |> List.tryFindIndex ((=) rejection.Op) |> Option.defaultValue -1
                let kind = (string rejection.Op).Split([| ' '; '('; '\n' |])[0]
                $"{story}|{page.Number}|{index}|{kind}|{List.last rejection.Errors}"))
        |> Some

let results =
    Directory.GetFiles(runs, "pages.jsonl", SearchOption.AllDirectories)
    |> Array.Parallel.collect (stories >> List.map replay >> List.toArray)

let read = results |> Array.choose id
let lines = read |> Seq.collect List.concat |> Seq.sort |> Seq.toArray
File.WriteAllLines(out, lines)
printfn "%d stories (%d unread), %d pages with ops, %d ops refused" read.Length (results.Length - read.Length) (read |> Array.sumBy _.Length) lines.Length
