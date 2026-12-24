/// The cast kind in the model schemas (#119): the spell enum, who may be targeted in a fight, the spell note, and a
/// party with no caster left byte-identical (the compass snapshots in FightSchemaTests).
module RPGGen.Engine.Tests.CastSchemaTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.Snapshot

let private opened (spec: Setup.OpeningSpec) =
    match Setup.opening spec with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "%A" errors

/// The drowned bell's party: Ysolde the cleric and Fenn the wizard.
let private bell = opened Samples.drownedBell

let private compass = opened Samples.compass

let private ysolde = CharacterId "ysolde"
let private fenn = CharacterId "fenn"
let private banditId = CharacterId "bandit"

/// The bell party in a fight with a bandit (Near).
let private bellFight =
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
            bell
            [ CreateCharacter
                  { Name = "Bandit"
                    Pronouns = None
                    Concept = "bandit"
                    Visual = "bandit"
                    Description = "bandit"
                    StatBlock = Some "bandit"
                    Attitude = Hostile
                    Place = Place "here"
                    Carrying = [] } ]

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
                  [ combatant fenn PartySide 16 None
                    combatant banditId FoeSide 12 (Some Near)
                    combatant ysolde PartySide 8 None ]
                Timers = []
                StartedOnPage = 1
                Fled = None
                Edges = None } ]

let private combat (world: World) = world.Combat |> Option.defaultWith (fun () -> failtest "a fight is in progress")

let private known (world: World) id = world.Characters[id].Spells |> Option.defaultValue Set.empty |> Set.toList

