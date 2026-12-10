module RPGGen.Engine.Tests.SchemaTests

open System.Text.Json.Nodes
open Expecto
open RPGGen.Core
open RPGGen.Engine

let ids: Schema.Ids =
    { Schema.Ids.Empty with
        Characters = [ "mira"; "bram" ]
        Items = [ "rope" ]
        Locations = [ "cliff-foot" ] }

let parse (json: string) =
    match JsonNode.Parse json with
    | null -> failwith "null schema"
    | node -> node

/// The node and every node inside it (nulls skipped), parents first.
// Tree recursion over the schema (depth = its nesting), not a tail call.
let rec private descendants (node: JsonNode) : JsonNode seq =
    seq {
        yield node

        match node with
        | :? JsonObject as jsonObject ->
            for property in jsonObject do
                match property.Value with
                | null -> ()
                | child -> yield! descendants child
        | :? JsonArray as array ->
            for element in array do
                match element with
                | null -> ()
                | child -> yield! descendants child
        | _ -> ()
    }

[<Tests>]
let tests =
    testList
        "schema"
        [ test "every sample opening is valid" {
              for KeyValue(key, opening) in Samples.openings do
                  match Setup.opening opening with
                  | Ok events -> Expect.isNonEmpty events key
                  | Error errors -> failtestf "%s: %A" key errors
          }

          test "ids become enums" {
              let schema = Schema.forType<PlannedAction> ids
              Expect.stringContains schema """"enum":["mira","bram"]""" schema
          }

          test "op cases needing an id kind with no ids are left out" {
              let cases = Schema.casesWithIds<Op> ids
              Expect.isFalse (cases |> List.contains "UpdateQuest") "no quests -> no UpdateQuest"
              Expect.isTrue (cases |> List.contains "StartQuest") "StartQuest needs no id"
              Expect.isTrue (cases |> List.contains "TransferItem") "there is an item"
              let schema = Schema.forType<Resolution> ids
              Expect.isFalse (schema.Contains "UpdateQuest") "absent from the schema"
          }

          test "each op offers only the targets it may take (#131)" {
              let opened =
                  match Setup.opening Samples.compass with
                  | Ok events -> Evolve.fold Evolve.empty events
                  | Error errors -> failwithf "%A" errors

              let context: Decide.Ctx =
                  { Rng = Rng.fixedRolls [ 4 ]
                    AttackedThisPage = Set.empty
                    MayStopFighting = Set.empty }

              let world, _, rejected =
                  Decide.applyOps
                      context
                      opened
                      [ CreateLocation
                            { Name = "Ledge Cave"
                              Description = "a dry cave"
                              Visual = "dark cave mouth"
                              ConnectTo = Some(Place "here")
                              WayThere = "up"
                              WayBack = "down"
                              PartyEntersNow = false }
                        CreateCharacter
                            { Name = "Old Tam"
                              Concept = "ferryman"
                              Visual = "old man"
                              Description = "a ferryman"
                              StatBlock = None
                              Attitude = Friendly
                              Place = Place "here"
                              Carrying = [] } ]

              Expect.isEmpty rejected "the world builds"
              let ids = Schema.Ids.ofWorld world
              Expect.equal ids.Npcs [ "old-tam" ] "MoveCharacter: NPCs only"
              Expect.equal ids.Elsewhere [ "ledge-cave" ] "MoveParty: places other than here"
              let schema = Schema.forType<Resolution> ids

              // A case's schema text: from its key to its closing "required".
              let case (name: string) =
                  let start = schema.IndexOf $"{{\"{name}\":"
                  let finish = schema.IndexOf($"\"required\":[\"{name}\"]", start)
                  schema.Substring(start, finish - start)

              Expect.stringContains (case "MoveCharacter") """"who":{"type":"string","enum":["old-tam"]}""" "who"
              Expect.stringContains (case "MoveParty") """"toward":{"type":"string","enum":["ledge-cave"]}""" "toward"
              let described = case "UpdateDescription"
              Expect.stringContains described """{"Character":""" "people"
              Expect.isFalse (described.Contains "Location") "no place"
              Expect.isFalse (described.Contains "Quest") "no quest"
              // SetTag still offers places: the repair hint for a place's description sends the model there.
              Expect.stringContains (case "SetTag") """{"Location":""" "SetTag keeps places"
          }

          test "fieldless cases are a string enum; record cases are unwrapped" {
              let schema = Schema.forType<Op> ids |> parse
              let text = schema.ToJsonString()
              Expect.stringContains text """"Nuisance","Deadly""" "Severity as a string enum"
              Expect.stringContains text """{"CreateItem":""" "case name as the only key"
          }

          test "every object is closed and fully required (strict JSON schema)" {
              let check (root: JsonNode) =
                  for node in descendants root do
                      match node with
                      | :? JsonObject as jsonObject when jsonObject.ContainsKey "properties" ->
                          Expect.isTrue (jsonObject.ContainsKey "additionalProperties") (jsonObject.ToJsonString())
                          let properties = (jsonObject["properties"] |> nonNull).AsObject() |> Seq.length
                          let required = (jsonObject["required"] |> nonNull).AsArray().Count
                          Expect.equal required properties (jsonObject.ToJsonString())
                      | _ -> ()

              check (Schema.forType<Resolution> ids |> parse)
              check (Schema.forType<Interpretation> ids |> parse)
          } ]
