/// Combat-only model schemas (#98, docs/combat-rounds.md §5, §6): role ids, `Ids.forFight`, hidden cases, and the
/// exploration schemas pinned so they stay byte-identical.
module RPGGen.Engine.Tests.FightSchemaTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private scoutId = CharacterId "scout"

let private compassWorld =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "%A" errors

let private npc name statBlock : Op =
    CreateCharacter
        { Name = name
          Concept = name
          Visual = name
          Description = name
          StatBlock = Some statBlock
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }

/// The compass opening, a cave above, a wolf (Near) and a scout (Far) in a fight with Mira and Bram.
let private fightWorld =
    let ctx: Decide.Ctx =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          MayStopFighting = Set.empty }

    let built, _, rejected =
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

    Evolve.fold
        built
        [ FightBegan
              { Round = 1
                Order =
                  [ combatant miraId PartySide 18 None
                    combatant wolfId FoeSide 15 (Some Near)
                    combatant bramId PartySide 12 None
                    combatant scoutId FoeSide 9 (Some Far) ]
                Timers = []
                DeathSaves = Map.empty
                StartedOnPage = 1 } ]

let private combat (world: World) = world.Combat |> Option.defaultWith (fun () -> failtest "a fight is in progress")

let private down id (world: World) =
    { world with
        Characters = world.Characters.Change(id, Option.map (fun character -> { character with Life = Down })) }

let private snapshotFolder = Path.Combine(AppContext.BaseDirectory, "snapshots")

/// The text must equal the committed snapshot. On a difference the new text is written beside the test run, so a
/// deliberate change can be inspected and copied over.
let private snapshot (name: string) (actual: string) =
    let path = Path.Combine(snapshotFolder, name)

    if not (File.Exists path) || File.ReadAllText path <> actual then
        let received = Path.Combine(Path.GetTempPath(), "rpggen-snapshot-" + name)
        File.WriteAllText(received, actual)
        failtestf "%s differs from its snapshot; the new text is in %s" name received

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
              Expect.equal party.Foes [ "wolf"; "scout" ] "foes"
              Expect.equal party.Targets [ "wolf"; "scout" ] "the party's targets are the foes"
              Expect.equal party.Exits [ "ledge-cave" ] "the visible exit"
              Expect.equal party.Attacks [ "Bite"; "Shortsword"; "Longbow" ] "every foe's lines, once each"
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

          test "the foe orders schema (snapshot)" {
              let ids = Schema.Ids.forFight FoeSide fightWorld (combat fightWorld)
              snapshot "fight-foe-orders.schema.json" (Schema.forType<Orders.FoeOrders> ids)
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
                  (Schema.tryForType<Orders.RoundOrders>(Schema.Ids.forFight PartySide beaten (combat beaten)))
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
          test "the round notes name who is down all round and who fell (#115)" {
              let fight = combat fightWorld
              let before = fightWorld |> down miraId
              let after = before |> down bramId
              let note = Prompts.downNote before after fight
              Expect.stringContains note "DOWN ALL ROUND: Mira." "down before and after"
              Expect.stringContains note "FELL THIS ROUND: Bram." "fell in the round"
              Expect.equal (Prompts.downNote fightWorld fightWorld fight) "" "nobody down: no note"
              let wolfDown = fightWorld |> down wolfId
              Expect.equal (Prompts.downNote wolfDown wolfDown fight) "" "a slain foe is not named"
              Expect.stringEnds (Prompts.roundNote 2 note) note "the narrator's note carries it"
              Expect.stringEnds (Prompts.combatNote 2 note) note "so does the Resolver's"
          }

          test "a reply in the foe orders shape parses" {
              let reply =
                  """{"Orders":[{"Foe":"wolf","Intent":"The wolf lunges at Mira","Kind":{"Strike":{"target":"mira","attack":"Bite"}}},
                       {"Foe":"scout","Intent":"The scout backs away","Kind":{"Flee":{"reason":"outmatched"}}}]}"""

              let orders = Expect.wantOk (Json.deserialize<Orders.FoeOrders> reply) "parses"

              Expect.equal
                  (orders.Orders |> List.map _.Kind)
                  [ Orders.FoeKind.Strike(TargetId "mira", AttackName "Bite"); Orders.FoeKind.Flee "outmatched" ]
                  "kinds"
          } ]
