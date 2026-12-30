/// The strike question (#317, docs/design/ready-question.md) with a fake server: when it is asked, and what its answer does.
module RPGGen.Engine.Tests.StrikeTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers the first question with `first` and every later one with `later`; an empty word comes back with no odds.
type private Server(first: string, later: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            asked.Enqueue body
            let word = if asked.Count = 1 then first else later

            let odds =
                if word = "" then
                    []
                else
                    [ {| token = word
                         logprob = 0.0
                         top_logprobs = [ {| token = word; logprob = 0.0 |} ] |} ]

            let reply =
                Json.serialize
                    {| id = "strike"
                       ``object`` = "chat.completion"
                       created = 0
                       model = Llm.defaults.Model
                       choices =
                        [ {| index = 0
                             finish_reason = "stop"
                             message = {| role = "assistant"; content = word |}
                             logprobs = {| content = odds |} |} ] |}

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                )
        }

let private world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

let private bram = CharacterId "bram"

let private attack: PlannedAction =
    { Actor = bram
      Intent = "Bram draws his longsword to strike."
      Kind = Attack(bram, None) }

let private ask (action: PlannedAction) first later : Task<PlannedAction * Llm.CallRecord list * int> =
    task {
        let server = new Server(first, later)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults

        let! settled, calls =
            SideQuestions.askStrike engine world "Bram draws his longsword." action CancellationToken.None

        return settled, calls, server.Asked.Length
    }

let private count agent (calls: Llm.CallRecord list) =
    calls |> List.filter (fun call -> call.Agent = agent) |> List.length

[<Tests>]
let tests =
    testList
        "the strike question (#317)"
        [ testTask "no blow in both orders: the attack becomes an act with no roll that says so" {
              let! (settled: PlannedAction), (calls: Llm.CallRecord list), (asked: int) = ask attack "NOT" "NOT"
              Expect.equal settled.Kind (NoRoll AttackChoice.NoBlowReason) "no roll"

              Expect.equal
                  settled.Intent
                  "Bram draws his longsword to strike (no blow is struck)"
                  "the storyteller is told"

              Expect.equal (asked, count "strikeasked" calls, count "strikenone" calls) (2, 1, 1) "counted"
          }

          testTask
              "a plain check gets its skill back on a yes in both orders, and only where it changes the roll (#351)" {
              let heave check difficulty : PlannedAction =
                  { Actor = bram
                    Intent = "Bram climbs the cliff."
                    Kind = Check("Athletics to climb", check, difficulty, Normal, None) }

              let trained skills =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.map (fun _ hero ->
                              { hero with
                                  SkillProficiencies = Set.ofList skills
                                  Expertise = Set.empty }) }

              let askFor (world: World) action first later =
                  task {
                      let server = new Server(first, later)
                      let engine = Shared.create (new HttpClient(server)) Llm.defaults
                      let! settled, _ = SideQuestions.askLostSkill engine world action CancellationToken.None
                      return settled, server.Asked.Length
                  }

              let plain = heave (AbilityCheck Strength) Medium
              let athlete = trained [ Athletics ]
              let! yes = askFor athlete plain "YES" "YES"
              Expect.equal yes (heave (SkillCheck Athletics) Medium, 2) "the skill, at the same difficulty"
              let! no = askFor athlete plain "NO" "YES"
              Expect.equal no (plain, 1) "raw force stays plain"
              let! differ = askFor athlete plain "YES" "NO"
              Expect.equal differ (plain, 2) "not sure: as it was"
              let! untrained = askFor (trained [ Acrobatics ]) plain "YES" "YES"
              Expect.equal untrained (plain, 0) "nothing to gain: no question"
              let! easy = askFor athlete (heave (AbilityCheck Strength) VeryEasy) "YES" "YES"
              Expect.equal (snd easy) 0 "a check that never rolls"
              let here = ObstacleId(Id.location athlete.PartyLocation)

              let against check difficulty =
                  { plain with
                      Kind = Check("to climb", check, difficulty, Normal, Some here) }

              let set check =
                  { athlete with
                      Dcs =
                          [ { Against = Scene athlete.PartyLocation
                              Check = check
                              Difficulty = Hard } ] }

              let! stands = askFor (set (AbilityCheck Strength)) (against (AbilityCheck Strength) Medium) "YES" "YES"
              Expect.equal (snd stands) 0 "a difficulty stands for the bare ability"
              let! retry = askFor (set (SkillCheck Athletics)) (against (AbilityCheck Strength) VeryEasy) "YES" "YES"

              Expect.equal
                  (fst retry)
                  (against (SkillCheck Athletics) VeryEasy)
                  "one that stands for the skill is found again"

              let! save = askFor athlete (heave (SavingThrow Strength) Medium) "YES" "YES"
              Expect.equal (snd save) 0 "a save is no lost skill"
          }

          testTask "a blow is settled by the first order" {
              let! (settled: PlannedAction), (calls: Llm.CallRecord list), (asked: int) = ask attack "STRIKE" "NOT"
              Expect.equal settled attack "kept"
              Expect.equal (asked, count "strikeasked" calls, count "strikenone" calls) (1, 1, 0) "one call"
          }

          testTask "orders that differ, and an order with no odds, keep the attack" {
              let! (differ: PlannedAction), _, _ = ask attack "NOT" "STRIKE"
              Expect.equal differ attack "they differ"
              let! (failed: PlannedAction), (calls: Llm.CallRecord list), _ = ask attack "NOT" ""
              Expect.equal failed attack "no odds"
              Expect.equal (count "strikefailed" calls) 1 "the failure is counted"
          }

          testTask "any other act, and an attack by somebody outside the party, asks nothing" {
              for action in
                  [ { attack with Kind = NoRoll "talking" }
                    { attack with
                        Actor = CharacterId "old-tam" } ] do
                  let! (settled: PlannedAction), (calls: Llm.CallRecord list), (asked: int) = ask action "NOT" "NOT"
                  Expect.equal (settled, calls, asked) (action, [], 0) "as it was"
          } ]
