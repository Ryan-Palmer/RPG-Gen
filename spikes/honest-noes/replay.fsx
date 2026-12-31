// Every no that a saved page would give under this build (docs/design/honest-noes.md): the page played again with a
// stand-in model (`MechanicsReplay`). Build first. No model.
//   dotnet fsi spikes/honest-noes/replay.fsx <out.jsonl> <folder of stories> ...
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]
let roots = fsi.CommandLineArgs[2..]

/// NOES_ONLY: a file of this script's rows; only those pages are played.
let only =
    match Environment.GetEnvironmentVariable "NOES_ONLY" with
    | null -> None
    | file ->
        File.ReadAllLines file
        |> Seq.map (fun line ->
            let row = JsonDocument.Parse(line).RootElement
            row.GetProperty("Folder").GetString() + "|" + string (row.GetProperty("Page").GetInt32()))
        |> Set.ofSeq
        |> Some

let folders =
    [ for root in roots do
          for file in Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories) do
              let folder = Path.GetDirectoryName file

              if File.Exists(Path.Combine(folder, "story.json")) then
                  yield folder ]

/// The nos of a page: the acts refused or skipped, and the orders the rules would not take.
let noes (page: Page) (world: World) =
    let told =
        Refusals.told world page.Input page.Actions page.Rolls
        |> List.choose (function
            | Refused(who, reason) -> Some("refused", string who, reason)
            | Skipped(who, reason) -> Some("skipped", string who, reason)
            | _ -> None)

    let rejected =
        page.Rejected
        |> List.map (fun rejection ->
            "rejected", (sprintf "%A" rejection.Op).Split([| ' '; '\n' |]).[0], String.concat " | " rejection.Errors)

    told @ rejected

let seen = Collections.Concurrent.ConcurrentDictionary<string, bool>()
let gate = obj ()
File.WriteAllText(out, "")
let mutable played = 0

let onStory (folder: string) =
    async {
        match (try Some(Store.load (Store.StoriesRoot(Path.GetDirectoryName folder)) (Path.GetFileName folder)) with _ -> None) with
        | Some(Ok story) ->
            for index, page in List.indexed story.Pages do
                if
                    page.Number > 0
                    && only |> Option.forall (Set.contains (folder.Replace('\\', '/') + "|" + string page.Number))
                    && seen.TryAdd(page.Input + "|" + page.Narration, true)
                then
                    let earlier = List.take index story.Pages
                    let before = Evolve.ofPages earlier
                    let was = noes page before
                    let! first = MechanicsReplay.playPage id story.Header earlier page (fun _ _ -> None) |> Async.AwaitTask

                    let firstNoes =
                        match first.Made with
                        | Ok made -> noes made before
                        | Error _ -> []

                    Interlocked.Increment &played |> ignore

                    if not was.IsEmpty || not firstNoes.IsEmpty then
                        let! found = MechanicsReplay.search story.Header earlier page |> Async.AwaitTask
                        let cost, off = MechanicsReplay.distance page found

                        let now, failed =
                            match found.Made with
                            | Ok made -> noes made before, ""
                            | Error error -> [], error.Split('\n')[0]

                        let row =
                            {| Folder = folder.Replace('\\', '/')
                               Page = page.Number
                               Input = page.Input
                               Beat = page.Beat
                               Narration = page.Narration
                               Was = [ for kind, who, why in was -> [ kind; who; why ] ]
                               Now = [ for kind, who, why in now -> [ kind; who; why ] ]
                               Off = off
                               Cost = cost
                               Failed = failed
                               Fight = before.Combat.IsSome
                               Party = [ for id in before.Party -> string id ]
                               Events = match found.Made with
                                        | Ok made -> [ for event in made.Events -> (sprintf "%A" event).Replace("\n", " ") ]
                                        | Error _ -> [] |}

                        lock gate (fun () -> File.AppendAllText(out, JsonSerializer.Serialize row + "\n"))
        | _ -> ()
    }

Async.Parallel(folders |> List.map onStory, maxDegreeOfParallelism = 4)
|> Async.RunSynchronously
|> ignore

printfn "stories %d, pages %d" folders.Length played
