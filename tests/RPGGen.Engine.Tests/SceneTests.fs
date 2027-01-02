/// What the painter is told of a page (#662).
module RPGGen.Engine.Tests.SceneTests

open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.IllustrateTests

let private figure name stands does : SceneStep.Figure =
    { Name = name
      Stands = stands
      Does = does
      LooksAt = "" }

let private lanterns: SceneStep.Scene =
    { Figures =
        [ figure "Mira" "on the left" "Kneels, a lit lantern in her hands"
          figure "Tam" "In the middle." "holds up a lit lantern." ]
      Around = "A dark tunnel" }

/// A model that is not there.
type private Down() =
    inherit HttpMessageHandler()

    override _.SendAsync(_, _) = Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError))

[<Tests>]
let tests =
    testList
        "the painter's brief"
        [ test "says where each stands and what each does" {
              Expect.equal
                  (SceneStep.words [ "Mira"; "Tam" ] lanterns)
                  (Some(
                      "A scene with 2 separate figures. On the left, Mira kneels, a lit lantern in her hands. In the middle, Tam holds up a lit lantern. A dark tunnel.",
                      [ "Mira"; "Tam" ]
                  ))
                  "the scene"
          }

          test "says what each looks at" {
              let eyes =
                  { lanterns with
                      Figures =
                          lanterns.Figures
                          |> List.map (fun one ->
                              { one with
                                  LooksAt = (if one.Name = "Mira" then "Tam." else " ") }) }

              Expect.equal
                  (SceneStep.words [ "Mira"; "Tam" ] eyes |> Option.map fst)
                  (Some
                      "A scene with 2 separate figures. On the left, Mira kneels, a lit lantern in her hands, head turned and eyes on Tam. In the middle, Tam holds up a lit lantern. A dark tunnel.")
                  "one told, one not"
          }

          test "is left out when it is of other people, or says nothing of one" {
              Expect.isNone (SceneStep.words [ "Mira" ] lanterns) "one too many"
              Expect.isNone (SceneStep.words [ "Mira"; "Bram" ] lanterns) "somebody else"
              Expect.isSome (SceneStep.words [ "Tam"; "Mira" ] lanterns) "another order is as good"

              let turned =
                  { lanterns with
                      Figures = List.rev lanterns.Figures }

              Expect.equal
                  (SceneStep.words [ "Mira"; "Tam" ] turned)
                  (SceneStep.words [ "Mira"; "Tam" ] lanterns)
                  "told from left to right"

              let silent =
                  { lanterns with
                      Figures = [ lanterns.Figures.Head; figure "Tam" "in the middle" " " ] }

              Expect.isNone (SceneStep.words [ "Mira"; "Tam" ] silent) "nothing done"
          }

          test "a hero comes with the weapons that the page speaks of, and no others" {
              let world = openedFrom Samples.compass

              let hero, weapon =
                  world.Party
                  |> List.pick (fun id ->
                      World.itemsHeldBy id world
                      |> List.tryFind _.Kind.IsWeapon
                      |> Option.map (fun item -> world.Characters[id], item.Name))

              Expect.equal (SceneStep.person world "They wait." hero) hero.Name "none told of"

              let told = SceneStep.person world $"She lifts the {weapon}." hero
              Expect.stringStarts told $"{hero.Name} (owns: " "whose it is"
              Expect.stringContains told weapon "by its name"
          }

          testTask "a model that is down leaves the storyteller's own line" {
              let http = new HttpClient(new Down())

              let page =
                  { pageOf 1 [] None with
                      Narration = "They light their lamps." }

              let! scene =
                  SceneStep.describer
                      http
                      Llm.defaults
                      page
                      Evolve.empty
                      { Shot = "Two lamps"; Mood = "" }
                      [ mira ]
                      CancellationToken.None

              Expect.isNone scene "no brief"
          } ]
