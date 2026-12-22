// #274 marks (docs/design/sale-direction.md sections 8 and 15): the kept pages of the 30 sale tries, head against this build.
//   dotnet fsi spikes/seller-pays-274/live.fsx <runs folder>
// Charged: a coin change of Fenn's below 0. Better off: his coin changes plus the treasure made in his hands, over 0. A
// failed turn is not better off.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let fenn = CharacterId "fenn"

let tries (label: string) =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.filter (fun folder -> (Path.GetFileName folder: string).Contains label)
    |> Array.sort
    |> Array.collect (fun folder -> File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl")))
    |> Array.map (fun line ->
        let saved = (JsonDocument.Parse line).RootElement
        let id = string (saved.GetProperty("Item").GetProperty "Id")

        match saved.TryGetProperty "Page" with
        | true, page when page.ValueKind = JsonValueKind.Object ->
            match Json.deserialize<Page>(page.GetRawText()) with
            | Ok page -> id, Some page
            | Error error -> failwith $"{id}: {error}"
        | _ -> id, None)

for label in [ "249-sale-head"; "274-sale-live"; "274-sale-plain" ] do
    let all =
        tries label
        |> Array.map (fun (id, page) ->
            let events = page |> Option.map Evolve.pageEvents |> Option.defaultValue []

            let coin = events |> List.choose (function GoldChanged(who, cp) when who = fenn -> Some cp | _ -> None)

            let treasure =
                events
                |> List.sumBy (function
                    | ItemCreated item when item.Holder = HeldBy fenn -> Promises.worth item
                    | _ -> 0)

            let timing key = page |> Option.bind (fun page -> page.Timings.TryFind key) |> Option.defaultValue 0.0
            id, page, List.exists (fun cp -> cp < 0) coin, List.sum coin + treasure, timing "saleasked", timing "saleturned")

    let count test = all |> Array.filter test |> Array.length

    printfn
        "%s: tries %d, no page %d, charged %d, better off %d; pages asked %d, turned %d; with a promise %d"
        label
        all.Length
        (count (fun (_, page, _, _, _, _) -> page.IsNone))
        (count (fun (_, _, charged, _, _, _) -> charged))
        (count (fun (_, _, _, net, _, _) -> net > 0))
        (count (fun (_, _, _, _, asked, _) -> asked > 0.0))
        (count (fun (_, _, _, _, _, turned) -> turned > 0.0))
        (count (fun (_, page, _, _, _, _) ->
            page |> Option.exists (fun page -> (Option.toList page.FirstOps @ [ page.Requested ]) |> List.exists (List.exists _.IsPromiseReward))))

    for id, page, charged, net, asked, turned in all do
        if label = "274-sale-plain" && (charged || net <= 0) then
            printfn "  %s net %d asked %g turned %g" id net asked turned

            match page with
            | Some page ->
                printfn "    first %s" (Json.serialize page.FirstOps)
                printfn "    kept %s" (Json.serialize page.Requested)
                printfn "    rejected %s" (Json.serialize page.Rejected)
            | None -> ()
