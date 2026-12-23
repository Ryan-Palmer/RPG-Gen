/// The options panel's sets, offer and scoring (#298, OptionSet and Engine's OptionStep), without a model.
module RPGGen.Eval.Tests.OptionSetTests

open System.IO
open System.Text.Json
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private storiesOf (set: string, folder: string) =
    let root = Store.StoriesRoot(Path.Combine(Context.repoRoot, "evals", folder))

    OptionSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json"))
    |> List.map (fun item -> item, OptionSet.storyAt root item |> Result.defaultWith failtest)

let private option kind refused : OptionSet.Option =
    { Kind = kind
      Words = kind
      Played =
        Some
            { Refused = refused
              Narration = ""
              Seconds = 1.0 } }

let private outcome options : OptionSet.Outcome =
    { Item = { Story = "s"; Page = 1 }
      Arm = OptionSet.Panel
      Options = options
      Dropped = []
      Seconds = 2.0
      Error = None }

let private properties (schema: string) =
    use doc = JsonDocument.Parse schema
    [ for kind in doc.RootElement.GetProperty("properties").EnumerateObject() -> kind.Name ]

[<Tests>]
let tests =
    testList
        "options panel (#298)"
        [ test "the sets load, and every page has a hero to act and a kind of each sort it offers" {
              for set, size in [ None, 12; Some "blind", 23 ] do
                  let stories = OptionSet.setName set |> Result.defaultWith failtest |> storiesOf
                  Expect.equal stories.Length size $"{set}: pages"

                  for item, story in stories do
                      let offer = OptionStep.offer (PlayersView.world story.Pages story.World)
                      Expect.isNonEmpty offer.Members (OptionSet.id item)

                      Expect.equal
                          (properties (Schema.optionMoves offer.Members offer.Kinds))
                          (offer.Kinds |> List.map fst)
                          "the schema asks for the kinds offered and no other"
          }

          test "nothing hidden can be named: no unmet person, hidden thing or hidden way is offered" {
              for _, story in storiesOf ("options-blind", "options") do
                  let offer = OptionStep.offer (PlayersView.world story.Pages story.World)
                  let offered = offer.Named |> List.map fst |> Set.ofList

                  for hidden in PlayersView.unrevealed story.Pages "" story.World do
                      let id =
                          match hidden with
                          | EntityRef.Character id -> Id.character id
                          | EntityRef.Item id -> Id.item id
                          | EntityRef.Location id -> Id.location id
                          | EntityRef.Quest id -> Id.quest id

                      Expect.isFalse (offered.Contains id) id
          }

          test "an act the game calls impossible is refused, and so is nothing at all" {
              let _, story = storiesOf ("options", "ask") |> List.head
              let world = story.World

              let act kind =
                  [ { Actor = world.Party.Head
                      Intent = "tries"
                      Kind = kind } ]

              let refusal = OptionStep.refusal None (Rng.seeded 1UL) world
              Expect.equal (refusal (act (Impossible "no rope"))) (Some "no rope") "impossible"
              Expect.isSome (refusal []) "nothing"
              Expect.isNone (refusal (act (NoRoll "talk"))) "talk"
              Expect.isSome (refusal (act (Attack(CharacterId "nobody-here", None)))) "no such target"
          }

          test "a move about the same thing as a better one is tried last" {
              let move kind about odds : OptionStep.Move * float =
                  { Kind = kind
                    Who = "mira"
                    About = about
                    Words = kind },
                  odds

              let ranked =
                  [ move "Search" "sack" 0.5; move "Act" "sack" 0.3; move "Talk" "pete" 0.2; move "Go" "path" 0.1 ]

              Expect.equal
                  (OptionStep.varied ranked |> List.map (fun (move, _) -> move.Kind))
                  [ "Search"; "Talk"; "Go"; "Act" ]
                  "order"
          }

          test "the summary counts full panels and refused options" {
              let summary =
                  OptionSet.summarise
                      [ outcome [ option "Talk" None; option "Go" (Some "no way"); option "Act" None ]
                        outcome [ option "Talk" None; option "Act" None ] ]

              Expect.equal (summary.Full.Hits, summary.Full.Of) (1, 2) "full"
              Expect.equal (summary.Refused.Hits, summary.Refused.Of) (1, 5) "refused"
              Expect.equal summary.Refusals [ "s-p1 Go: no way" ] "which"
          } ]
