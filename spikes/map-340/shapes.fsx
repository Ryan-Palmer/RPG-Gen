// #340 offline (no model): the shape of every saved story's places, for the layout trial. Reads the events of each
// pages.jsonl in the order they were stored. Writes numbers only: how long each name is, and which places a way joins.
// No name, id or other text of a story is written, so the result can be shown.
// Usage: dotnet fsi spikes/map-340/shapes.fsx <out.json> <folder> [<folder> ...]
open System.IO
open System.Text.Json
open System.Text.Json.Nodes

/// What a story's log says about places: one made (its id, how long its name is, where its ways lead), or a way added.
type Told =
    | Made of id: string * name: int * ways: string list
    | Joined of from: string * toward: string

let text (name: string) (node: JsonNode) =
    match node[name] with
    | null -> ""
    | value -> value.ToString()

let rec told (node: JsonNode | null) : Told list =
    match node with
    | :? JsonArray as items -> items |> Seq.collect told |> List.ofSeq
    | :? JsonObject as fields ->
        [ for field in fields do
              match field.Key, field.Value with
              | "LocationCreated", (:? JsonObject as place) ->
                  let ways =
                      match place["Exits"] with
                      | :? JsonArray as exits -> exits |> Seq.choose Option.ofObj |> Seq.map (text "To") |> List.ofSeq
                      | _ -> []

                  Made(text "Id" place, (text "Name" place).Length, ways)
              | "ExitAdded", (:? JsonObject as added) ->
                  match added["exit"] with
                  | null -> ()
                  | exit -> Joined(text "from" added, text "To" exit)
              | _, value -> yield! told value ]
    | _ -> []

/// A story as batches, one for each page that made a place or a way: name lengths, and ways as pairs of place numbers.
let shape (path: string) =
    let pages =
        File.ReadLines path
        |> Seq.filter (fun line -> line.Contains "LocationCreated" || line.Contains "ExitAdded")
        |> Seq.map (JsonNode.Parse >> told)
        |> Seq.filter (List.isEmpty >> not)
        |> List.ofSeq

    let made =
        pages |> List.concat |> List.choose (function Made(id, name, _) -> Some(id, name) | Joined _ -> None) |> List.distinctBy fst

    let number = made |> List.mapi (fun index (id, _) -> id, index) |> Map.ofList

    pages
    |> List.mapFold
        (fun (seen: Set<int>, joined: Set<int * int>) page ->
            let places =
                page
                |> List.choose (function Made(id, name, _) when not (seen.Contains number[id]) -> Some(number[id], name) | _ -> None)
                |> List.distinctBy fst

            let ways =
                page
                |> List.collect (function
                    | Made(id, _, ways) -> ways |> List.map (fun way -> id, way)
                    | Joined(from, toward) -> [ (from, toward) ])
                |> List.choose (fun (from, toward) ->
                    Option.map2 (fun first second -> min first second, max first second) (number.TryFind from) (number.TryFind toward))
                |> List.filter (fun way -> fst way <> snd way && not (joined.Contains way))
                |> List.distinct

            {| Places = places |> List.map (fun (index, name) -> [ index; name ]); Ways = ways |> List.map (fun (a, b) -> [ a; b ]) |},
            (Set.union seen (places |> List.map fst |> Set.ofList), Set.union joined (Set.ofList ways)))
        (Set.empty, Set.empty)
    |> fst

let out, folders = fsi.CommandLineArgs[1], List.ofArray fsi.CommandLineArgs[2..]

let shapes =
    [ for folder in folders do
          for path in Directory.EnumerateFiles(folder, "pages.jsonl", SearchOption.AllDirectories) |> Seq.sort do
              match shape path with
              | [] -> ()
              | batches -> batches ]

File.WriteAllText(out, JsonSerializer.Serialize shapes)

let at (share: float) (values: int list) =
    let sorted = List.sort values
    sorted[min (sorted.Length - 1) (int (share * float sorted.Length))]

let spread name values = printfn $"{name}: p10 {at 0.1 values}, p50 {at 0.5 values}, p90 {at 0.9 values}, p99 {at 0.99 values}, most {List.max values}"
let places = shapes |> List.map (List.sumBy _.Places.Length)
printfn $"{shapes.Length} stories, {shapes |> List.distinct |> List.length} shapes"
spread "places" places
spread "pages that make some" (shapes |> List.map _.Length)
spread "most made on one page" (shapes |> List.map (List.map _.Places.Length >> List.max))
spread "ways" (shapes |> List.map (List.sumBy _.Ways.Length))
spread "letters in a name" (shapes |> List.collect (List.collect (_.Places >> List.map (fun place -> place[1]))))

spread
    "ways at the busiest place"
    (shapes |> List.map (fun story ->
        match story |> List.collect _.Ways |> List.concat with
        | [] -> 0
        | ends -> ends |> List.countBy id |> List.map snd |> List.max))

spread
    "places with no way"
    (shapes |> List.map (fun story ->
        let joined = story |> List.collect (_.Ways >> List.concat) |> Set.ofList
        story |> List.collect _.Places |> List.filter (fun place -> not (joined.Contains place[0])) |> List.length))
