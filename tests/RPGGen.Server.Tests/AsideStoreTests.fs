/// Asides on disk (#120): asides.jsonl beside the page log. Any run of turns, answers at the table and tear-outs
/// leaves the story as a simple model of it says, and a fork at any page keeps that page's asides and none after.
module RPGGen.Server.Tests.AsideStoreTests

open System
open System.IO
open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Engine

type private Step =
    | Turn
    | Answer of key: int
    | TearOut

let private genSteps =
    Gen.listOf (Gen.frequency [ 3, Gen.constant Turn; 3, Gen.choose (0, 5) |> Gen.map Answer; 2, Gen.constant TearOut ])

type private StepsArb =
    static member Steps() = Arb.fromGen genSteps

let private config =
    { FsCheckConfig.defaultConfig with
        arbitrary = [ typeof<StepsArb> ]
        maxTest = 60 }

let private header (id: string) : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = id
      Title = id
      Seed = 1UL
      Created = DateTimeOffset(2026, 12, 9, 0, 0, 0, TimeSpan.Zero)
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

let private page (number: int) : Page =
    { Fixture.story.Pages.Head with
        Number = number
        Events = (if number = 0 then Fixture.story.Pages.Head.Events else [])
        Asides = None }

let private aside (number: int) (key: int) : Aside =
    { Question = $"question {number}.{key}"
      Answer = $"answer {key}"
      Requested = [ SetFact($"told-{key}", $"on page {number}") ]
      Rejected = []
      Events = [ FactSet($"told-{key}", $"on page {number}") ] }

/// The model: each page's number and its asides, oldest first.
let private run (stories: Store.StoriesRoot) (id: string) (steps: Step list) =
    let step (model: (int * Aside list) list) (next: Step) =
        let last = List.length model - 1

        match next with
        | Turn ->
            Expect.isOk (Store.append stories id (page (last + 1))) "appended"
            model @ [ last + 1, [] ]
        | Answer key ->
            let told = aside last key
            Expect.isOk (Store.appendAside stories id last told) "recorded"

            model
            |> List.map (fun (number, asides) -> if number = last then number, asides @ [ told ] else number, asides)
        | TearOut when last = 0 -> model
        | TearOut ->
            Expect.isOk (Store.tearOut stories id) "torn out"
            List.take last model

    steps |> List.fold step [ 0, [] ]

let private asidesOf (story: Store.Story) =
    story.Pages |> List.map (fun page -> page.Number, page.Asides |> Option.defaultValue [])

let private worldOf (model: (int * Aside list) list) =
    model
    |> List.collect (fun (number, asides) -> (page number).Events @ (asides |> List.collect _.Events))
    |> Evolve.fold Evolve.empty

[<Tests>]
let tests =
    testList
        "asides on disk (#120)"
        [ testPropertyWithConfig
              config
              "turns, answers and tear-outs: the stored story is the model's, and so is a fork at any page"
              (fun (steps: Step list, forkAt: NonNegativeInt) ->
                  let root = Path.Combine(Path.GetTempPath(), $"rpggen-asides-{Guid.NewGuid():N}")
                  let stories = Store.StoriesRoot root
                  let id = "asides"

                  try
                      Expect.isOk (Store.create stories (header id)) "created"
                      Expect.isOk (Store.append stories id (page 0)) "opening"
                      let model = run stories id steps
                      let story = Expect.wantOk (Store.load stories id) "loads"
                      Expect.equal (asidesOf story) model "asides on their pages"
                      Expect.equal story.World (worldOf model) "the world folds them"

                      let at = forkAt.Get % model.Length
                      let forked = Expect.wantOk (Store.fork stories id at 2UL DateTimeOffset.UtcNow) "forked"
                      let child = Expect.wantOk (Store.load stories forked.Id) "the fork loads"
                      Expect.equal (asidesOf child) (List.take (at + 1) model) "the fork's asides"
                      Expect.equal child.World (worldOf (List.take (at + 1) model)) "the fork's world"
                  finally
                      Directory.Delete(root, true)) ]
