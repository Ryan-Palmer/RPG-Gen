module RPGGen.Engine.Tests.SchemaTests

open System.Text.Json.Nodes
open Expecto
open RPGGen.Core
open RPGGen.Engine

let ids: Schema.Ids =
    { Characters = [ "mira"; "bram" ]
      Items = [ "rope" ]
      Locations = [ "cliff-foot" ]
      Quests = [] }

let parse (s: string) =
    match JsonNode.Parse s with
    | null -> failwith "null schema"
    | n -> n

[<Tests>]
let tests =
    testList
        "schema"
        [ test "every sample opening is valid" {
              for KeyValue(key, o) in Samples.openings do
                  match Setup.opening o with
                  | Ok events -> Expect.isNonEmpty events key
                  | Error e -> failtestf "%s: %A" key e
          }

          test "ids become enums" {
              let s = Schema.forType<PlannedAction> ids
              Expect.stringContains s """"enum":["mira","bram"]""" s
          }

          test "op cases needing an id kind with no ids are left out" {
              let cases = Schema.casesWithIds<Op> ids
              Expect.isFalse (cases |> List.contains "UpdateQuest") "no quests -> no UpdateQuest"
              Expect.isTrue (cases |> List.contains "StartQuest") "StartQuest needs no id"
              Expect.isTrue (cases |> List.contains "TransferItem") "there is an item"
              let s = Schema.forType<Resolution> ids
              Expect.isFalse (s.Contains "UpdateQuest") "absent from the schema"
          }

          test "fieldless cases are a string enum; record cases are unwrapped" {
              let s = Schema.forType<Op> ids |> parse
              let text = s.ToJsonString()
              Expect.stringContains text """"Nuisance","Deadly""" "Severity as a string enum"
              Expect.stringContains text """{"CreateItem":""" "case name as the only key"
          }

          test "every object is closed and fully required (strict JSON schema)" {
              let rec check (n: JsonNode) =
                  match n with
                  | :? JsonObject as o ->
                      if o.ContainsKey "properties" then
                          Expect.isTrue (o.ContainsKey "additionalProperties") (o.ToJsonString())
                          let props = (o["properties"] |> nonNull).AsObject() |> Seq.length
                          let req = (o["required"] |> nonNull).AsArray().Count
                          Expect.equal req props (o.ToJsonString())

                      for kv in o do
                          match kv.Value with
                          | null -> ()
                          | v -> check v
                  | :? JsonArray as a ->
                      for v in a do
                          match v with
                          | null -> ()
                          | v -> check v
                  | _ -> ()

              check (Schema.forType<Resolution> ids |> parse)
              check (Schema.forType<Interpretation> ids |> parse)
          } ]
