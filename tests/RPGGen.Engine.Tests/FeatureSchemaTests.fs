/// The feature kind in the model schemas (#27, docs/design/class-features.md): offered only when the player's words
/// name a feature a member has; every other request is the text it was before features.
module RPGGen.Engine.Tests.FeatureSchemaTests

open System.Text.Json.Nodes
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private bramId = CharacterId "bram"
let private miraId = CharacterId "mira"
let private wolfId = CharacterId "wolf"

/// The compass opening (Mira the rogue, Bram the fighter) with a Hostile wolf.
let private world =
    let opened =
        match Setup.opening Samples.compass with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error errors -> failwithf "%A" errors

    let ctx: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let built, _, rejected =
        Decide.applyOps
            ctx
            opened
            [ CreateCharacter
                  { Name = "Wolf"
                    Pronouns = None
                    Concept = "Wolf"
                    Visual = "Wolf"
                    Description = "Wolf"
                    StatBlock = Some "wolf"
                    Attitude = Hostile
                    Place = Place "here"
                    Carrying = [] } ]

    if not rejected.IsEmpty then
        failwithf "rejected: %A" rejected

    built

let private fightWorld =
    let combatant id side initiative zone =
        { Id = id
          Side = side
          Initiative = initiative
          Zone = zone }

    Evolve.fold
        world
        [ FightBegan
              { Round = 2
                Order =
                  [ combatant miraId PartySide 18 None
                    combatant wolfId FoeSide 15 (Some Close)
                    combatant bramId PartySide 12 None ]
                Timers = []
                StartedOnPage = 1
                Fled = None
                Edges = None } ]

let private fight =
    fightWorld.Combat |> Option.defaultWith (fun () -> failtest "a fight is in progress")

let private slice (current: World) = Interpret.view current []
let private plain = "Bram shoves the wolf back toward the water."
let private windy = "Bram grits his teeth and draws on his second wind."

let private parse (schema: string) = JsonNode.Parse schema |> nonNull

