/// Sticky DCs (#135): the `against` field of a Check in the schemas and in stored pages, and the target question.
module RPGGen.Engine.Tests.StickyDcTests

open System.Text.Json.Nodes
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private ids = SchemaTests.ids

let private offering =
    { ids with
        Obstacles = [ "iron-chest"; "old-tam" ] }

/// The node at a path of property names.
let private at (path: string list) (node: JsonNode) =
    path
    |> List.fold
        (fun (current: JsonNode) name ->
            match current[name] with
            | null -> failtestf "no %s in the schema" name
            | child -> child)
        node

/// The body of the Check case under an Interpretation schema's root.
let private checkBody (root: JsonNode) =
    (root |> at [ "properties"; "Actions"; "items"; "properties"; "Kind"; "anyOf" ]).AsArray()
    |> Seq.choose (fun kind ->
        match kind with
        | null -> None
        | kind ->
            match (kind |> at [ "properties" ])["Check"] with
            | null -> None
            | body -> Some body)
    |> Seq.exactlyOne

let private fieldNames (body: JsonNode) = (body |> at [ "properties" ]).AsObject() |> Seq.map _.Key |> Seq.toList

/// A stored action as pages written before #135 hold it.
let private oldAction =
    """{"Actor":"mira","Intent":"Mira climbs","Kind":{"Check":{"reason":"slick","check":{"SkillCheck":{"skill":"Athletics"}},"difficulty":"Medium","advantage":"Normal"}}}"""

let private climbs against : PlannedAction =
    { Actor = CharacterId "mira"
      Intent = "Mira climbs"
      Kind = Check("slick", SkillCheck Athletics, Medium, Normal, against) }

/// The compass opening with an iron chest on the beach.
let private scene =
    let opened =
        match Setup.opening Samples.compass with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error errors -> failwithf "%A" errors

    let ctx: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          Healing = None
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let built, _, rejected =
        Decide.applyOps
            ctx
            opened
            [ CreateItem
                  { Name = "Iron Chest"
                    Description = "a rusted sea chest"
                    Category = ItemCategory.Gear
                    SrdKey = None
                    Worth = None
                    Destination = Destination "here"
                    Quantity = 1 } ]

    if not rejected.IsEmpty then
        failwithf "rejected: %A" rejected

    built

[<Tests>]
let tests =
    testList
        "sticky DCs (#135)"
        [ test "the Interpreter is never offered a target: its request names no against, even for a thing here" {
              let input = "Mira works her tools into the iron chest's lock."
              let slice = Interpret.view scene []
              let schema, _ = Interpret.interpretRequest scene slice input
              Expect.isFalse (schema.Contains "against") "no field"
              Expect.equal schema (Schema.forType<Interpretation>(Schema.Ids.ofWorld scene)) "the request before #135"
          }

          test "the target question's schema is everything here but the actor, then none, and nothing else" {
              let lock: PlannedAction =
                  { Actor = CharacterId "mira"
                    Intent = "Mira picks the iron chest's lock"
                    Kind = Check("fine work", SkillCheck SleightOfHand, Medium, Normal, None) }

              let offered = Obstacles.offered scene lock
              let ids = offered |> List.map (_.Id >> Id.obstacle)
              Expect.contains ids "iron-chest" "the chest"
              Expect.contains ids "bram" "people and creatures too"
              Expect.isFalse (ids |> List.contains "mira") "but not the actor"

              let schema =
                  Schema.forType<Shared.TargetReply>
                      { Schema.Ids.Empty with
                          Obstacles = ids @ [ Obstacles.noTarget ] }

              let target = (SchemaTests.parse schema) |> at [ "properties"; "Target"; "enum" ]

              Expect.equal
                  (target.AsArray() |> Seq.map string |> Seq.toList)
                  (ids @ [ Obstacles.noTarget ])
                  "the ids, then none"

              let prompt = Prompts.targetUser scene "Mira tries the chest." lock offered
              Expect.stringContains prompt "- iron-chest: Iron Chest: a rusted sea chest" "the chest, shown"
              Expect.stringContains prompt "SleightOfHand check: fine work" "the check"
              Expect.stringContains prompt "or none." "and none"
          }

          test "with nothing offered the Interpreter's schema has no against field" {
              let schema = Schema.forType<Interpretation> ids
              Expect.isFalse (schema.Contains "against") "no field"

              let fields = fieldNames (checkBody (SchemaTests.parse schema))
              Expect.equal fields [ "reason"; "check"; "difficulty"; "advantage" ] "the Check it was"
              Expect.contains (Schema.casesWithIds<ActionKind> ids) "Check" "and Check is still a case"
          }

          test "with things offered against is the last field of Check: one of them, or null" {
              let body = checkBody (SchemaTests.parse (Schema.forType<Interpretation> offering))
              let fields = fieldNames body
              Expect.equal fields [ "reason"; "check"; "difficulty"; "advantage"; "against" ] "last"

              Expect.equal
                  ((body |> at [ "properties"; "against" ]).ToJsonString())
                  """{"anyOf":[{"type":"string","enum":["iron-chest","old-tam"]},{"type":"null"}]}"""
                  "the offered ids, or null"

              Expect.equal
                  ((body |> at [ "required" ]).AsArray() |> Seq.map string |> Seq.toList)
                  fields
                  "required, like every field"
          }

          test "the field is the only difference: without it the schema is the one with nothing offered" {
              let root = SchemaTests.parse (Schema.forType<Interpretation> offering)

              let body = checkBody root
              (body |> at [ "properties" ]).AsObject().Remove "against" |> ignore
              let required = (body |> at [ "required" ]).AsArray()
              required.RemoveAt(required.Count - 1)
              Expect.equal (root.ToJsonString()) (Schema.forType<Interpretation> ids) "byte-identical"
          }

          test "no other schema takes the field: a fight's orders and the Resolver's answer are unchanged" {
              Expect.equal (Schema.forType<Resolution> offering) (Schema.forType<Resolution> ids) "Resolution"

              let fight =
                  { offering with
                      Members = [ "mira" ]
                      Targets = [ "wolf" ]
                      Exits = [ "cave" ] }

              Expect.isFalse ((Schema.forType<Orders.RoundOrders> fight).Contains "against") "round orders"
          }

          test "a stored Check with no against reads as None and is written as it was" {
              let read = Expect.wantOk (Json.deserialize<PlannedAction> oldAction) "an old page's action"
              Expect.equal read (climbs None) "against is None"
              Expect.equal (Json.serialize (climbs None)) oldAction "and None is not written"

              let explicitNull =
                  oldAction.Replace("\"advantage\":\"Normal\"", "\"advantage\":\"Normal\",\"against\":null")

              Expect.equal (Json.deserialize<PlannedAction> explicitNull) (Ok(climbs None)) "the model's null"
          }

          test "a Check with against round-trips, and so do the DC events" {
              let action = climbs (Some(ObstacleId "ledge-cave"))
              let json = Json.serialize action
              Expect.stringContains json "\"against\":\"ledge-cave\"" "a plain id"
              Expect.equal (Json.deserialize<PlannedAction> json) (Ok action) "round trip"

              let events =
                  [ DcSet
                        { Against = Way(LocationId "cliff-foot", LocationId "ledge-cave")
                          Check = SkillCheck Athletics
                          Difficulty = Hard }
                    DcsForgotten(Thing(ItemId "iron-chest")) ]

              Expect.equal (Json.deserialize<Event list>(Json.serialize events)) (Ok events) "events"
          } ]
