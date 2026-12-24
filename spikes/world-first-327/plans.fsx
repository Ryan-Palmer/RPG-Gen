// #327 offline (no model): every distinct story plan (`ArcDrafted`) in the saved eval runs, written as one JSON line each
// for sameness.fsx. Read as plain JSON, so runs that today's build cannot load are counted too. Sequel books and plans
// made from a brief are marked apart: they were asked for with other words.
// Usage: dotnet fsi spikes/world-first-327/plans.fsx <runs folder> <out.jsonl>
open System
open System.IO
open System.Text.Json
open System.Text.Json.Nodes

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let rec find (name: string) (node: JsonNode | null) : JsonNode list =
    match node with
    | null -> []
    | :? JsonObject as fields ->
        [ for pair in fields do
              if pair.Key = name && not (isNull pair.Value) then yield nonNull pair.Value
              yield! find name pair.Value ]
    | :? JsonArray as items -> items |> Seq.collect (find name) |> List.ofSeq
    | _ -> []

let text (name: string) (node: JsonNode) =
    match node[name] with
    | null -> ""
    | value -> value.ToString()

let lines (path: string) = seq { for line in File.ReadLines path do if line.Contains "\"ArcDrafted\"" then line }

let plans =
    [ for path in Directory.EnumerateFiles(runs, "pages.jsonl", SearchOption.AllDirectories) |> Seq.sort do
          for line in lines path do
              let node = nonNull (JsonNode.Parse line)

              for arc in find "ArcDrafted" node do
                  let bible = find "bible" node |> List.tryHead
                  let world = bible |> Option.map (text "Title") |> Option.defaultValue "?"
                  let seed = match node["Seed"] with null -> "" | value -> value.ToString()
                  let kind =
                      if line.Contains "\"SequelBegan\"" || line.Contains "\"SecretsCarried\"" then "sequel"
                      elif line.Contains "\"BriefGiven\"" then "brief"
                      else "plain"

                  let made = JsonObject()
                  made["Run"] <- JsonValue.Create(Path.GetRelativePath(runs, path).Split([| '\\'; '/' |])[0])
                  made["Scenario"] <- JsonValue.Create(text "Scenario" node)
                  made["Seed"] <- JsonValue.Create seed
                  made["World"] <- JsonValue.Create world
                  made["Kind"] <- JsonValue.Create kind
                  // What the plan was told: the world and the party, so that given names can be left out.
                  let given = find "bible" node @ find "PlaceNamed" node
                  let start = find "LocationCreated" node |> List.truncate 1
                  let party =
                      find "CharacterCreated" node
                      |> List.filter (fun character -> text "Kind" character = "PlayerCharacter")
                  made["Given"] <-
                      JsonValue.Create(String.Join(" ", given @ start @ party |> List.map (fun part -> part.ToJsonString())))
                  made["Arc"] <- arc.DeepClone()
                  // People made by the story on page 0, with their looks.
                  let people =
                      find "CharacterCreated" node
                      |> List.filter (fun character -> text "Kind" character <> "PlayerCharacter")
                      |> List.map (fun character -> character.DeepClone())
                  made["People"] <- JsonArray(people |> List.map (fun person -> person) |> List.toArray)
                  yield made ]

let distinct =
    plans
    |> List.distinctBy (fun plan ->
        let arc = nonNull plan["Arc"]
        text "Throughline" arc, text "Ending" arc, (nonNull arc["Cast"]).ToJsonString() |> fun cast -> cast.Length)

File.WriteAllLines(out, distinct |> List.map (fun plan -> plan.ToJsonString()))
printfn $"{plans.Length} plans, {distinct.Length} distinct"
for (world, kind), group in distinct |> List.countBy (fun plan -> text "World" plan, text "Kind" plan) |> List.sort do
    printfn $"{group,5}  {world} ({kind})"
