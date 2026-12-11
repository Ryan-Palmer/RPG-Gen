// #179: party attacks on round pages, by actor and weapon (orders the player gave, not code's defaults).
// Party = PlayerCharacter ids created in the run. Usage: dotnet fsi weapons.fsx <run folder> [...]
open System.IO
open System.Text.Json

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let pages =
    runs
    |> List.collect (fun run ->
        File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
        |> Array.filter ((<>) "")
        |> Array.map (fun line -> JsonDocument.Parse(line).RootElement.GetProperty "Page")
        |> Array.toList)

let party =
    pages
    |> List.collect (fun page ->
        [ for event in page.GetProperty("Events").EnumerateArray() do
              match event.TryGetProperty "CharacterCreated" with
              | true, character ->
                  match character.TryGetProperty "Kind" with
                  | true, kind when kind.ValueKind = JsonValueKind.String && kind.GetString() = "PlayerCharacter" ->
                      yield character.GetProperty("Id").GetString() |> string
                  | _ -> ()
              | _ -> () ])
    |> Set.ofList

printfn "party ids: %A" party

let attacks =
    pages
    |> List.collect (fun page ->
        let defaulted =
            match page.TryGetProperty "Defaulted" with
            | true, list when list.ValueKind = JsonValueKind.Array -> [ for id in list.EnumerateArray() -> id.GetString() |> string ]
            | _ -> []

        [ for action in page.GetProperty("Actions").EnumerateArray() do
              let actor = action.GetProperty("Actor").GetString() |> string
              let kind = action.GetProperty "Kind"

              if kind.ValueKind = JsonValueKind.Object && party.Contains actor then
                  match kind.TryGetProperty "Attack" with
                  | true, attack ->
                      let weapon =
                          match attack.TryGetProperty "weapon" with
                          | true, held when held.ValueKind = JsonValueKind.String -> held.GetString() |> string
                          | _ -> ""

                      yield actor, List.contains actor defaulted, weapon, action.GetProperty("Intent").GetString() |> string
                  | _ -> () ])

let ordered = attacks |> List.filter (fun (_, byCode, _, _) -> not byCode)
printfn "party attacks %d; from player orders %d" attacks.Length ordered.Length

ordered
|> List.countBy (fun (actor, _, weapon, _) -> actor, weapon)
|> List.sort
|> List.iter (printfn "  %A")

ordered
|> List.filter (fun (_, _, weapon, _) -> weapon = "")
|> List.truncate 20
|> List.iter (fun (actor, _, _, intent) -> printfn "   no weapon: %s: %s" actor intent)
