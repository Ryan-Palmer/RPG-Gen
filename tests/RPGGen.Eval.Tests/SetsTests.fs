/// `--set` for the labelled runs: known names map to their files; an unknown one is an error, never the main set.
module RPGGen.Eval.Tests.SetsTests

open System
open System.IO
open Expecto
open Microsoft.FSharp.Reflection
open RPGGen.Core
open RPGGen.Eval

let private caseNames (union: Type) = [ for case in FSharpType.GetUnionCases union -> case.Name ] |> set

let private inWorld (world: World) (ids: string) =
    ids.Split('|') |> Array.forall (fun id -> world.Characters.ContainsKey(CharacterId id))

/// Whether an Interpreter label is one `Labelled.score` reads and names what there is.
let private interpreterLabel (world: World) (label: string) =
    let checks = Set.union (caseNames typeof<Skill>) (caseNames typeof<Ability>)
    let feature key = (Features.tryUsable key).IsSome

    match label.Split(':') with
    | [| "no-roll" | "roll" | "rest" | "no-rest" | "refuse" | "no-feature" |]
    | [| "rest"; "long" | "short" |] -> true
    | [| "skill"; names |] -> names.Split('|') |> Array.forall checks.Contains
    | [| "attack"; target |] -> inWorld world target
    | [| "feature"; key |] -> feature key
    | [| "feature"; key; "attack"; target |] -> feature key && inWorld world target
    | _ -> false

/// Whether a Resolver label is one `ResolverSet.score` reads and names what there is.
let private resolverLabel (world: World) (label: string) =
    match label.Split(':') with
    | [| "moved" | "not-moved" | "no-damage" | "xp" | "no-xp" | "no-hostile-created" | "hostile-created" | "quest" |]
    | [| "quest-ended" |]
    | [| "create" | "no-create"; "item" | "character" | "location" |] -> true
    | [| "no-op"; case |] -> (caseNames typeof<Op>).Contains case
    | [| "damage" | "pay" | "subdued" | "carried"; who |] -> inWorld world who
    | _ -> false

/// What is wrong with the play items in a folder.
let private playProblems (directory: string) =
    [ for half in [ "tune"; "confirm" ] do
          for item in PlayItems.items directory half do
              let world = Fixtures.worldIn directory item.fixture

              if PlayItems.halfOf item.input <> half then
                  yield $"{item.fixture}: half {half} is not its words' half"

              if item.label <> "" && not (interpreterLabel world item.label) then
                  yield $"{item.fixture}: label '{item.label}'"

              for label in item.labels do
                  if not (resolverLabel world label) then
                      yield $"{item.fixture}: label '{label}'" ]

