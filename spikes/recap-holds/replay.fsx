/// The accounts of a saved server story again, with this build's rules and the answers the log still holds. No model.
/// `dotnet fsi spikes/recap-holds/replay.fsx <stories folder> <story id>`. An answer that failed is in calls.jsonl; one that was
/// kept is taken as it was; one that was read and too long stands in the log only with its account of the new pages.
#load "../told-dead-563/count-read.fsx"
open System.IO
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

let folder, id = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let story =
    match Store.load (Store.StoriesRoot folder) id with
    | Ok story -> story
    | Error error -> failwith error

let failed =
    [ for line in File.ReadLines(Path.Combine(folder, id, "calls.jsonl")) do
          use call = JsonDocument.Parse line
          let root = call.RootElement

          if root.GetProperty("Stage").GetString() = "chronicle" then
              match root.TryGetProperty "Failed" with
              | true, text -> root.GetProperty("Number").GetInt32(), text.GetString()
              | _ -> () ]
    |> Map.ofList

let again (told: Page list) (page: Page) =
    let story = told @ [ { page with Chronicle = None } ]

    match page.Chronicle with
    | None -> story
    | Some saved ->
        let answer =
            match failed.TryFind page.Number with
            | Some text -> TablePrompts.cutOffChronicle text |> Option.map Ok |> Option.defaultValue (Error "cut off")
            | None ->
                Ok
                    { ThesePages = saved.ThesePages
                      WholeStory = saved.WholeStory }

        let entry =
            (TableCalls.chronicleEntry (fun _ _ -> Task.FromResult answer) "" story CancellationToken.None).Result

        match entry with
        | Some(Ok(chronicle, reason)) ->
            printfn "## page %d: before %d letters, now %d (%s)" page.Number saved.WholeStory.Length chronicle.WholeStory.Length (defaultArg reason "kept")

            if reason.IsSome then
                printfn "In brief: %s\nThe story so far: %s\n" chronicle.ThesePages chronicle.WholeStory

            told @ [ { page with Chronicle = Some chronicle } ]
        | _ ->
            printfn "## page %d: none" page.Number
            story

story.Pages |> List.fold again [] |> ignore
