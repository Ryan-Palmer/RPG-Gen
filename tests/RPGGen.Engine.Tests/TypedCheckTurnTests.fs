/// A `/check` typed in a fight wins what the same try in plain words does (#398).
module RPGGen.Engine.Tests.TypedCheckTurnTests

open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// The fight with Rask, who asks for no gold.
let private fight =
    RansomTurnTests.demanded
    |> List.map (fun page ->
        { page with
            Events = page.Events |> List.filter (_.IsRansomAsked >> not) })

[<Tests>]
let tests =
    testTask "a typed /check in a fight is asked what it gives, and a won one gives it" {
        let answers = new EdgeStepTests.Answers([ "what does that do to Rask", "OPEN" ])
        let http = new HttpClient(answers)

        let resolution: RoundResolution =
            { Turns = []
              Reply = None
              Ops = []
              Illustration =
                { Shot = "the party and Rask"
                  Mood = "tense" }
              Summary = "They faced Rask." }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Resolver = DrawnInTests.agent "resolver" (Json.serialize resolution)
                Narrator = DrawnInTests.agent "narrator" "Mira glares at Rask." }

        let play line seed =
            task {
                let! page =
                    Pipeline.turn
                        engine
                        { PipelineTests.header with
                            Seed = seed }
                        fight
                        line
                        ignore
                        CancellationToken.None

                return Expect.wantOk page "played"
            }

        let isWon (page: Page) =
            page.Rolls
            |> List.exists (function
                | Checked(CharacterId "mira", SkillCheck Intimidation, _, _, true) -> true
                | _ -> false)

        let edges (page: Page) =
            page.Events
            |> List.choose (function
                | EdgeWon edge -> Some(edge.On, edge.Kind)
                | _ -> None)

        let! pages =
            [ 1UL .. 8UL ] |> List.map (play "/check intimidation") |> System.Threading.Tasks.Task.WhenAll

        for page in pages do
            Expect.equal
                (edges page)
                (if isWon page then [ CharacterId "rask", EdgeKind.Open ] else [])
                "the edge comes with a win"

        let asked = answers.Asked.Length
        let! looked = play "/check perception" 1UL
        Expect.isEmpty (edges looked) "a look gives nothing"

        Expect.isFalse
            (answers.Asked
             |> List.skip asked
             |> List.exists (fun body -> body.Contains "what does that do to Rask"))
            "and is not asked about"

        let won = pages |> Array.filter isWon
        Expect.isTrue (won.Length > 0 && won.Length < 8) "some are won and some are lost"
    }
