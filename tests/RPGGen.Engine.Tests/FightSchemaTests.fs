/// Combat-only model schemas (#98, docs/combat-rounds.md §5, §6): role ids, `Ids.forFight`, hidden cases, and the
/// exploration schemas pinned so they stay byte-identical.
module RPGGen.Engine.Tests.FightSchemaTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.Snapshot

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private scoutId = CharacterId "scout"

let private compassEvents = Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A")

let private compassWorld = Evolve.fold Evolve.empty compassEvents

let private npc name statBlock : Op =
    CreateCharacter
        { Name = name
          Pronouns = None
          Concept = name
          Visual = name
          Description = name
          StatBlock = Some statBlock
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }

/// The compass opening, a cave above, a wolf (Near) and a scout (Far) in a fight with Mira and Bram.
let fightEvents =
    let ctx: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let _, built, rejected =
        Decide.applyOps
            ctx
            compassWorld
            [ CreateLocation
                  { Name = "Ledge Cave"
                    Description = "a dry cave"
                    Visual = "dark cave mouth"
                    ConnectTo = Some(Place "here")
                    WayThere = "up the slick rock"
                    WayBack = "down to the beach"
                    PartyEntersNow = false }
              npc "Wolf" "wolf"
              npc "Scout" "scout" ]

    if not rejected.IsEmpty then
        failwithf "rejected: %A" rejected

    let combatant id side initiative zone =
        { Id = id
          Side = side
          Initiative = initiative
          Zone = zone }

    compassEvents
    @ built
    @ [ FightBegan
            { Round = 1
              Order =
                [ combatant miraId PartySide 18 None
                  combatant wolfId FoeSide 15 (Some Near)
                  combatant bramId PartySide 12 None
                  combatant scoutId FoeSide 9 (Some Far) ]
              Timers = []
              StartedOnPage = 1
              Fled = None
              Edges = None } ]

let fightWorld = Evolve.fold Evolve.empty fightEvents

let private combat (world: World) = world.Combat |> Option.defaultWith (fun () -> failtest "a fight is in progress")

let private down id (world: World) =
    { world with
        Characters = world.Characters.Change(id, Option.map (fun character -> { character with Life = Down })) }

