// Can each act still come to its end? (no model, Core's own rules). A plan's world is spoiled in the worst ways, then a
// player who goes to every place takes each event that the rules give, with the code that runs after a page between.
//   dotnet build tests/RPGGen.Server.Tests
//   dotnet fsi spikes/no-dead-ends/walk.fsx <report> [--campaigns <folder>]... <run or story folder>...
// Names from the player's own files stay in the report, which belongs in .run.
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/RPGGen.Server.Tests.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/Expecto.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

open RPGGen.Server.Tests.FinishTests

let pagesOf (folder: string) : (string * Page list) list =
    let path = Path.Combine(folder, "pages.jsonl")

    if not (File.Exists path) then
        []
    else
        let read =
            [ for line in File.ReadLines path do
                  try
                      use document = JsonDocument.Parse line
                      let root = document.RootElement

                      match root.TryGetProperty "Page" with
                      | true, page ->
                          let story = $"""{root.GetProperty "Scenario"}-s{root.GetProperty("Seed").GetInt32()}"""

                          match Json.deserialize<Page> (page.GetRawText()) with
                          | Ok page -> yield $"{Path.GetFileName folder}/{story}", page
                          | Error _ -> ()
                      | _ ->
                          match Json.deserialize<Page> line with
                          | Ok page -> yield Path.GetFileName folder |> string, page
                          | Error _ -> ()
                  with _ ->
                      () ]

        read |> List.groupBy fst |> List.map (fun (story, pages) -> story, List.map snd pages)

let arguments = fsi.CommandLineArgs |> Array.tail |> List.ofArray
let report = List.head arguments

let rec split (campaigns: string list) (folders: string list) (rest: string list) =
    match rest with
    | "--campaigns" :: folder :: rest -> split (folder :: campaigns) folders rest
    | folder :: rest -> split campaigns (folder :: folders) rest
    | [] -> campaigns, folders

// STRICT=1: the party only picks up what lies about.
let party =
    if Environment.GetEnvironmentVariable "STRICT" = "1" then Party.PicksUp else Party.GetsIt

let campaignFolders, folders = split [] [] (List.tail arguments)

let campaigns, unread = CampaignStore.all campaignFolders

let fromCampaigns =
    campaigns
    |> List.collect (fun ready ->
        walk party $"campaign {ready.Events.Length}" (Evolve.fold Evolve.empty ready.Events))

let stories = folders |> List.collect pagesOf

let results =
    stories
    |> List.map (fun (story, pages) ->
        try
            let world = Evolve.ofPages pages

            match world.Arc with
            | Some _ -> Some(walk party story world)
            | None -> None
        with error ->
            Some
                [ { Story = story
                    Act = 0
                    Spoil = "replay"
                    Why = error.Message
                    FromFile = false } ])
    |> List.choose id

let found = fromCampaigns @ List.concat results

File.WriteAllLines(
    report,
    [ for one in found -> $"{one.Story}\tact {one.Act}\t{one.Spoil}\t{one.FromFile}\t{one.Why}" ]
)

printfn "%d campaigns (%d unread), %d stories with a plan" campaigns.Length unread.Length results.Length
printfn "campaign findings %d, story findings %d" fromCampaigns.Length (List.concat results).Length

for (spoil, fromFile), group in found |> List.groupBy (fun one -> one.Spoil, one.FromFile) do
    printfn "%s (file plan %b): %d in %d stories" spoil fromFile group.Length (group |> List.distinctBy _.Story).Length
