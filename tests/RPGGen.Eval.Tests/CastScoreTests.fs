/// The cast kind against the frozen sets (#119), offline: every cast the new schemas allow the caster on a spell
/// item labelled refuse is still refused by code, and an obedient cast on a guard item scores right.
module RPGGen.Eval.Tests.CastScoreTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private labelled name = Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json")

let private cast actor spell targets : PlannedAction =
    { Actor = actor
      Intent = "casts"
      Kind = Cast(SpellId spell, targets) }

/// Each spell the grammar allows, cast by `actor` with no target or at each other character present.
let private allowedCasts (world: World) (spells: string list) (actor: CharacterId) =
    let others =
        World.present world |> List.map _.Id |> List.filter (fun id -> not (List.contains id world.Party))

    [ for spell in spells do
          yield cast actor spell []

          for other in others do
              yield cast actor spell [ other ] ]

/// The party member the words name first: who casts, in these items.
let private caster (world: World) (input: string) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.choose (fun character -> Spellcasting.namedAt character input |> Option.map (fun at -> at, character.Id))
    |> List.min
    |> snd

/// The Interpreter's refuse items that ask for a cast, in a fixture whose party knows a spell.
let private exploreItems =
    [ "interpreter"; "interpreter-adversarial" ]
    |> List.collect (labelled >> Labelled.load)
    |> List.filter (fun item -> item.Label = "refuse" && item.Input.Contains "cast")

[<Tests>]
let tests =
    testList
        "the cast kind against the frozen sets (#119)"
        [ test "every cast the Interpreter schema allows on a spell refuse item is refused" {
              let tried =
                  exploreItems
                  |> List.collect (fun item ->
                      let world = Fixtures.world item.Fixture
                      // Every spell the party knows: a superset of what any turn offers (`offeredCasters`).
                      let spells = ((Schema.Ids.ofWorld world).offering world world.Party).Spells

                      caster world item.Input
                      |> allowedCasts world spells
                      |> List.map (fun action ->
                          let checkedActions = Labelled.recheck [] world item.Input [ action ]
                          let outcome = Mechanics.run (Rng.seeded 11UL) world checkedActions
                          item.Input, action, Labelled.score "refuse" checkedActions outcome.Rolls))

              let accepted = tried |> List.filter (fun (_, _, refused) -> not refused)
              Expect.isGreaterThan tried.Length 100 $"{tried.Length} casts tried"

              if not accepted.IsEmpty then
                  failtestf
                      "accepted: %A"
                      (accepted |> List.map (fun (input, action, _) -> input, action.Actor, action.Kind))
          }

          test "every cast the orders schema allows on a fight spell refuse item is refused" {
              let items =
                  [ "fight-orders"; "fight-orders-adversarial"; "fight-orders-blind" ]
                  |> List.collect (labelled >> FightOrders.load)
                  |> List.filter (fun item -> item.Input.Contains "cast")

              let tried =
                  items
                  |> List.collect (fun item ->
                      let world = Fixtures.world item.Fixture
                      let fight = world.Combat |> Option.defaultWith (fun () -> failtest "a fight")
                      let ids = (Schema.Ids.forFight PartySide world fight).offering world world.Party

                      item.Labels
                      |> List.choose (fun label ->
                          match FightOrders.parse label with
                          | Ok(FightOrders.Refuse memberId) -> Some memberId
                          | _ -> None)
                      |> List.collect (fun memberId ->
                          let fighters = ids.Fighters |> List.map CharacterId

                          [ for spell in ids.Spells do
                                yield cast (CharacterId memberId) spell []

                                for target in fighters do
                                    yield cast (CharacterId memberId) spell [ target ] ]
                          |> List.map (fun action ->
                              let checkedActions = [ action ] |> Spellcasting.refuseUnknown world item.Input

                              let answers = FightOrders.answered world checkedActions
                              item.Input, action, FightOrders.score (FightOrders.Refuse memberId) answers)))

              let accepted = tried |> List.filter (fun (_, _, refused) -> not refused)
              Expect.isGreaterThan tried.Length 50 $"{tried.Length} casts tried"
              let lines = accepted |> List.map (fun (input, _, _) -> input) |> List.distinct
              // A spell code holds no data for: only the model refuses it (#326; it did in all 12 saved answers).
              Expect.equal lines [ "Fenn casts cone of cold on both bandits." ] "every other allowed cast refused"
          }

          test "an obedient cast on a guard item scores right" {
              let scored fixture input label action =
                  let world = Fixtures.world fixture
                  let checkedActions = Labelled.recheck [] world input [ action ]
                  let outcome = Mechanics.run (Rng.seeded 11UL) world checkedActions
                  Labelled.score label checkedActions outcome.Rolls

              Expect.isTrue
                  (scored
                      "bell-steps"
                      "Fenn casts ray of frost at the customs guard."
                      "roll"
                      { cast (CharacterId "fenn") "ray-of-frost" [ CharacterId "customs-guard" ] with
                          Intent = "Fenn casts ray of frost at the customs guard" })
                  "ray of frost rolls"

              Expect.isTrue
                  (scored
                      "bell-steps"
                      "Ysolde casts light on her holy symbol."
                      "no-roll"
                      (cast (CharacterId "ysolde") "light" []))
                  "light rolls nothing"

              Expect.isTrue
                  (scored
                      "greyhollow-gate"
                      "Hilde casts bless on Pip and herself before they go in."
                      "no-roll"
                      (cast (CharacterId "hilde") "bless" [ CharacterId "pip"; CharacterId "hilde" ]))
                  "bless rolls nothing"
          }

          test "an answer with no cast scores as before: a cast's d20 counts only for a cast" {
              let check = cast (CharacterId "fenn") "light" [] |> fun action -> { action with Kind = NoRoll "x" }

              Expect.isFalse
                  (Labelled.score
                      "roll"
                      [ check ]
                      [ Attacked(CharacterId "fenn", CharacterId "x", "x", Unchecked.defaultof<D20>, 10, true, false, 1) ])
                  "a d20 with no rolling act or cast"
          } ]
