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

          test "a new character's stat block is an enum from the SRD, with none; a new item's SRD key stays free (#184)" {
              let resolution = Schema.forType<Resolution> ids |> parse

              // The op case's body: the object under the case name (`{"CreateItem": {...}}`).
              let caseBody (name: string) : JsonNode =
                  descendants resolution
                  |> Seq.pick (fun node ->
                      match node with
                      | :? JsonObject as jsonObject when jsonObject.ContainsKey "properties" ->
                          let properties = (nonNull jsonObject["properties"]).AsObject()
                          if properties.ContainsKey name then Option.ofObj properties[name] else None
                      | _ -> None)

              let field (case: string) (name: string) : JsonNode =
                  let body = caseBody case
                  nonNull (nonNull body["properties"]).[name]

              let enumValues (node: JsonNode) =
                  (nonNull node["enum"]).AsArray()
                  |> Seq.map (fun value -> (nonNull value).GetValue<string>())
                  |> Seq.toList

              let statBlock = field "CreateCharacter" "StatBlock"
              let srdKey = field "CreateItem" "SrdKey"
              Expect.equal ((nonNull statBlock["type"]).GetValue<string>()) "string" "a plain string enum"
              Expect.equal (enumValues statBlock) (Srd.statBlockKeys @ [ "none" ]) "every stat block, then none"
              Expect.isFalse (statBlock.ToJsonString().Contains "null") "no null for the stat block"
              // Ryan, 12 Dec: StatBlock list only (an SrdKey enum moved gear onto "none" and lost #133's pricing).
              Expect.isFalse (srdKey.ToJsonString().Contains "\"enum\"") "the item key is not an enum"
          }

          test "whoever is made has pronouns: one of four, required, never null (#311)" {
              for what, schema in
                  [ "the Resolver's new people", Schema.forType<Resolution> Schema.Ids.Empty
                    "the arc's cast", Schema.arcSpine ] do
                  Expect.stringContains
                      schema
                      "\"Pronouns\":{\"type\":\"string\",\"enum\":[\"She\",\"He\",\"They\",\"It\"]}"
                      what

                  Expect.isMatch schema "\"required\":\\[[^]]*\"Pronouns\"" what
          }

          test "a person's look: closed choices, three short fields, and none for an action (#258)" {
              let answer =
                  """{"Who":"Child","People":"Human","Kind":"none","Age":"Young","Build":"Slight","Hair":"fair hair","Clothes":"a wool tunic","Mark":"NoMark"}"""

              let draft = Expect.wantOk (Json.deserialize<PersonLook.Draft> answer) "read"

              Expect.equal
                  (PersonLook.text (Some Pronouns.He) draft)
                  (Ok "A boy, slight, fair hair, a wool tunic.")
                  "the stored line"

              let schema = Schema.personLook
              Expect.stringContains schema """"Who":{"type":"string","enum":["Adult","Child","Band""" "a closed choice"

              Expect.stringContains
                  schema
                  """"required":["Who","People","Kind","Age","Build","Hair","Clothes","Mark"]"""
                  "these fields and no other"
          }

          test "every stat-block key the Resolver prompt names is in the enum (#184)" {
              let named =
                  System.Text.RegularExpressions.Regex
                      .Match(Prompts.resolver, @"StatBlock: an SRD key such as ([^)]*)\)")
                      .Groups[1].Value.Replace("\r\n", " ")
                      .Replace("\n", " ")
                      .Split(',')
                  |> Array.map _.Trim()
                  |> Array.map (fun word -> word.Replace("or ", ""))
                  |> Array.filter ((<>) "")
                  |> Array.toList

              Expect.isGreaterThan named.Length 10 "the list was found"

              for key in named do
                  Expect.contains (Srd.statBlockKeys @ [ Srd.noKey ]) key key

              Expect.isFalse (Prompts.resolver.Contains "SrdKey none") "the item line is v2's"
          }

          test "the attack question offers its own lists, with NOBODY, IMPROVISED and UNARMED last (#180)" {
              let schema =
                  Schema.forType<Shared.AttackReply>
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
              let schema = Schema.forType<Shared.AttackReply> Schema.Ids.Empty
              Expect.stringContains schema """"enum":["NOBODY"]""" schema
              Expect.stringContains schema """"enum":["IMPROVISED","UNARMED"]""" schema
          } ]
