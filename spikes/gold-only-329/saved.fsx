/// #329: what saved eval runs say about small sums, and what reading an old log in whole gold does to a purse.
/// Offline, reads raw JSON: dotnet fsi spikes/gold-only-329/saved.fsx <evals/runs folder>
open System
open System.IO
open System.Text.Json

let runs = fsi.CommandLineArgs[1]
let up (copper: int) = int (ceil (float copper / 100.0))

/// Every object under the name `case`, in document order.
let rec find (case: string) (element: JsonElement) : JsonElement list =
    match element.ValueKind with
    | JsonValueKind.Object ->
        [ for property in element.EnumerateObject() do
              if property.Name = case then
                  yield property.Value

              yield! find case property.Value ]
    | JsonValueKind.Array -> [ for part in element.EnumerateArray() do yield! find case part ]
    | _ -> []

let field (name: string) (element: JsonElement) =
    match element.ValueKind with
    | JsonValueKind.Object ->
        match element.TryGetProperty name with
        | true, value -> Some value
        | _ -> None
    | _ -> None

let number name element = field name element |> Option.filter (fun value -> value.ValueKind = JsonValueKind.Number) |> Option.map _.GetInt32()
let text name element = field name element |> Option.map string

type Line =
    { Story: string
      Starts: (string * int) list
      Changes: (string * int) list
      Treasure: (string * int * int) list }

let lines =
    [ for file in Directory.GetFiles(runs, "pages.jsonl", SearchOption.AllDirectories) do
          for line in File.ReadLines file do
              match (try Some(JsonDocument.Parse line) with _ -> None) with
              | None -> ()
              | Some document ->
                  let root = document.RootElement
                  let page = field "Page" root |> Option.defaultValue root

                  match field "Events" page with
                  | None -> ()
                  | Some events ->
                      { Story = String.Join("|", file :: ([ "Key"; "Scenario"; "Seed"; "Arm" ] |> List.choose (fun name -> text name root)))
                        Starts = find "CharacterCreated" events |> List.choose (fun made -> Option.map2 (fun id gold -> id, gold) (text "Id" made) (number "Gold" made))
                        Changes = find "GoldChanged" events |> List.choose (fun change -> Option.map2 (fun who cp -> who, cp) (text "who" change) (number "cp" change))
                        Treasure =
                          find "ItemCreated" events
                          |> List.choose (fun item ->
                              field "Kind" item
                              |> Option.bind (field "Treasure")
                              |> Option.bind (fun kind -> number "valueCp" kind |> Option.orElse (if kind.ValueKind = JsonValueKind.Number then Some(kind.GetInt32()) else None))
                              |> Option.map (fun value -> text "Name" item |> Option.defaultValue "?", value, number "Quantity" item |> Option.defaultValue 1)) } ]

let stories = lines |> List.groupBy _.Story
printfn "%d stories, %d pages" stories.Length lines.Length

let changes = lines |> List.collect _.Changes |> List.map snd
let share label test (sums: int list) = printfn "%-42s %5d of %5d" label (sums |> List.filter test |> List.length) sums.Length
share "charges below 1 gp" (fun cp -> cp > -100) (changes |> List.filter (fun cp -> cp < 0))
share "charges not whole gp" (fun cp -> cp % 100 <> 0) (changes |> List.filter (fun cp -> cp < 0))
share "gains below 1 gp" (fun cp -> cp < 100) (changes |> List.filter (fun cp -> cp > 0))
share "gains not whole gp" (fun cp -> cp % 100 <> 0) (changes |> List.filter (fun cp -> cp > 0))

let purses =
    [ for _, pages in stories do
          let starts = pages |> List.collect _.Starts |> List.distinctBy fst |> List.filter (fun (_, gold) -> gold > 0)

          for who, start in starts do
              let own = pages |> List.collect _.Changes |> List.filter (fst >> (=) who) |> List.map snd
              if not own.IsEmpty then
                  let exact = up (start + List.sum own)
                  let each = up start + (own |> List.sumBy up)
                  each - exact ]

printfn "purses that changed: %d; read event by event, over the exact purse rounded up by (gp, purses):" purses.Length
purses |> List.countBy id |> List.sort |> List.iter (printfn "  %A")

let treasure = lines |> List.collect _.Treasure
printfn "treasure made: %d; worth 0: %d; 1 to 99 cp each: %d; of these a stack: %d" treasure.Length (treasure |> List.filter (fun (_, value, _) -> value = 0) |> List.length) (treasure |> List.filter (fun (_, value, _) -> value > 0 && value < 100) |> List.length) (treasure |> List.filter (fun (_, value, count) -> value > 0 && value < 100 && count > 1) |> List.length)

let over = treasure |> List.filter (fun (_, value, count) -> count > 1 && value > 0) |> List.map (fun (name, value, count) -> name, value, count, up value * count - up (value * count))
printfn "stacks with a value: %d; that gain by reading each piece up:" over.Length
over |> List.filter (fun (_, _, _, more) -> more > 0) |> List.countBy id |> List.sortByDescending (fun ((_, _, _, more), _) -> more) |> List.truncate 25 |> List.iter (printfn "  %A")

let spent =
    [ for _, pages in stories do
          let party = pages |> List.collect _.Starts |> List.filter (fun (_, gold) -> gold > 0) |> List.map fst |> Set.ofList
          pages |> List.collect _.Changes |> List.filter (fun (who, cp) -> cp < 0 && party.Contains who) |> List.length ]

printfn "stories by the number of charges to their party: %A" (spent |> List.countBy id |> List.sort)
printfn "pages a story: %A" (stories |> List.map (snd >> List.length) |> List.countBy id |> List.sortByDescending snd |> List.truncate 8)
printfn "coins in a stack, worth 2 or more pieces (name, valueCp, quantity), times seen:"
treasure |> List.filter (fun (name, value, count) -> count > 1 && value > 0 && Text.RegularExpressions.Regex.IsMatch(name, "(?i)coin|copper|silver|gold|piece")) |> List.countBy id |> List.sortByDescending snd |> List.iter (printfn "  %A")
printfn "charge sums (cp), times seen: %A" (changes |> List.filter (fun cp -> cp < 0) |> List.countBy id |> List.sortByDescending snd |> List.truncate 14)
