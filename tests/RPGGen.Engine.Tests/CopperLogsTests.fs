module RPGGen.Engine.Tests.CopperLogsTests

open System.Collections.Generic
open System.IO
open System.Text.Json.Nodes
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private parse (json: string) =
    match JsonNode.Parse json with
    | null -> failtest "no JSON"
    | node -> node

/// The reading, made again by walking the JSON instead of its text: every number under an old name, in gold.
let rec private expected (node: JsonNode | null) : JsonNode | null =
    match node with
    | :? JsonObject as record ->
        JsonObject(
            record
            |> Seq.map (fun field ->
                match field.Value, CopperLogs.names.TryFind field.Key with
                | :? JsonValue as value, Some name when value.GetValueKind() = System.Text.Json.JsonValueKind.Number ->
                    let copper = value.GetValue<decimal>()
                    KeyValuePair(name, JsonValue.Create(int64 (ceil (copper / 100m))) :> JsonNode | null)
                | value, _ -> KeyValuePair(field.Key, expected value))
        )
    | :? JsonArray as items -> JsonArray(items |> Seq.map expected |> Seq.toArray)
    | null -> null
    | value -> value.DeepClone()

/// A line of today as it was written before #329: the inverse of the reader, for a story whose amounts were whole gold.
let rec private aged (node: JsonNode | null) : JsonNode | null =
    let old = CopperLogs.names |> Map.toList |> List.map (fun (before, now) -> now, before) |> Map

    match node with
    | :? JsonObject as record ->
        JsonObject(
            record
            |> Seq.map (fun field ->
                match field.Value, old.TryFind field.Key with
                | :? JsonValue as value, Some name when value.GetValueKind() = System.Text.Json.JsonValueKind.Number ->
                    KeyValuePair(name, JsonValue.Create(value.GetValue<int64>() * 100L) :> JsonNode | null)
                | value, _ when field.Key = "Fare" -> KeyValuePair("Gold", aged value)
                | value, _ -> KeyValuePair(field.Key, aged value))
        )
    | :? JsonArray as items -> JsonArray(items |> Seq.map aged |> Seq.toArray)
    | null -> null
    | value -> value.DeepClone()

let private old value =
    match aged (parse (Json.serialize value)) with
    | null -> failtest "no JSON"
    | node -> node.ToJsonString Json.options

let private readsRightly (json: string) = JsonNode.DeepEquals(parse (CopperLogs.read json), expected (parse json))

let private evals = Path.Combine(RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__), "evals")

let private frozen =
    Path.Combine(RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__), "tests", "old-logs", "pre-combat", "pages.jsonl")

[<Tests>]
let tests =
    testList
        "copper logs (#329)"
        [ testPropertyWithConfig
              Arbs.config
              "any old page is read with its amounts in gold and nothing else changed"
              (fun (page: Page) -> readsRightly (Json.serialize page))

          testPropertyWithConfig
              Arbs.config
              "any old events are too, as a side file's line holds them"
              (fun (events: Event list) -> readsRightly (Json.serialize events))

          testPropertyWithConfig Arbs.config "a page saved before #329 loads as the page it is" (fun (page: Page) ->
              Json.deserialize<Page>(old page) = Ok page)

          test "a ride, a charge and a promise payment of an old log load with whole gold" {
              let events =
                  [ RideOffered
                        { Toward = LocationId "kiln-hill"
                          Fare = 3 }
                    GoldChanged(CharacterId "mira", -4)
                    PromisePaid(PromiseId "old-tam-1", 5) ]

              Expect.stringContains (old events) "\"Gold\":3" "a ride was whole gold under the purse's old name"
              Expect.stringContains (old events) "\"cp\":-400" "a charge was copper"
              Expect.equal (Json.deserialize<Event list>(old events)) (Ok events) "loaded"
          }

          testPropertyWithConfig
              Arbs.config
              "no new line holds an old name, so none is read as copper"
              (fun (page: Page) ->
                  let line = Json.serialize page
                  CopperLogs.read line = line)

          test "amounts round up, so nobody can spend less" {
              let amounts = [ 4580, 46; 420, 5; 100, 1; 1, 1; 0, 0; -1, 0; -99, 0; -100, -1; -420, -4 ]

              for copper, gold in amounts do
                  Expect.equal (CopperLogs.read $"{{\"cp\":{copper}}}") $"{{\"gold\":{gold}}}" $"{copper} cp"
          }

          testPropertyWithConfig Arbs.config "a purse is never below what it was" (fun (changes: int16 list) ->
              let read (copper: int) =
                  match (parse (CopperLogs.read $"{{\"cp\":{copper}}}"))["gold"] with
                  | null -> failtest "no gold"
                  | gold -> gold.GetValue<int>()

              let changes = changes |> List.map int
              100 * List.sumBy read changes >= List.sum changes)

          test "typed words that look like an amount are left as they are" {
              let words = "\"cp\":-420 and \\\"Gold\\\": 100, {\"valueCp\":5}"

              let page =
                  { Number = 1
                    Input = words
                    Actions = []
                    Rolls = []
                    Round = None
                    Defaulted = None
                    Requested = [ ChangeGold(CharacterId "mira", -420) ]
                    Rejected = []
                    Repaired = false
                    FirstOps = None
                    FirstRejected = None
                    Events = [ FactSet("cp", words) ]
                    Beat = words
                    Summary = ""
                    Narration = words
                    Shot = None
                    ImagePrompt = None
                    Image = None
                    Audio = None
                    Timings = Map.empty
                    Asides = None
                    Counter = None
                    ChapterTitle = None
                    Chronicle = None
                    Plotted = None
                    Arced = None
                    Cast = None
                    Setting = None
                    Interpreted = None }

              let read = parse (CopperLogs.read (Json.serialize page))
              Expect.equal (read["Input"] |> string) words "the player's words"
              Expect.equal (read["Narration"] |> string) words "the page's"
              Expect.isTrue (readsRightly (Json.serialize page)) "and the charge beside them is read"

              // The other way to escape a quote, as a hand-written set has it.
              let escaped = "{\"input\": \"I say \\\"cp\\\":-420\", \"cp\": -420}"
              Expect.equal (CopperLogs.read escaped) "{\"input\": \"I say \\\"cp\\\":-420\", \"gold\": -4}" "a set"
          }

          test "text read twice is changed once" {
              for line in File.ReadLines frozen do
                  let once = CopperLogs.read line
                  Expect.equal (CopperLogs.read once) once "no old name is left"
          }

          test "the frozen old log, saved stories and frozen sets are read" {
              let files =
                  frozen :: List.ofSeq (Directory.EnumerateFiles(evals, "pages.jsonl", SearchOption.AllDirectories))
                  @ [ Path.Combine(evals, "cast", "dev.jsonl"); Path.Combine(evals, "images", "dev.jsonl") ]

              for file in files do
                  for line in File.ReadLines file |> Seq.filter (fun line -> line.Trim() <> "") do
                      Expect.isTrue (readsRightly line) file

              let mira = File.ReadLines frozen |> Seq.head |> CopperLogs.read
              Expect.stringContains mira "\"Purse\":8," "8 gp in copper is 8 gold"
          } ]
