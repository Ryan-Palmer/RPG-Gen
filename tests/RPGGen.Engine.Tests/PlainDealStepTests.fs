/// The plain-deal question as the step asks it (#605): both orders, and what an answer, a doubt or a failed call becomes.
module RPGGen.Engine.Tests.PlainDealStepTests

open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers every question with this word ("FAIL": the call fails).
type private Says(word: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(_, _) =
        let reply =
            """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                .Replace("WORD", word)

        Task.FromResult(
            new HttpResponseMessage(
                (if word = "FAIL" then HttpStatusCode.BadRequest else HttpStatusCode.OK),
                Content = new StringContent(reply, Encoding.UTF8, "application/json")
            )
        )

let private wolf = CharacterId "wolf"

/// The opening of the compass story with a beaten wolf in it.
let private world =
    let opened =
        match Setup.opening Samples.compass with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error errors -> failwithf "%A" errors

    let mira = opened.Characters[CharacterId "mira"]

    { opened with
        PaidFoes = Set.singleton wolf
        Characters =
            opened.Characters.Add(
                wolf,
                { mira with
                    Id = wolf
                    Name = "Wolf"
                    Kind = NonPlayer
                    Attitude = Indifferent
                    Hp = { mira.Hp with Current = 1 } }
            ) }

let private search: PlannedAction =
    { Actor = CharacterId "mira"
      Intent = "Mira searches the wolf"
      Kind = Check("a search", SkillCheck Investigation, Medium, Normal, None) }

let private settled word action =
    let engine = Shared.create (new HttpClient(new Says(word))) Llm.defaults

    (Interpret.settleDeal engine world "Mira searches the wolf." CancellationToken.None action).Result

[<Tests>]
let tests =
    testList
        "the plain-deal step (#605)"
        [ test "a clear SAME, asked in both orders, takes the roll away, and the foe is not asked" {
              let action, calls = settled "SAME" search
              Expect.isTrue action.Kind.IsNoRoll "no roll"
              Expect.equal calls.Length 4 "two orders and two counts"
              Expect.isTrue (PlainDeal.isSearched world [ action ] wolf) "searched"
          }

          test "PUSH, or a call that fails, keeps the roll" {
              for word in [ "PUSH"; "FAIL" ] do
                  Expect.equal (settled word search |> fst) search word
          }

          test "nothing that stands: nothing is asked" {
              let climb =
                  { search with
                      Kind = Check("a climb", SkillCheck Athletics, Medium, Normal, None) }

              let action, calls = settled "SAME" climb
              Expect.equal action climb "as it was"
              Expect.isEmpty calls "no call"
          } ]
