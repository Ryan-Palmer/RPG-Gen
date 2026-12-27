// What held code back on the gate pages where the field names another place near by and no op moved them (#552). No model.
#load "pages.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
let reader = File.ReadAllLines "evals/arrivals/ends-gate-a.tsv" |> Array.map (fun l -> let p = l.Split '\t' in p[0], p[1]) |> Map.ofArray
let items = [ for i in JsonDocument.Parse(File.ReadAllText "evals/arrivals/ends-gate.json").RootElement.EnumerateArray() -> string (i.GetProperty("Id").GetString()), i ] |> Map.ofList
for line in File.ReadAllLines "I:/Repos/RPGGen/evals/runs/20261227-552-ends/gate.jsonl" do
    let r = JsonDocument.Parse(line).RootElement
    let id = string (r.GetProperty("Id").GetString())
    let item = items[id]
    let g (n: string) = string (item.GetProperty(n).GetString())
    match Pages.turns |> List.tryFind (fun t -> t.Run = g "Run" && t.Story = g "Story" && t.Page.Number = item.GetProperty("Number").GetInt32()) with
    | None -> printfn "%s not found" id
    | Some t ->
        let ends = r.GetProperty("Answer").GetProperty("EndsAt").GetString() |> string
        let here = Id.location t.Before.PartyLocation
        let moved = match r.TryGetProperty "MovedTo" with | true, v when v.ValueKind = JsonValueKind.String -> true | _ -> false
        if ends <> here && ends <> "on-the-way" && ends <> "elsewhere" && (not moved || r.GetProperty("Reached").GetBoolean()) then
            let place = t.Before.Locations |> Map.tryFind (LocationId ends) |> Option.map _.Name |> Option.defaultValue "?"
            let words = (t.Page.Input + "\n" + (r.GetProperty("Answer").GetProperty("Beat").GetString() |> string)).ToLowerInvariant()
            let bare = place.ToLowerInvariant()
            let bare = if bare.StartsWith "the " then bare.Substring 4 else bare
            let idle = World.heroes t.Before |> List.exists (fun h -> h.Life <> Dead && not (t.Page.Actions |> List.exists (fun a -> a.Actor = h.Id)))
            printfn "%s reader=%s here=%s field=%s name-in-words=%b idle=%b reached=%b" id reader[id] here ends (words.Contains bare) idle (r.GetProperty("Reached").GetBoolean())
