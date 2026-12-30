/// The second mechanics sheet (#582), frozen and blind: every line can be right, and every name in its facts is of its
/// scene. A failure tells the ids alone, so that nobody who mends the game reads a line here. No model.
module RPGGen.Eval.Tests.MechanicsSheet2Tests

open System
open System.IO
open System.Text.Json
open Expecto
open RPGGen.Core
open RPGGen.Eval
open RPGGen.Eval.MechanicsFacts

let private lines =
    lazy
        (match MechanicsSheet.load (MechanicsSheet.sheet2File Context.repoRoot) with
         | Ok lines -> lines
         | Error _ -> failwith "the second sheet does not read")

let private ids (found: MechanicsSheet.Line list) = String.Join(" ", found |> List.map _.Id)

/// Lines whose right page the maker of pages cannot write, though play can: it neither sells a gem nor begins a fight.
let private beyondTheMaker = set [ "b-gold-08"; "b-rob-07" ]

/// Things that a line asks for and its scene does not have, on purpose.
let private absentThings = set [ "plate" ]

/// The names in a fact that the scene or the rules do not know: a slip there makes a fact that always or never holds.
let rec unknown (world: World) (fact: Fact) : string list =
    let person name =
        [ if not (List.contains name [ "any"; "party" ] || world.Characters.ContainsKey(CharacterId name)) then
              name ]

    let isThing (thing: string) =
        absentThings.Contains thing
        || world.Items
           |> Map.exists (fun id item -> Id.item id = thing || (Slug.ofName item.Name).Contains thing)
        || world.Shops.Values
           |> Seq.exists (fun shop -> shop.Stock.Keys |> Seq.exists (fun name -> (Slug.ofName name).Contains thing))

    let thing name =
        [ if not (isThing name) then
              name ]

    let holder name =
        if List.contains name [ "ground"; "nobody"; "any"; "party" ] || world.Items.ContainsKey(ItemId name) then
            []
        else
            person name

    let spell key =
        [ if Spells.spells |> List.forall (fun spell -> spell.Key <> key) then
              key ]

    match fact with
    | ThingWith(name, holders) -> thing name @ List.collect holder holders
    | Count(name, who, _) -> thing name @ person who
    | Tagged(item, _, _) ->
        [ if not (world.Items.ContainsKey(ItemId item)) then
              item ]
    | HitPoints(who, _) -> List.collect person who
    | Uses(who, pool, _) ->
        [ if
              world.Characters.TryFind(CharacterId who)
              |> Option.forall (fun hero -> not (hero.Resources.ContainsKey pool))
          then
              $"{who} {pool}" ]
    | HasCondition(who, name, _) ->
        person who
        @ [ if not (List.contains name [ "Prone"; "Unconscious" ]) then
                name ]
    | QuestIs(quest, _) ->
        [ if not (world.Quests.ContainsKey(QuestId quest)) then
              quest ]
    | At place ->
        [ if place <> "same" && not (world.Locations.ContainsKey(LocationId place)) then
              place ]
    | Attack(who, targets, weapon) ->
        person who
        @ List.collect person targets
        @ (weapon |> Option.toList |> List.filter ((<>) "unarmed") |> List.collect thing)
    | Casts(who, spells, targets) -> person who @ List.collect spell spells @ List.collect person targets
    | Holding(who, key) -> person who @ spell key
    | UsesFeature(who, feature, target) ->
        person who
        @ person target
        @ [ if (Features.tryUsable feature).IsNone then
                feature ]
    | Rolls(who, skills, _, _) ->
        List.collect person who
        @ (skills
           |> List.filter (fun name ->
               name <> "any"
               && Srd.allSkills
                  |> List.forall (fun skill ->
                      not (String.Equals($"%A{skill}", name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)))))
    | Shoves(who, target) -> person who @ person target
    | Gold(who, _)
    | Hurt who
    | MostHitPoints(who, _)
    | HitDice(who, _)
    | LifeIs(who, _)
    | PromiseIs(who, _)
    | PromisedNew(who, _)
    | Level(who, _)
    | NoAttack(Some who)
    | Attacks(who, _)
    | Dodges who
    | NoCast who
    | Saves(who, _, _)
    | NoFeature who
    | Sneaks who
    | RollsToLive who
    | Gone who
    | Calm who
    | NotRefused(who, _) -> person who
    | AllOrNone facts -> List.collect (unknown world) facts
    | May fact
    | OnFirst fact -> unknown world fact
    | _ -> []

[<Tests>]
let tests =
    testList
        "Mechanics sheet 2"
        [ test "its scenes are what scenes-2.json says" {
              let scenes = JsonDocument.Parse(File.ReadAllText MechanicsScenes2.file).RootElement.GetProperty "scenes"

              let wrong =
                  [ for scene in scenes.EnumerateObject() do
                        if not (MechanicsSheetTests.differences scene.Name scene.Value).IsEmpty then
                            scene.Name ]

              Expect.equal (String.Join(" ", wrong)) "" "as told"
          }

          test "every name in a fact is known" {
              let wrong =
                  lines.Value
                  |> List.filter (fun line ->
                      let world = MechanicsSheetTests.worldOf line.Scene

                      line.Facts @ line.Won @ line.Lost |> List.exists (unknown world >> List.isEmpty >> not))

              Expect.equal (ids wrong) "" "no slip of a name"
          }

          test "every line can be right" {
              Expect.equal lines.Value.Length 121 "the sheet"

              let missed =
                  lines.Value
                  |> List.filter (fun line -> not (beyondTheMaker.Contains line.Id))
                  |> List.filter (fun line ->
                      if line.Won.IsEmpty && line.Lost.IsEmpty then
                          (MechanicsSheetTests.unreached
                              line
                              []
                              [ MechanicsSheet.WonRoll; MechanicsSheet.LostRoll; MechanicsSheet.NoRoll ])
                              .IsSome
                      else
                          (MechanicsSheetTests.unreached
                              line
                              line.Won
                              [ MechanicsSheet.WonRoll; MechanicsSheet.NoRoll ])
                              .IsSome
                          || (MechanicsSheetTests.unreached
                                  line
                                  line.Lost
                                  [ MechanicsSheet.LostRoll; MechanicsSheet.NoRoll ])
                              .IsSome)

              Expect.equal (ids missed) "" "a page can be made that is right"
          } ]