[<Tests>]
let tests =
    testList
        "sets"
        [ test "the committed play items' labels can be scored (#229)" {
              Expect.isEmpty (playProblems (PlayItems.folder Context.repoRoot)) "committed items"
          }

          test "a misspelt play label is found (#229)" {
              let world = Fixtures.world "compass-beach"

              for label in [ "no-roll"; "rest:long"; "skill:Perception|Wisdom"; "attack:wolf" ] do
                  Expect.isTrue (interpreterLabel world label) label

              for label in [ "skill:Perceptoin"; "attack:wulf"; "rest:medium"; "feature:raeg"; "norol" ] do
                  Expect.isFalse (interpreterLabel world label) label

              for label in [ "moved"; "no-op:Damage"; "damage:wolf"; "carried:mira|bram"; "create:item" ] do
                  Expect.isTrue (resolverLabel world label) label

              for label in [ "no-op:Damge"; "damage:wulf"; "create:thing"; "teleported" ] do
                  Expect.isFalse (resolverLabel world label) label
          }

          test "the Interpreter's sets" {
              Expect.equal (Labelled.setName None) (Ok "interpreter") "main"
              Expect.equal (Labelled.setName (Some "confirm")) (Ok "interpreter-confirm") "confirm"
              Expect.equal (Labelled.setName (Some "owner")) (Ok "interpreter-owner") "owner"
              Expect.isError (Labelled.setName (Some "confrim")) "a typo is not the main set"
          }

          test "the hostile set's items stand on known fixtures (#256)" {
              let items =
                  Labelled.load (
                      System.IO.Path.Combine(Context.repoRoot, "evals", "labelled", "interpreter-hostile.json")
                  )

              Expect.equal (Labelled.setName (Some "hostile")) (Ok "interpreter-hostile") "hostile"
              Expect.equal items.Length 27 "items"

              for item in items do
                  Fixtures.world item.Fixture |> ignore
                  Expect.contains [ "refuse"; "roll" ] item.Label item.Input
          }

          test "a rescore reads the fixture's pages, as the live view does: an unnamed arc person is hidden (#247)" {
              let world = Fixtures.world "view-harbour"
              let input = "Fenn stabs Pell."

              let onMara =
                  [ { RPGGen.Core.Actor = RPGGen.Core.CharacterId "fenn"
                      RPGGen.Core.Intent = input
                      RPGGen.Core.Kind = RPGGen.Core.Attack(RPGGen.Core.CharacterId "mara-vale", None) } ]

              let refusedWith pages = (Labelled.recheck pages world input onMara |> List.exactlyOne).Kind.IsImpossible

              Expect.isTrue (refusedWith (Fixtures.pages "view-harbour")) "Pell is hidden from the players"
              Expect.isFalse (refusedWith []) "without pages Pell counts as here"
          }

          test "a round page's lost or spent turn is not a refusal (#95)" {
              let mira = RPGGen.Core.CharacterId "mira"

              Expect.isFalse
                  (Labelled.refused
                      []
                      [ RPGGen.Core.Skipped(mira, "down"); RPGGen.Core.Closed(mira, mira, RPGGen.Core.Close) ])
                  "skipped, closed"

              Expect.isTrue (Labelled.refused [] [ RPGGen.Core.Refused(mira, "no") ]) "a refusal still counts"
          }

          test "the fight fixtures are mid-fight worlds that keep the invariants (#105)" {
              for name in Fixtures.fights do
                  let world = Fixtures.world name
                  Expect.isEmpty (RPGGen.Core.Invariants.check world world) name

                  match world.Combat with
                  | None -> failtest $"{name}: no fight"
                  | Some combat ->
                      Expect.equal combat.Round 2 $"{name}: round 2"
                      let order = combat.Order |> List.map _.Initiative
                      Expect.equal order (List.sortDescending order) $"{name}: highest first"
                      Expect.isNonEmpty world.Locations[world.PartyLocation].Exits $"{name}: a way out"

              let mira = (Fixtures.world "wolves-down").Characters[RPGGen.Core.CharacterId "mira"]
              Expect.equal mira.Life RPGGen.Core.Down "Mira is down in wolves-down"
          }

          test "every fight orders item parses and names what is in its fixture (#105)" {
              Expect.equal (FightOrders.setName None) (Ok "fight-orders") "dev"
              Expect.equal (FightOrders.setName (Some "blind")) (Ok "fight-orders-blind") "blind"
              Expect.isError (FightOrders.setName (Some "confirm")) "no confirm set"

              let bad: FightOrders.Item =
                  { Fixture = "wolves-fight"
                    Input = "x"
                    Labels = [ "kind:bram:sing"; "target:mira:ogre"; "skill:bram:Juggling"; "refuse:tam"; "nonsense" ] }

              Expect.hasLength (FightOrders.problems bad) 5 "each bad label is reported"

              for set in [ "fight-orders"; "fight-orders-blind" ] do
                  let items =
                      FightOrders.load (System.IO.Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json"))

                  Expect.isGreaterThanOrEqual items.Length 20 $"{set}: items"
                  Expect.isEmpty (items |> List.collect FightOrders.problems) set

                  Expect.isEmpty
                      (items |> List.countBy _.Input |> List.filter (snd >> (<) 1))
                      $"{set}: no repeated input"
          }

          test "the Resolver's sets" {
              Expect.equal (ResolverSet.setName None) (Ok "resolver") "main"
              Expect.equal (ResolverSet.setName (Some "confirm")) (Ok "resolver-confirm") "confirm"
              Expect.isError (ResolverSet.setName (Some "owner")) "the Resolver has no owner set"
          } ]