[<Tests>]
let tests =
    testList
        "the cast kind in the schemas (#119)"
        [ test "a party with no caster has no cast kind and no spell note" {
              let ids = Schema.Ids.ofWorld compass
              Expect.isEmpty ids.Spells "no spells"
              Expect.isFalse (Schema.casesWithIds<ActionKind> ids |> List.contains "Cast") "no Cast"
              Expect.equal (Prompts.spellNote compass compass.Party) "" "no note"
          }

          test "the spell enum is the offered casters' known spells, each once, sorted" {
              let ids = (Schema.Ids.ofWorld bell).offering bell bell.Party

              Expect.equal ids.Spells (known bell ysolde @ known bell fenn |> List.distinct |> List.sort) "union"
              Expect.isNonEmpty (known bell ysolde) "Ysolde knows spells"
              Expect.isNonEmpty (known bell fenn) "Fenn knows spells"
              Expect.isEmpty (Schema.Ids.ofWorld bell).Spells "none unless offered"

              Expect.equal
                  (Schema.casesWithIds<ActionKind> ids)
                  [ "Check"; "Contest"; "Attack"; "Cast"; "TakeRest"; "NoRoll"; "Impossible" ]
                  "Cast after Attack"
          }

          test "the caster party's Interpreter schema (snapshot)" {
              snapshot
                  "bell-interpretation.schema.json"
                  (Schema.forType<Interpretation>((Schema.Ids.ofWorld bell).offering bell bell.Party))
          }

          test "in a fight, spells are those of the members who can act; anyone here may be a target" {
              let fenceless =
                  { bellFight with
                      Characters = bellFight.Characters.Change(fenn, Option.map (fun fenn -> { fenn with Life = Down })) }

              let ids, _, prompt =
                  Interpret.ordersRequest
                      fenceless
                      (combat fenceless)
                      { Interpret.view fenceless [] with
                          Slice = "" }
                      "Ysolde casts a spell on Fenn."

              Expect.equal ids.Spells (known bell ysolde |> List.sort) "Fenn is down"
              Expect.equal ids.Fighters [ "fenn"; "bandit"; "ysolde" ] "the downed may be healed"
              Expect.isFalse (prompt.Contains "- Fenn:") "no note for Fenn"
          }

          test "the caster party's round orders schema (snapshot)" {
              let ids =
                  (Schema.Ids.forFight PartySide bellFight (combat bellFight)).offering bellFight bellFight.Party

              snapshot "bell-round-orders.schema.json" (Schema.forType<Orders.RoundOrders> ids)
          }

          test "words that ask for no magic get the request as before casts" {
              let input = "Ysolde bows to the harbourmaster and asks about the missing bell."

              let schema, prompt =
                  Interpret.interpretRequest
                      bell
                      { Interpret.view bell [] with
                          Slice = "SLICE" }
                      input

              Expect.equal schema (Schema.forType<Interpretation>(Schema.Ids.ofWorld bell)) "no Cast"
              Expect.isFalse (schema.Contains "\"Cast\"") "no Cast case"
              Expect.equal prompt (Prompts.interpretUser "SLICE" input) "no spell note"

              let ids, orders, ordersPrompt =
                  Interpret.ordersRequest
                      bellFight
                      (combat bellFight)
                      { Interpret.view bellFight [] with
                          Slice = "SLICE" }
                      input

              Expect.isEmpty ids.Spells "no spells in a fight"
              Expect.isFalse (orders.Contains "\"Cast\"") "no Cast order"
              Expect.isFalse (ordersPrompt.Contains "SPELLS:") "no spell note in a fight"
          }

          test "words that ask for a caster's spell offer that caster's spells only" {
              let schema, prompt =
                  Interpret.interpretRequest
                      bell
                      { Interpret.view bell [] with
                          Slice = "SLICE" }
                      "Fenn flicks a firebolt at the bandit."

              Expect.stringContains schema "\"Cast\"" "Cast offered"
              Expect.stringContains prompt "- Fenn:" "Fenn's note"
              Expect.isFalse (prompt.Contains "- Ysolde:") "not Ysolde's"

              let onlyYsolde =
                  known bell ysolde |> List.filter (fun spell -> not (List.contains spell (known bell fenn)))

              for spell in onlyYsolde do
                  Expect.isFalse (schema.Contains $"\"{spell}\"") $"{spell} is Ysolde's alone"
          }

          test "the spell note lists each caster's own spells" {
              let note = Prompts.spellNote bell bell.Party
              Expect.stringStarts note "\n\nSPELLS: Cast is for a spell the actor knows" "the rule"

              Expect.stringContains
                  note
                  "A cast's intent says \"casts\" and the spell's name."
                  "the cast is named (#441)"

              Expect.stringContains note "they get no act of their own from it.\n- " "its targets get no act (#441)"

              Expect.stringContains note $"""- Ysolde: {System.String.Join(", ", known bell ysolde)}""" "Ysolde's"

              Expect.stringContains note $"""- Fenn: {System.String.Join(", ", known bell fenn)}""" "Fenn's"
          }

          test "a cast order becomes a cast action on world ids" {
              let order: Orders.Order =
                  { Actor = MemberId "ysolde"
                    Intent = "Ysolde heals Fenn"
                    Kind = Orders.OrderKind.Cast(SpellId "healing-word", [ FighterId "fenn" ]) }

              Expect.equal (Orders.toAction order).Kind (Cast(SpellId "healing-word", [ fenn ])) ""
          }

          test "a model-shaped cast reads back through Json" {
              let interpretation =
                  Json.deserialize<Interpretation>
                      """{"Actions":[{"Actor":"fenn","Intent":"Fenn casts fire bolt","Kind":{"Cast":{"spell":"fire-bolt","targets":["bandit"]}}}]}"""

              Expect.equal
                  (interpretation |> Result.map (fun answer -> answer.Actions |> List.map _.Kind))
                  (Ok [ Cast(SpellId "fire-bolt", [ banditId ]) ])
                  "exploration"

              let orders =
                  Json.deserialize<Orders.RoundOrders>
                      """{"Orders":[{"Actor":"ysolde","Intent":"Ysolde heals Fenn","Kind":{"Cast":{"spell":"healing-word","targets":["fenn"]}}}]}"""

              Expect.equal
                  (orders |> Result.map (fun answer -> answer.Orders |> List.map _.Kind))
                  (Ok [ Orders.OrderKind.Cast(SpellId "healing-word", [ FighterId "fenn" ]) ])
                  "a round's orders"
          } ]
