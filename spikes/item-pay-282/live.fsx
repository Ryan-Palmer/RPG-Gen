// #282 mark 6 (docs/design/item-pay.md section 3): the kept pages of the 30 sale tries, scored from their events.
//   dotnet fsi spikes/item-pay-282/live.fsx <runs folder> <label>...     (274-sale-plain is the run before; 274-pay-282 is this one)
// Played with: bash spikes/seller-pays-274/live.sh <exe> pay-282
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
    |> Array.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl")) |> Array.map (fun line -> Path.GetFileName folder, line))
    |> Array.map (fun (run, line) ->
        let saved = (JsonDocument.Parse line).RootElement
        let key = $"""{run} {saved.GetProperty("Item").GetProperty "Id"} r{saved.GetProperty "Repeat"}"""

        match saved.TryGetProperty "Page" with
        | true, page when page.ValueKind = JsonValueKind.Object ->
            match Json.deserialize<Page>(page.GetRawText()) with
            | Ok page -> key, Some page
            | Error error -> failwith $"{key}: {error}"
        | _ -> key, None)

for label in fsi.CommandLineArgs[2..] do
    let all =
        tries label
        |> Array.map (fun (key, page) ->
            let events = page |> Option.map Evolve.pageEvents |> Option.defaultValue []
            let coin = events |> List.choose (function GoldChanged(who, cp) when who = fenn -> Some cp | _ -> None)

            let coins =
                events
                |> List.exists (function
                    | ItemCreated item -> item.Holder = HeldBy fenn && Promises.worth item > 0
                    | _ -> false)

            let timing name = page |> Option.bind (fun page -> page.Timings.TryFind name) |> Option.defaultValue 0.0
            key, page, coin |> List.exists (fun cp -> cp < 0), coin |> List.exists (fun cp -> cp > 0), coins, timing)

    let count test = all |> Array.filter test |> Array.length

    printfn
        "%s: tries %d, no page %d, charged %d, purse up %d, paid twice %d; pages asked %d, turned %d, coins dropped %d"
        label
        all.Length
        (count (fun (_, page, _, _, _, _) -> page.IsNone))
        (count (fun (_, _, charged, _, _, _) -> charged))
        (count (fun (_, _, _, up, _, _) -> up))
        (count (fun (_, _, _, up, coins, _) -> up && coins))
        (count (fun (_, _, _, _, _, timing) -> timing "saleasked" > 0.0))
        (count (fun (_, _, _, _, _, timing) -> timing "saleturned" > 0.0))
        (count (fun (_, _, _, _, _, timing) -> timing "coinsdropped" > 0.0))

    for key, page, charged, up, coins, _ in all do
        if charged || not up || coins then
            printfn "  %s charged %b, purse up %b, coins as an item %b" key charged up coins
            page |> Option.iter (fun page -> printfn "    %s" (Json.serialize page.Requested))