[<Tests>]
let tests =
    testList
        "fight schemas"
        [ test "the exploration schemas are byte-identical to the pinned ones (dump of the compass opening)" {
              let ids = Schema.Ids.ofWorld compassWorld
              snapshot "compass-interpretation.schema.json" (Schema.forType<Interpretation> ids)
              snapshot "compass-resolution.schema.json" (Schema.forType<Resolution> ids)
          }

          test "model-hidden cases never reach a model schema, in a fight or out of one" {
              for ids in [ Schema.Ids.ofWorld fightWorld; Schema.Ids.forFight PartySide fightWorld (combat fightWorld) ] do
                  let schema = Schema.forType<Interpretation> ids

                  for name in [ "Dodge"; "Flee"; "Yield" ] do
                      Expect.isFalse (schema.Contains $"\"{name}\"") $"{name} is hidden"

              Expect.equal
                  (Schema.casesWithIds<ActionKind>(Schema.Ids.ofWorld fightWorld))
                  [ "Check"; "Contest"; "Attack"; "TakeRest"; "NoRoll"; "Impossible" ]
                  "the exploration cases only"
          }

          test "a call can hide a case of its own" {
              let ids = Schema.Ids.ofWorld fightWorld
              Expect.stringContains (Schema.forType<Resolution> ids) """{"Fall":""" "shown by default"
              let hidden = Schema.forTypeHiding<Resolution> [ typeof<Op>, "Fall" ] ids
              Expect.isFalse (hidden.Contains """{"Fall":""") "hidden for this call"

              Expect.isFalse
                  (Schema.casesHiding<Op> [ typeof<Op>, "Fall" ] ids |> List.contains "Fall")
                  "and from the case list"
          }

          test "forFight lists each role from the fight, in initiative order" {
              let world = fightWorld
              let party = Schema.Ids.forFight PartySide world (combat world)
              Expect.equal party.Members [ "mira"; "bram" ] "members"
              Expect.equal party.Targets [ "wolf"; "scout" ] "the party's targets are the foes"
              Expect.equal party.Exits [ "ledge-cave" ] "the visible exit"
              Expect.equal party.Characters (Schema.Ids.ofWorld world).Characters "the world's ids stay"
              let foes = Schema.Ids.forFight FoeSide world (combat world)
              Expect.equal foes.Targets [ "mira"; "bram" ] "the foes' targets are the party"
          }

          test "the downed give no orders and are no foe's target" {
              let world = fightWorld |> down bramId |> down wolfId
              let party = Schema.Ids.forFight PartySide world (combat world)
              Expect.equal party.Members [ "mira" ] "Bram is down"
              Expect.equal party.Targets [ "scout" ] "the wolf is down"

              Expect.equal
                  (Schema.Ids.forFight FoeSide world (combat world)).Targets
                  [ "mira" ]
                  "D2: not while Mira stands"
          }

          test "the round orders schema (snapshot)" {
              let ids = Schema.Ids.forFight PartySide fightWorld (combat fightWorld)
              snapshot "fight-round-orders.schema.json" (Schema.forType<Orders.RoundOrders> ids)
          }

          test "no exit drops Flee; nobody able to act has no schema" {
              let here = fightWorld.PartyLocation

              let walled =
                  { fightWorld with
                      Locations =
                          fightWorld.Locations.Change(here, Option.map (fun location -> { location with Exits = [] })) }

              let schema = Schema.forType<Orders.RoundOrders>(Schema.Ids.forFight PartySide walled (combat walled))
              Expect.isFalse (schema.Contains "\"Flee\"") "no exits, no Flee"
              Expect.stringContains schema "\"Dodge\"" "the rest stay"
              let beaten = fightWorld |> down miraId |> down bramId

              Expect.isNone
                  (Schema.tryForTypeHiding<Orders.RoundOrders> [] (Schema.Ids.forFight PartySide beaten (combat beaten)))
                  "no members"
          }

          test "a reply in the round orders shape parses and maps to stored actions" {
              let reply =
                  """{"Orders":[
                       {"Actor":"mira","Intent":"Mira stabs at the wolf","Kind":{"Attack":{"target":"wolf","weapon":null}}},
                       {"Actor":"bram","Intent":"Bram shoves the scout","Kind":{"Contest":{"check":{"SkillCheck":{"skill":"Athletics"}},"opponent":"scout","opposing":{"SkillCheck":{"skill":"Acrobatics"}}}}},
                       {"Actor":"mira","Intent":"Mira calls for terms","Kind":{"Talk":{"words":"Lay down your bow"}}},
                       {"Actor":"bram","Intent":"Bram makes for the cave","Kind":{"Flee":{"toward":"ledge-cave"}}},
                       {"Actor":"mira","Intent":"Mira ducks","Kind":{"Dodge":{"reason":"arrows"}}},
                       {"Actor":"bram","Intent":"Bram gives up","Kind":{"Yield":{"words":"Enough"}}}]}"""

              let orders = Expect.wantOk (Json.deserialize<Orders.RoundOrders> reply) "parses with Json.options"
              Expect.equal (Json.deserialize<Orders.RoundOrders>(Json.serialize orders)) (Ok orders) "round-trips"

              Expect.equal
                  (orders.Orders |> List.map Orders.toAction |> List.map (fun action -> action.Actor, action.Kind))
                  [ miraId, Attack(wolfId, None)
                    bramId, Contest(SkillCheck Athletics, scoutId, SkillCheck Acrobatics)
                    miraId, NoRoll "Lay down your bow"
                    bramId, Flee(LocationId "ledge-cave")
                    miraId, Dodge "arrows"
                    bramId, Yield "Enough" ]
                  "role ids back to world ids; a talk is an act with no roll"
          }


          test "leaving is beside each member's own act (#397)" {
              let reply =
                  """{"Orders":[{"Actor":"mira","Intent":"Mira stabs at the wolf","Kind":{"Attack":{"target":"wolf","weapon":null}}}],"Leave":"ledge-cave"}"""

              let orders = Expect.wantOk (Json.deserialize<Orders.RoundOrders> reply) "parses"

              Expect.equal
                  (Leaving.actions fightWorld "Mira stabs at the wolf, and we run." [ miraId; bramId ] [] orders
                   |> List.map (fun action -> action.Actor, action.Kind))
                  [ miraId, Attack(wolfId, None)
                    miraId, Flee(LocationId "ledge-cave")
                    bramId, Flee(LocationId "ledge-cave") ]
                  "Mira strikes, then all leave"

              Expect.equal
                  (Leaving.actions
                      fightWorld
                      "Mira stabs at the wolf, and we run."
                      [ miraId; bramId ]
                      []
                      { orders with Leave = None }
                   |> List.length)
                  1
                  "nobody leaves unasked"

              // "Bram holds them while Mira runs": the party does not leave, so she does not go alone.
              let runs: Orders.Order =
                  { Actor = MemberId "bram"
                    Intent = "Bram runs"
                    Kind = Orders.OrderKind.Flee(ExitId "ledge-cave") }

              let kinds orders =
                  Leaving.actions
                      fightWorld
                      "Mira stabs at the wolf, and we run."
                      [ miraId; bramId ]
                      []
                      { Orders = orders; Leave = None }
                  |> List.map _.Kind

              Expect.equal
                  (kinds (orders.Orders @ [ runs ]))
                  [ Attack(wolfId, None); Impossible "Mira stays, so the party does not leave" ]
                  "turned down"

              Expect.equal (kinds [ runs ]) [ Flee(LocationId "ledge-cave") ] "with nobody else acting, all go"
          }

          test "the round's orders are capped at one per member who can act (#99)" {
              let ids = Schema.Ids.forFight PartySide fightWorld (combat fightWorld)
              let capped = Schema.forType<Orders.RoundOrders> ids |> Schema.capTopList "Orders" ids.Members.Length
              let root = Text.Json.Nodes.JsonNode.Parse capped |> nonNull

              Expect.equal
                  (root["properties"]
                   |> nonNull
                   |> fun properties ->
                       properties["Orders"]
                       |> nonNull
                       |> fun orders -> orders["maxItems"] |> nonNull |> _.GetValue<int>())
                  ids.Members.Length
                  "capped"

              Expect.equal (Schema.capTopList "Nothing" 1 capped) capped "no such field: unchanged"
          }
          test "a round page's Resolver schema has no Beat, no Time and no turns: code writes them (#400)" {
              let schema = Schema.roundResolution fightWorld
              let root = Text.Json.Nodes.JsonNode.Parse schema |> nonNull
              let properties = root["properties"] |> nonNull

              for field in [ "Beat"; "Time"; "Turns" ] do
                  Expect.isNull properties[field] $"no {field}"

              for field in [ "Ops"; "Illustration"; "Summary" ] do
                  Expect.isNotNull properties[field] field
          } ]
