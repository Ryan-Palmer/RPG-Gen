// Party attacks in round pages: weapon null vs set, per actor; party = PlayerCharacter ids from page-0 events.
open System.IO
open System.Text.Json
let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let rows =
    runs |> List.collect (fun run ->
        File.ReadAllLines(Path.Combine(run, "pages.jsonl")) |> Array.filter ((<>) "") |> Array.map (fun l -> JsonDocument.Parse(l).RootElement) |> Array.toList)
let party =
    rows |> List.collect (fun root ->
        let page = root.GetProperty "Page"
        [ for ev in page.GetProperty("Events").EnumerateArray() do
            match ev.TryGetProperty "CharacterCreated" with
            | true, body ->
                let c = body.EnumerateObject() |> Seq.head |> fun p -> if p.Name = "character" then p.Value else body
                let c = if c.TryGetProperty("Kind") |> fst then c else body
                match c.TryGetProperty "Kind" with
                | true, k when k.ValueKind = JsonValueKind.String && k.GetString() = "PlayerCharacter" -> yield c.GetProperty("Id").GetString()
                | _ -> ()
            | _ -> () ]) |> Set.ofList
printfn "party ids: %A" party
let attacks =
    rows |> List.collect (fun root ->
        let page = root.GetProperty "Page"
        let defaulted = match page.TryGetProperty "Defaulted" with | true, d when d.ValueKind = JsonValueKind.Array -> [ for x in d.EnumerateArray() -> x.GetString() ] | _ -> []
        [ for a in page.GetProperty("Actions").EnumerateArray() do
            let actor = a.GetProperty("Actor").GetString()
            match a.GetProperty("Kind").ValueKind, a.GetProperty "Kind" with
            | JsonValueKind.Object, k ->
                match k.TryGetProperty "Attack" with
                | true, body when party.Contains actor ->
                    let weapon = match body.TryGetProperty "weapon" with | true, w when w.ValueKind = JsonValueKind.String -> w.GetString() | _ -> ""
                    yield actor, List.contains actor defaulted, weapon, a.GetProperty("Intent").GetString()
                | _ -> ()
            | _ -> () ])
printfn "party attacks %d; from player orders %d" attacks.Length (attacks |> List.filter (fun (_, d, _, _) -> not d) |> List.length)
attacks |> List.filter (fun (_, d, _, _) -> not d) |> List.countBy (fun (a, _, w, _) -> a, w) |> List.sort |> List.iter (printfn "  %A")
attacks |> List.filter (fun (_, d, w, _) -> not d && w = "") |> List.truncate 20 |> List.iter (fun (a, _, _, i) -> printfn "   null: %s: %s" a i)
