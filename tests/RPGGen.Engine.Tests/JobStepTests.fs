/// The words of a side job (#272): the schema has only what the job needs, and one refused job costs only itself. No model.
module RPGGen.Engine.Tests.JobStepTests

open System.Text.Json.Nodes
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

/// Whoever asks: anybody of the fixture.
let private asker = (Seq.head world.Characters.Values).Id

let private rollOf task twist =
    { (Jobs.rollAll (Rng.seeded 3UL) Jobs.rows [] [ asker ] [ task ]).Head with
        Twist = twist }

let private root (roll: JobRoll) =
    match JsonNode.Parse(Schema.jobWords roll) with
    | null -> failtest "no schema"
    | node -> node

let private fields (node: JsonNode) =
    match node["properties"], node["required"] with
    | (:? JsonObject as properties), (:? JsonArray as required) ->
        let names = [ for property in properties -> property.Key ]

        Expect.equal
            [ for field in required do
                  match field with
                  | null -> ()
                  | field -> field.GetValue<string>() ]
            names
            "every field is asked for"

        names
    | _ -> failtest "not an object"

let private at (path: string list) (node: JsonNode) =
    path
    |> List.fold
        (fun (node: JsonNode) name ->
            match node["properties"] with
            | null -> failtest $"no properties above {name}"
            | properties ->
                match properties[name] with
                | null -> failtest $"no {name}"
                | child -> child)
        node

let private words (node: JsonNode) =
    match node["enum"] with
    | :? JsonArray as values ->
        [ for value in values do
              match value with
              | null -> ()
              | value -> value.GetValue<string>() ]
    | _ -> []

let private job (roll: JobRoll) place : JobDraft.Job =
    { Kind = roll.Places.Head.Name
      PlaceName = place
      PlaceLook = "A white tower."
      PersonName = roll.Names.Head
      PersonLook = "The lamp keeper."
      PersonWants = "To leave the light."
      Object = None
      Beast = None
      Why = "Nobody has said."
      Hidden = Some "A bag is packed."
      Goal = "Go and ask."
      Title = "The Lamp" }

[<Tests>]
let tests =
    testList
        "The words of a side job (#272)"
        [ test "the schema has only the fields that the job needs" {
              for task in Jobs.tasks do
                  for twist in [ None; Some JobTwist.LeftOut ] do
                      let roll = rollOf task twist
                      let schema = root roll
                      let names = fields schema
                      Expect.equal (List.contains "Object" names) (Jobs.about task <> Jobs.OnlyThem) $"{task}: object"
                      Expect.equal (List.contains "Beast" names) (task = JobTask.Hunt) $"{task}: beast"
                      Expect.equal (List.contains "Hidden" names) (Jobs.hides roll) $"{task}: hidden"
                      Expect.isFalse ((schema.ToJsonString()).Contains "null") $"{task}: nothing may be left out"
                      Expect.equal (words (at [ "Kind" ] schema)) (roll.Places |> List.map _.Name) "its own places"
                      Expect.equal (words (at [ "PersonName" ] schema)) roll.Names "a name that was rolled"

                      if Jobs.about task = Jobs.APerson then
                          Expect.equal (words (at [ "Object"; "Name" ] schema)) roll.OtherNames "another name"
          }

          test "the request lists the names that the schema allows" {
              let roll = rollOf JobTask.MakePeace None
              let request = JobPrompts.user world [] roll

              for name in roll.Names @ roll.OtherNames do
                  Expect.stringContains request name "offered"
          }

          testTask "a job that is refused twice does not cost the next one" {
              let rolls = Jobs.rollAll (Rng.seeded 3UL) Jobs.rows [] [ asker ] [ JobTask.FindOut; JobTask.FindOut ]

              let write: JobStep.JobWriter =
                  fun roll _ _ -> Task.FromResult(Ok(job roll (if roll = rolls.Head then "" else "Gull Light")))

              let! made = JobStep.word write world [] rolls CancellationToken.None

              match made with
              | [ (_, Error(refused: string)); (_, Ok(kept: JobDraft.Job)) ] ->
                  Expect.stringContains refused "place name is empty" "why"
                  Expect.equal kept.PlaceName "Gull Light" "the second job"
              | other -> failtestf "%A" other
          } ]