[<Tests>]
let tests =
    testList
        "feature schemas (#27)"
        [ test "words that name no feature get the Interpreter's request as it was before features" {
              let schema, prompt = Interpret.interpretRequest world (slice world) plain

              Expect.equal schema (Schema.forType<Interpretation>(Schema.Ids.ofWorld world)) "the same schema text"
              Expect.equal prompt (Prompts.interpretUser (slice world).Slice plain) "the same prompt"
              Expect.isFalse (schema.Contains "UseFeature") "no feature kind"
          }

          test "words that name a member's feature add the feature kind, with only that feature" {
              let schema, _ = Interpret.interpretRequest world (slice world) windy
              Expect.isTrue (schema.Contains "\"UseFeature\"") "the kind is offered"

              Expect.isTrue
                  (schema.Contains """"feature":{"type":"string","enum":["second-wind"]}""")
                  "the enum is the one offered feature"

              let mira, _ = Interpret.interpretRequest world (slice world) "Mira draws on her second wind."
              Expect.isFalse (mira.Contains "UseFeature") "a rogue has no Second Wind: nothing is offered"
          }

          test "the orders request: unchanged without a feature, one order per member with one" {
              let ids = Schema.Ids.forFight PartySide fightWorld fight
              let _, schema, prompt = Interpret.ordersRequest fightWorld fight (slice fightWorld) plain

              Expect.equal
                  schema
                  (Schema.forType<Orders.RoundOrders> ids |> Schema.capTopList "Orders" ids.Members.Length)
                  "the same schema text"

              Expect.equal
                  prompt
                  (Prompts.ordersUser (slice fightWorld).Slice (Prompts.roundBlock fightWorld fight) plain)
                  "the same prompt"

              let offered, featured, _ = Interpret.ordersRequest fightWorld fight (slice fightWorld) windy
              Expect.equal offered.Features [ "second-wind" ] "offered"
              Expect.equal offered.Fighters [ "mira"; "wolf"; "bram" ] "anyone in the fight may be its target"

              let root = parse featured
              let orders = (nonNull root["properties"])["Orders"] |> nonNull
              Expect.equal ((nonNull orders["maxItems"]).GetValue<int>()) 2 "still one order per member"

              Expect.isTrue
                  (featured.Contains
                      """{"UseFeature":{"type":"object","properties":{"feature":{"type":"string","enum":["second-wind"]},"target":{"anyOf":[{"type":"string","enum":["mira","wolf","bram"]},{"type":"null"}]},"attack":{"anyOf":[{"type":"string","enum":["wolf"]},{"type":"null"}]},"weapon":""")
                  "the feature, whom it is used on, and the foe the member also strikes"
          }

          test "a feature order parses, and with a foe to strike it is the feature and then the attack" {
              let reply =
                  """{"Orders":[
                       {"Actor":"bram","Intent":"Bram draws on his second wind and cuts at the wolf","Kind":{"UseFeature":{"feature":"second-wind","target":null,"attack":"wolf","weapon":"longsword"}}}]}"""

              let orders = Expect.wantOk (Json.deserialize<Orders.RoundOrders> reply) "parses with Json.options"
              Expect.equal (Json.deserialize<Orders.RoundOrders>(Json.serialize orders)) (Ok orders) "round-trips"

              Expect.equal
                  (orders.Orders |> List.collect Orders.toActions |> List.map (fun action -> action.Actor, action.Kind))
                  [ bramId, UseFeature(FeatureId "second-wind", None)
                    bramId, Attack(wolfId, Some(ItemId "longsword")) ]
                  "two stored actions"
          }

          test "the feature note follows the player's words, only when a feature is offered" {
              let _, prompt = Interpret.interpretRequest world (slice world) windy

              Expect.equal
                  prompt
                  (Prompts.interpretUser (slice world).Slice windy
                   + "\n\nFEATURES: UseFeature is for a class feature the actor has, by its id. The code checks its uses and rolls it."
                   + " Its target is the creature it is used on, or null for the actor's own."
                   + " A member who uses a feature and also does something else gets two actions, the feature first."
                   + " Use it only when the player means the feature itself.\n"
                   + "- Bram: second-wind (regains some hit points; no action)")
                  "the Interpreter's note"

              let _, _, orders = Interpret.ordersRequest fightWorld fight (slice fightWorld) windy

              Expect.stringEnds
                  orders
                  ("\n\nFEATURES: UseFeature is for a class feature the actor has, by its id. The code checks its uses and rolls it."
                   + " Its target is the creature it is used on, or null for the actor's own."
                   + " A feature that takes no action leaves the member their action: in attack and weapon give the foe they also strike this round, or null."
                   + " Use it only when the player means the feature itself.\n"
                   + "- Bram: second-wind (regains some hit points; no action)")
                  "the orders call's note"

              Expect.equal (Prompts.featureNote false []) "" "nothing offered: no note"
          }

          test "every usable feature has its own words in the note" {
              let bram = world.Characters[bramId]
              let note = Prompts.featureNote true [ bram, Features.usable ]

              for entry in Features.usable do
                  Expect.isFalse (note.Contains $"{entry.Key} ({entry.Name};") $"{entry.Key} is described"
          }

          test "a heal that restores nothing is not told as strength regained" {
              let hp = world.Characters[bramId].Hp

              Expect.equal
                  (Slice.facts world world [ Healed(bramId, 0, hp) ])
                  [ "Bram is already unhurt, and nothing heals" ]
                  "no recovery at full HP"

              Expect.equal
                  (Slice.facts world world [ Healed(bramId, 3, hp) ])
                  [ "Bram recovers some strength" ]
                  "a real heal"
          }

          test "kept damage dice change no fact told of a blow that fells" {
              let bram = world.Characters[bramId]
              let blow = Harm.damage bram bram.Hp.Current Piercing "a wolf's bite"

              let kept =
                  DamageRolled(
                      OfHazard bramId,
                      [ { Sides = 6
                          Faces = [ 4 ]
                          Modifier = 0
                          From = None } ]
                  )

              let after = Evolve.fold world blow

              Expect.equal (Slice.facts world after (blow @ [ kept ])) (Slice.facts world after blow) "the same words"
          }

          test "the Resolver and Narrator are told of a Rage, a Bardic die and their ends" {
              let lasting effect = ClassFeatures.lasting world effect 10

              let events =
                  [ FeatureStarted(bramId, lasting Raging)
                    FeatureStarted(miraId, lasting (Inspired(6, bramId)))
                    FeatureEnded(miraId, Inspired(6, bramId), "spent on a failed roll")
                    FeatureEnded(bramId, Raging, "fell")
                    FeatureEnded(miraId, Dodging, "their next turn began") ]

              Expect.equal
                  (Slice.facts world world events)
                  [ "Bram is in a battle rage"
                    "Mira is inspired by Bram"
                    "Mira draws on the inspiration and it is spent"
                    "Bram's rage ends (fell)" ]
                  "plain facts; a Dodge's end is not news"
          }

          test "an Interpreter feature action parses and round-trips" {
              let reply =
                  """{"Actions":[{"Actor":"bram","Intent":"Bram draws on his second wind","Kind":{"UseFeature":{"feature":"second-wind","target":null}}}]}"""

              let interpretation = Expect.wantOk (Json.deserialize<Interpretation> reply) "parses"

              Expect.equal
                  (interpretation.Actions |> List.map _.Kind)
                  [ UseFeature(FeatureId "second-wind", None) ]
                  "the feature, on Bram himself"

              Expect.equal
                  (Json.deserialize<Interpretation>(Json.serialize interpretation))
                  (Ok interpretation)
                  "round-trips"
          } ]
