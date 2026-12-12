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

          test "an optional id with no ids is null only, and its case stays (#153)" {
              let noGear = { ids with Items = [] }

              Expect.isTrue
                  (Schema.casesWithIds<ActionKind> noGear |> List.contains "Attack")
                  "an unarmed attack with no items in the world"

              let schema = Schema.forType<PlannedAction> noGear
              Expect.stringContains schema """"weapon":{"type":"null"}""" "the weapon can only be null"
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
          }

          test "the attack question offers its own lists, with NOBODY, IMPROVISED and UNARMED last (#180)" {
              let schema =
                  Schema.forType<Pipeline.AttackReply>
                      { Schema.Ids.Empty with
                          AttackTargets = [ "bram"; "wolf" ]
                          Wielded = [ "mira-shortsword" ] }

              Expect.stringContains schema """"Target":{"type":"string","enum":["bram","wolf","NOBODY"]}""" schema

              Expect.stringContains
                  schema
                  """"Weapon":{"type":"string","enum":["mira-shortsword","IMPROVISED","UNARMED"]}"""
                  schema
          }

          test "with nobody else here and no weapons, the attack question still has an answer for each (#180)" {
              let schema = Schema.forType<Pipeline.AttackReply> Schema.Ids.Empty
              Expect.stringContains schema """"enum":["NOBODY"]""" schema
              Expect.stringContains schema """"enum":["IMPROVISED","UNARMED"]""" schema
          } ]
