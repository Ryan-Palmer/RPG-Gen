/// A judge run without a model: the control's choice, stopping on a blind judge, LM Studio's reply surfacing as
/// the reason, and drawing from a story run instead of a frozen set.
module RPGGen.Eval.Tests.JudgeRunTests

open System
open System.IO
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.Vision

let private character (id: string) (name: string) (visual: string) =
    let world =
        match Setup.opening Samples.compass with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error errors -> failwithf "%A" errors

    { (World.tryCharacter (CharacterId "mira") world |> Option.get) with
        Id = CharacterId id
        Name = name
        Visual = visual }

let private present (index: int) =
    { Scenario = "s"
      Story = "s"
      Image = $"pages/{index}.png"
      Page = Some index
      Character = Some "mira"
      Name = Some "Mira"
      Attribute = None
      Control = false
      Kind = Present
      Asked = [ "a"; "b" ]
      Answers = [ "YES"; "NO" ] }

let private answered (repeat: int) (question: Question) (p: float option) (errors: string list) =
    { Repeat = repeat
      Question = question
      P = p
      Count = None
      Odds = []
      Errors = errors
      Seconds = 0.0 }

/// Answers every call with this HTTP status and body.
type private Refusing(status: HttpStatusCode, body: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(_, _) = Task.FromResult(new HttpResponseMessage(status, Content = new StringContent(body)))

[<Tests>]
let tests =
    testList
        "judge run"
        [ test "the control skips a same-name character and one with an attribute in common" {
              let fenn = character "fenn" "Fenn" "slender elf, ink-stained fingers, patched blue coat"
              let clerk = character "customs-official" "Customs Official" "a man with ink-stained fingers"
              let wolf = character "grey-wolf" "Grey Wolf" "a lean grey wolf"
              let wolfAgain = character "grey-wolf-2" "Grey Wolf 2" "a lean grey wolf"
              let ysolde = character "ysolde" "Ysolde" "tall woman, a mace at her hip"
              let portrayed = [ clerk; fenn; wolf; wolfAgain; ysolde ]
              let pick index = controlFor portrayed index |> Option.map _.Name
              Expect.equal (pick 0) (Some "Grey Wolf") "the clerk skips Fenn (ink-stained fingers)"
              Expect.equal (pick 2) (Some "Ysolde") "a wolf skips the other wolf"
              Expect.equal (pick 4) (Some "Customs Official") "wraps round"
              Expect.equal (controlFor [ wolf; wolfAgain ] 0) None "no honest control"
          }

          testTask "a blind first answer stops the run before anything is recorded" {
              let recorded = ref 0
              let asked = ref 0

              let! (lines: Judged list), stopped =
                  judgeAll
                      (fun repeat question ->
                          Interlocked.Increment &asked.contents |> ignore
                          Task.FromResult(answered repeat question None [ "HTTP 400: image input not supported" ]))
                      (fun _ _ -> Interlocked.Increment &recorded.contents |> ignore)
                      3
                      [ present 1; present 2 ]

              Expect.isEmpty lines "nothing"
              Expect.equal recorded.Value 0 "nothing recorded"
              Expect.equal asked.Value 1 "only the probe"
              Expect.stringContains (Option.get stopped) "HTTP 400: image input not supported" "LM Studio's reply"
          }

          testTask "a judge that goes silent stops after 20 in a row" {
              let questions = [ for index in 1..30 -> present index ]
              let recorded = ref 0

              let! (lines: Judged list), stopped =
                  judgeAll
                      (fun repeat question ->
                          // The probe (repeat 0) and the first five answer; then nothing.
                          let p = if repeat = 0 || question.Page.Value <= 5 then Some 0.9 else None
                          Task.FromResult(answered repeat question p [ "connection refused" ]))
                      (fun _ _ -> Interlocked.Increment &recorded.contents |> ignore)
                      2
                      questions

              Expect.equal lines.Length (5 + maxSilent) "five answers and twenty silent"
              Expect.equal recorded.Value lines.Length "every one recorded as it came"
              Expect.stringContains (Option.get stopped) "connection refused" "why"
          }

          testTask "a normal run asks every question every repeat, in order" {
              let questions = [ present 1; present 2 ]

              let! (lines: Judged list), stopped =
                  judgeAll
                      (fun repeat question -> Task.FromResult(answered repeat question (Some 0.2) []))
                      (fun _ _ -> ())
                      2
                      questions

              Expect.isNone stopped "finished"

              Expect.equal
                  (lines |> List.map (fun line -> line.Repeat, line.Question.Page.Value))
                  [ 1, 1; 1, 2; 2, 1; 2, 2 ]
                  "in order"
          }

          testTask "LM Studio's refusal is kept with the answer" {
              let folder = Path.Combine(Path.GetTempPath(), $"rpggen-refused-{Guid.NewGuid():N}")
              Directory.CreateDirectory(Path.Combine(folder, "pages")) |> ignore
              File.WriteAllBytes(Path.Combine(folder, "pages", "1.png"), [| 1uy |])

              try
                  let http = new HttpClient(new Refusing(HttpStatusCode.BadRequest, "model has no vision"))
                  let! line = ask http Llm.defaults folder 1 (present 1) CancellationToken.None
                  Expect.isNone line.P "unanswered"
                  Expect.equal line.Errors [ "HTTP 400: model has no vision" ] "the status and the reply, once"
              finally
                  Directory.Delete(folder, true)
          }

          test "drawing from a story run takes one seed" {
              let folder = Path.Combine(Path.GetTempPath(), $"rpggen-from-{Guid.NewGuid():N}")
              Directory.CreateDirectory folder |> ignore

              try
                  let lines = File.ReadAllLines(Path.Combine(Context.repoRoot, "evals", "images", "dev.jsonl"))
                  let seedTwo = lines |> Array.map (fun line -> line.Replace("\"Seed\":1}", "\"Seed\":2}"))
                  File.WriteAllLines(Path.Combine(folder, "pages.jsonl"), Array.append lines seedTwo)

                  let stories =
                      Images.storiesOf Context.repoRoot (Images.StoryRun(folder, 2)) |> Result.defaultWith failwith

                  Expect.equal stories.Length 8 "one story per scenario"
                  Expect.isTrue (stories |> List.forall (fun (_, seed, _) -> seed = 2)) "seed 2"

                  let frozen = Images.storiesOf Context.repoRoot (Images.FrozenSet "dev") |> Result.defaultWith failwith
                  Expect.equal frozen.Length 8 "the frozen set"
              finally
                  Directory.Delete(folder, true)
          } ]
