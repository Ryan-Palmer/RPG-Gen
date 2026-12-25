/// The plot step (#30, PlotStep.plotStep) with a fake model: which questions it asks after which page, what the
/// plotter is asked to write, and what is recorded when a call fails. And the plotter's schema.
module RPGGen.Engine.Tests.NotebookStepTests

open System.Collections.Concurrent
open System.Text.Json.Nodes
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private yes = Some(Map [ "YES", 1.0; "NO", 0.0 ])
let private no = Some(Map [ "YES", 0.0; "NO", 1.0 ])

let private plan: Plot.Plan =
    { Secrets =
        [ { Truth = "planned-truth"
            Clues =
              [ { Clue = "planned-clue-one"
                  Where = AtPlace mill }
                { Clue = "planned-clue-two"
                  Where = WithPerson tam } ] } ]
      Clocks =
        [ { Name = "planned-clock"
            Owner = OwnerId "old-tam"
            Wants = "planned-wants"
            Steps = [ "planned-step-one"; "planned-step-two" ]
            Pace = ClockPace.Fast } ]
      Scene =
        { Question = "planned-question?"
          Endings = [ "planned-ending" ] } }

/// A fake model: `answer` gives the odds for a question (by agent and its text in the first order), `plan` the
/// plotter's reply. Everything asked is kept, in order.
type private Fake =
    { Asked: ConcurrentQueue<string * string>
      Calls: PlotStep.Plotter }

let private fake (answer: string -> string -> Map<string, float> option) (planned: Result<Plot.Plan, string>) =
    let asked = ConcurrentQueue<string * string>()

    { Asked = asked
      Calls =
        { Odds =
            fun agent _ question _ ->
                let text = question [ "YES"; "NO" ]
                asked.Enqueue(agent, text)
                Task.FromResult [ answer agent text; answer agent text ]
          Plan =
            fun _ prompt _ ->
                asked.Enqueue("plan", prompt)
                Task.FromResult planned
          Scene =
            fun prompt _ ->
                asked.Enqueue("scene", prompt)
                Task.FromResult(planned |> Result.map (fun whole -> ({ Scene = whole.Scene }: Plot.NextScene)))
          Arc = None
          Looks = None
          Shops = None
          Ways = None
          Heal = None } }

let private step (model: Fake) (story: Page list) =
    (PlotStep.plotStep model.Calls story CancellationToken.None).GetAwaiter().GetResult()

/// The opening (with `plotted` after it), then turn pages with these (input, beat) pairs.
let private story (plotted: DmNotebook option) (turns: (string * string) list) =
    { blank 0 with
        Events = setupEvents
        Plotted = plotted }
    :: (turns
        |> List.mapi (fun index (input, beat) ->
            { blank (index + 1) with
                Input = input
                Beat = beat
                Narration = $"fresh words for page {index + 1}, never said before or again: {beat}" }))

let private agents (model: Fake) = model.Asked |> Seq.map fst |> Seq.toList

let private parse (json: string) =
    match JsonNode.Parse json with
    | null -> failwith "null schema"
    | node -> node

[<Tests>]
let tests =
    testList
        "plot step"
        [ test "after the opening the plotter writes the whole plan and no question is asked" {
              let model = fake (fun _ _ -> no) (Ok plan)
              let result = step model (story None [])
              Expect.equal (agents model) [ "plan" ] "one call: the plan"
              let written = Expect.wantSome result.Notebook "a notebook to record"
              Expect.equal (written.Secrets |> List.map _.Truth) [ "planned-truth" ] "the secret"
              Expect.equal (written.Clocks |> List.map _.Owner) [ Some tam ] "the clock, owned by Tam"
              Expect.equal written.Agendas (Map [ tam, "planned-wants" ]) "and what Tam wants"
              Expect.equal (written.Scene |> Option.map _.Question) (Some "planned-question?") "the scene"
              Expect.isNone result.Problem "no problem"
              let prompt = model.Asked |> Seq.head |> snd
              Expect.stringContains prompt "YOUR NOTEBOOK:\n(empty)" "the plotter was shown an empty notebook"
          }

          test "a story begun without a notebook gets its plan after the next turn page, with no question asked" {
              // Pacing is on by default (12 Dec): a story saved before that has no notebook.jsonl line.
              let model = fake (fun _ _ -> yes) (Ok plan)

              let result =
                  step model (story None [ "We walk on.", "They walk on."; "We rest.", "They rest by the path." ])

              Expect.equal (agents model) [ "plan" ] "one call: the plan (nothing to ask about yet)"
              let written = Expect.wantSome result.Notebook "a notebook to record"
              Expect.equal (written.Secrets |> List.map _.Truth) [ "planned-truth" ] "the secret"
              Expect.equal (written.Scene |> Option.map _.Began) (Some 2) "the scene begins after page 2"
              Expect.isEmpty written.Pending "nothing is pending from pages played without a notebook"
              Expect.isNone result.Problem "no problem"
          }

          test "after an aftermath (#389) nothing is asked or moved, and the pending notes wait for the next page" {
              let notes = [ Meanwhile "bells-ring-inland"; SceneOver "who-took-the-boat?" ]

              let pages =
                  match
                      story
                          (Some { notebook with Pending = notes })
                          [ "We fight on.", "All fall."; "We run.", "They wake." ]
                  with
                  | [ opening; fall; wake ] ->
                      let fall = { fall with Events = allFall world }

                      let before = Evolve.ofPages [ opening; fall ]
                      let made = Expect.wantSome (Aftermath.after (fun _ -> true) 7UL 2 before) "an aftermath is owed"
                      [ opening; fall; { wake with Events = made.Events } ]
                  | _ -> failtest "three pages"

              Expect.isTrue (Aftermath.outsidePlot pages) "the page that wakes them"
              Expect.isFalse (Aftermath.outsidePlot (List.truncate 2 pages)) "not the fall"

              let model = fake (fun _ _ -> yes) (Ok plan)
              let result = step model pages
              Expect.isEmpty (agents model) "no question, no plan"
              Expect.isNone result.Notebook "nothing moved"
              Expect.isEmpty result.Arc "nor in the arc"

              // The next page's Resolver is told what was pending.
              let note = NotebookPrompts.notebookNote (Evolve.ofPages pages) pages false false
              Expect.stringContains note "bells-ring-inland" "the clock's step"
              Expect.stringContains note "THE LAST SCENE IS OVER (who-took-the-boat?)" "the scene's end"

              let next =
                  pages
                  @ [ { blank 3 with
                          Input = "We get up."
                          Beat = "They get up." } ]

              Expect.isFalse (Aftermath.outsidePlot next) "an ordinary page again"
              let model = fake (fun _ _ -> no) (Ok plan)
              let moved = Expect.wantSome (step model next).Notebook "the notebook moves again"
              Expect.isNonEmpty (agents model) "with its questions"
              Expect.isEmpty moved.Pending "and the notes, now told, are gone"
          }

          test "after a turn page: the scene, the clue on offer and each running clock are asked about" {
              let model = fake (fun _ _ -> no) (Ok plan)
              let result = step model (story (Some notebook) [ "We search the beach.", "They find nothing." ])
              Expect.equal (agents model) [ "scenecheck"; "cluecheck"; "hindercheck" ] "in this order"
              let asked = model.Asked |> Seq.map snd |> Seq.toList
              Expect.stringContains asked[1] "Clue: clue-on-the-beach" "the clue at the party's place"

              Expect.stringContains
                  asked[1]
                  "The page the player read: fresh words for page 1"
                  "the page as told (#303)"

              Expect.isFalse (asked[0].Contains "fresh words") "the scene check reads the beat only"
              Expect.isFalse (asked |> List.exists _.Contains("clue-tam-carries")) "one clue of a secret at a time"
              Expect.isFalse (asked |> List.exists _.Contains("clue-in-the-mill")) "never the clue in the mill"
              Expect.stringContains asked[0] "The player wrote: We search the beach." "the player's words"
              Expect.stringContains asked[0] "What happened: They find nothing." "and the beat"
              let after = Expect.wantSome result.Notebook "the clock waited: a change to record"
              Expect.equal after.Clocks[0].Waited 1 "one page waited"
              Expect.equal after.Secrets notebook.Secrets "nothing found"
              Expect.equal after.Scene notebook.Scene "the scene is still open"
          }

          test "after a failed look the clues are still asked about: one that slips out is recorded (#382, #303)" {
              let played = story (Some notebook) [ "We search the beach.", "They find nothing." ]

              let search: PlannedAction =
                  { Actor = CharacterId "mira"
                    Intent = "Mira searches the beach"
                    Kind = Check("dusk", SkillCheck Perception, Hard, Normal, None) }

              let rolls = (Mechanics.run (Rng.fixedRolls [ 1 ]) (Evolve.ofPages played) [ search ]).Rolls

              let pages =
                  played |> List.map (fun page -> if page.Number = 0 then page else { page with Rolls = rolls })

              let model = fake (fun _ _ -> yes) (Ok plan)
              let result = step model pages
              Expect.isTrue (agents model |> List.contains "cluecheck") "asked"

              Expect.isTrue
                  ((Expect.wantSome result.Notebook "a change").Secrets
                   |> List.exists (fun secret -> secret.Clues |> List.exists _.FoundOn.IsSome))
                  "recorded"
          }

          test "a plan is set back only at the hinder question's own threshold" {
              let sure share = Some(Map [ "YES", share; "NO", 1.0 - share ])

              let waitedAfter share =
                  let model = fake (fun agent _ -> if agent = "hindercheck" then sure share else no) (Ok plan)
                  let result = step model (story (Some notebook) [ "We watch Tam.", "Tam goes about his day." ])
                  (Expect.wantSome result.Notebook "a change").Clocks[0].Waited

              Expect.equal (waitedAfter 0.9) 1 "0.9 is not enough: the clock waits on"
              Expect.equal (waitedAfter 0.97) 0 "0.97 is: its wait starts again"

              let found =
                  fake
                      (fun agent text ->
                          if agent = "cluecheck" && text.Contains "clue-on-the-beach" then sure 0.9 else no)
                      (Ok plan)

              let after = step found (story (Some notebook) [ "We search the sand.", "They dig up a keel." ])

              Expect.equal
                  ((Expect.wantSome after.Notebook "a change").Secrets[0].Clues |> List.map _.FoundOn)
                  [ Some 1; None; None ]
                  "a clue is still found at 0.9"
          }

          test "a clue the page gave is marked found; the plotter is not asked while nothing is missing" {
              let model =
                  fake
                      (fun agent text -> if agent = "cluecheck" && text.Contains "clue-on-the-beach" then yes else no)
                      (Ok plan)

              let result = step model (story (Some notebook) [ "We search the sand.", "They dig up a keel." ])
              let after = Expect.wantSome result.Notebook "a change"

              Expect.equal
                  (after.Secrets[0].Clues |> List.map _.FoundOn)
                  [ Some 1; None; None ]
                  "the beach clue, on page 1"

              Expect.isFalse (agents model |> List.contains "plan") "no plan"
              Expect.isFalse (agents model |> List.contains "scene") "no scene"
          }

          test "the page after a clue is found its secret is not asked about; the page after that, its next clue is" {
              let found =
                  { notebook with
                      Secrets =
                          [ { notebook.Secrets.Head with
                                Clues =
                                    { notebook.Secrets.Head.Clues.Head with
                                        FoundOn = Some 1 }
                                    :: notebook.Secrets.Head.Clues.Tail } ] }

              let turns count = [ for _ in 1..count -> "We wait.", "They wait on the beach." ]
              let model = fake (fun _ _ -> no) (Ok plan)

              // The notebook as it stood after page 1; page 2 is the page just written.
              let afterPageOne count =
                  story (Some notebook) (turns count)
                  |> List.map (fun page -> if page.Number = 1 then { page with Plotted = Some found } else page)

              step model (afterPageOne 2) |> ignore
              Expect.isFalse (agents model |> List.contains "cluecheck") "page 2: the secret rests"

              let later = fake (fun _ _ -> no) (Ok plan)
              step later (afterPageOne 3) |> ignore

              let asked =
                  later.Asked |> Seq.filter (fun (agent, _) -> agent = "cluecheck") |> Seq.map snd |> Seq.toList

              Expect.equal asked.Length 1 "page 3: one clue again"

              Expect.stringContains
                  asked.Head
                  "Clue: clue-tam-carries"
                  "the next one within reach (the mill is elsewhere)"
          }

          test "an answered scene is closed and the plotter writes only the next one" {
              let model = fake (fun agent _ -> if agent = "scenecheck" then yes else no) (Ok plan)
              let result = step model (story (Some notebook) [ "We leave.", "They walk away for good." ])
              Expect.equal (List.last (agents model)) "scene" "the scene-only call"
              Expect.isFalse (agents model |> List.contains "plan") "not the whole plan"
              let after = Expect.wantSome result.Notebook "a change"

              Expect.equal
                  after.Scene
                  (Some
                      { Question = "planned-question?"
                        Endings = [ "planned-ending" ]
                        Began = 1 })
                  "the new scene, written after page 1"

              Expect.equal after.Pending [ SceneOver "scene-question?" ] "the Resolver is told the old one is over"
              Expect.equal after.Secrets notebook.Secrets "the secrets are left alone"
              let prompt = model.Asked |> Seq.last |> snd
              Expect.stringContains prompt "its question was: scene-question?" "the plotter is told what ended"
          }

          test "a plotter that fails costs only its words: the notebook as code moved it is recorded" {
              let model = fake (fun agent _ -> if agent = "scenecheck" then yes else no) (Error "the model said no")
              let result = step model (story (Some notebook) [ "We leave.", "They walk away for good." ])
              let after = Expect.wantSome result.Notebook "still recorded"
              Expect.isNone after.Scene "the scene is closed, with none to replace it yet"
              Expect.equal after.Clocks[0].Waited 1 "the clock still waited"
              Expect.equal result.Problem (Some "the model said no") "the reason is reported"
              Expect.isTrue (Notebook.needs Set.empty after).Scene "so the plotter is asked again after the next page"
          }

          test "a refused redraft is refused again after the next page: the closed questions are remembered (#201)" {
              // The plotter keeps drafting the question that was closed.
              let again: Plot.Plan =
                  { plan with
                      Scene =
                          { Question = "Scene-question?"
                            Endings = [ "planned-ending" ] } }

              let model = fake (fun agent _ -> if agent = "scenecheck" then yes else no) (Ok again)
              let turns = [ "We leave.", "They walk away for good."; "We go on.", "They go on down the road." ]
              let first = step model (story (Some notebook) (List.truncate 1 turns))
              let closed = Expect.wantSome first.Notebook "a change"
              Expect.isNone closed.Scene "the redraft of the closed question is refused"

              let pages =
                  story (Some notebook) turns
                  |> List.mapi (fun index page -> if index = 1 then { page with Plotted = Some closed } else page)

              let second = step model pages
              let after = Expect.wantSome second.Notebook "the clocks moved: a change"
              Expect.isNone after.Scene "the same redraft after the next page is refused too"

              Expect.isFalse
                  (after.Pending |> List.exists _.IsSceneOver)
                  "the Resolver was told once that the scene is over: the note is not carried from page to page"

              let prompt = model.Asked |> Seq.filter (fun (agent, _) -> agent = "scene") |> Seq.last |> snd

              Expect.stringContains
                  prompt
                  "its question was: scene-question?"
                  "and the plotter is told again what ended"
          }

          test "a plotter that never answers costs only its words: the notebook as code moved it is recorded (#191)" {
              let model = fake (fun agent _ -> if agent = "scenecheck" then yes else no) (Ok plan)
              // Never answers, and does not listen to its token either.
              let silent = TaskCompletionSource<Result<Plot.Plan, string>>().Task

              let calls =
                  { model.Calls with
                      Plan = fun _ _ _ -> silent
                      Scene = fun _ _ -> TaskCompletionSource<Result<Plot.NextScene, string>>().Task }

              let pages = story (Some notebook) [ "We leave.", "They walk away for good." ]

              let result =
                  (PlotStep.plotStepWithin (System.TimeSpan.FromMilliseconds 50.0) calls pages CancellationToken.None)
                      .WaitAsync(System.TimeSpan.FromSeconds 10.0)
                      .GetAwaiter()
                      .GetResult()

              let after = Expect.wantSome result.Notebook "still recorded"
              Expect.isNone after.Scene "the scene is closed, with none to replace it yet"
              Expect.equal after.Clocks[0].Waited 1 "the clock still waited"
              Expect.isSome result.Problem "the deadline is reported"
          }

          test "a call's own timeout (an HttpClient's) is a problem, not a cancellation (#191)" {
              let model = fake (fun agent _ -> if agent = "scenecheck" then yes else no) (Ok plan)
              let timedOut () = raise (TaskCanceledException "the request timed out")

              let calls =
                  { model.Calls with
                      Plan = fun _ _ _ -> timedOut ()
                      Scene = fun _ _ -> timedOut () }

              let result =
                  (PlotStep.plotStep
                      calls
                      (story (Some notebook) [ "We leave.", "They walk away for good." ])
                      CancellationToken.None)
                      .GetAwaiter()
                      .GetResult()

              let after = Expect.wantSome result.Notebook "still recorded"
              Expect.equal after.Clocks[0].Waited 1 "the clock still waited"
              Expect.isSome result.Problem "the timeout is reported"
          }

          test "the caller's deadline passing during the plan keeps the moved notebook (#191)" {
              let model = fake (fun agent _ -> if agent = "scenecheck" then yes else no) (Ok plan)

              // Never answers, and does not listen to its token either.
              let calls =
                  { model.Calls with
                      Plan = fun _ _ _ -> TaskCompletionSource<Result<Plot.Plan, string>>().Task
                      Scene = fun _ _ -> TaskCompletionSource<Result<Plot.NextScene, string>>().Task }

              use deadline = new CancellationTokenSource(System.TimeSpan.FromMilliseconds 50.0)

              let result =
                  (PlotStep.plotStepWithin
                      (System.TimeSpan.FromMinutes 1.0)
                      calls
                      (story (Some notebook) [ "We leave.", "They walk away for good." ])
                      deadline.Token)
                      .WaitAsync(System.TimeSpan.FromSeconds 10.0)
                      .GetAwaiter()
                      .GetResult()

              let after = Expect.wantSome result.Notebook "still recorded"
              Expect.isNone after.Scene "the scene is closed, with none to replace it yet"
              Expect.equal after.Clocks[0].Waited 1 "the clock still waited"
              Expect.isSome result.Problem "the deadline is reported"
          }

          test "the caller's deadline passing during the questions cancels the step: nothing has moved" {
              let model = fake (fun _ _ -> no) (Ok plan)

              // The questions never answer, and do not listen to their token either.
              let calls =
                  { model.Calls with
                      Odds = fun _ _ _ _ -> TaskCompletionSource<Map<string, float> option list>().Task }

              use deadline = new CancellationTokenSource(System.TimeSpan.FromMilliseconds 50.0)

              let run () =
                  (PlotStep.plotStepWithin
                      (System.TimeSpan.FromMinutes 1.0)
                      calls
                      (story (Some notebook) [ "We wait.", "Nothing." ])
                      deadline.Token)
                      .WaitAsync(System.TimeSpan.FromSeconds 10.0)
                      .GetAwaiter()
                      .GetResult()
                  |> ignore

              Expect.throwsT<System.OperationCanceledException> run "cancelled: no answer, so nothing to move"
              Expect.isEmpty (model.Asked |> Seq.filter (fun (agent, _) -> agent = "plan" || agent = "scene")) "no plan"
          }

          test "a question that throws answers no, and a plotter that throws is a problem, not a crash" {
              let throwing: PlotStep.Plotter =
                  { Odds = fun _ _ _ _ -> failwith "connection refused"
                    Plan = fun _ _ _ -> failwith "connection refused"
                    Scene = fun _ _ -> failwith "connection refused"
                    Arc = None
                    Looks = None
                    Shops = None
                    Ways = None
                    Heal = None }

              let quiet =
                  (PlotStep.plotStep throwing (story (Some notebook) [ "We wait.", "Nothing." ]) CancellationToken.None)
                      .GetAwaiter()
                      .GetResult()

              Expect.equal (quiet.Notebook |> Option.map _.Scene) (Some notebook.Scene) "nothing answered"
              Expect.isNone quiet.Problem "the plotter was not needed"

              let opening =
                  (PlotStep.plotStep throwing (story None []) CancellationToken.None).GetAwaiter().GetResult()

              Expect.isNone opening.Notebook "nothing to record"
              Expect.equal opening.Problem (Some "transport: connection refused") "the reason"
          }

          test "a clue whose holder is lost is written for a new one (#486), and only then is it asked" {
              let asked = ConcurrentQueue<string list * string>()

              let healing (answers: string list) =
                  let model = fake (fun _ _ -> no) (Ok plan)
                  asked.Clear()

                  { model with
                      Calls =
                          { model.Calls with
                              Heal =
                                  Some(fun holders prompt _ ->
                                      let answer = answers[min asked.Count (answers.Length - 1)]
                                      asked.Enqueue(holders, prompt)

                                      Task.FromResult(
                                          Ok({ Holder = holders.Head; Clue = answer }: Healing.HealDraft.Clue)
                                      )) } }

              let pages events =
                  match story (Some notebook) [ "We wait.", "A wave breaks." ] with
                  | [ opening; page ] ->
                      [ { opening with
                            Plotted =
                                Some
                                    { notebook with
                                        // The beach has a clue of the same secret: it is free here.
                                        Secrets =
                                            [ { notebook.Secrets.Head with
                                                  Clues = notebook.Secrets.Head.Clues.Tail } ] } }
                        { page with Events = events } ]
                  | other -> other

              let clueOf (result: PlotStep.PlotStep) =
                  (Expect.wantSome result.Notebook "a notebook").Secrets.Head.Clues |> List.last

              let dead = [ LifeChanged(tam, Dead) ]

              let whole = step (healing [ "new-words" ]) (pages [])
              Expect.isEmpty asked "nobody is lost: no call"
              Expect.isNone whole.Problem "no problem"

              let healed = step (healing [ "new-words" ]) (pages dead)
              Expect.equal asked.Count 1 "one call"
              Expect.equal (clueOf healed).Text "new-words" "the new words"
              Expect.equal (clueOf healed).Was (Some "clue-tam-carries") "in place of the old"
              let holders, prompt = Seq.head asked
              Expect.equal (clueOf healed |> _.Site |> Healing.siteId) holders.Head "the new holder"
              Expect.isFalse (List.contains "person:old-tam" holders) "never the dead"

              for words in [ "hidden-truth-of-the-ferry"; "clue-tam-carries"; "is dead"; "clue-in-the-mill" ] do
                  Expect.stringContains prompt words "what the writer needs"

              let retried = step (healing [ "clue-tam-carries"; "new-words" ]) (pages dead)
              Expect.equal asked.Count 2 "the old words are refused once"
              Expect.stringContains (asked |> Seq.last |> snd) "PROBLEMS" "and it is told why"
              Expect.equal (clueOf retried).Text "new-words" "then it moves"

              let refused = step (healing [ "clue-tam-carries" ]) (pages dead)
              Expect.stringContains (Expect.wantSome refused.Problem "a line for the log") "not moved" "refused twice"

              match pages dead with
              | [ opening; page ] ->
                  step (healing [ "new-words" ]) [ opening; { page with Round = Some 1 } ] |> ignore
                  Expect.isEmpty asked "not after a fight's round"
              | _ -> ()

              let throwing =
                  { (healing []).Calls with
                      Heal = Some(fun _ _ _ -> failwith "connection refused") }

              let broken = (PlotStep.plotStep throwing (pages dead) CancellationToken.None).GetAwaiter().GetResult()

              Expect.stringContains
                  (Expect.wantSome broken.Problem "a line for the log")
                  "connection refused"
                  "a fault costs only the move"
          }

          test "a healed clue's schema offers the holders it was given" {
              let holders = (parse (Schema.healedClue [ "person:wren"; "place:mill" ])).ToJsonString()
              Expect.stringContains holders "[\"person:wren\",\"place:mill\"]" "a closed choice"
          }

          test "after a round page nothing is asked and nothing moves" {
              let model = fake (fun _ _ -> yes) (Ok plan)
              let pages = story (Some notebook) [ "We fight.", "Steel rings." ]
              let fight = [ pages[0]; { pages[1] with Round = Some 1 } ]
              let result = step model fight
              Expect.isEmpty (agents model) "no call"
              Expect.isNone result.Notebook "nothing to record"
          }

          test "with the notebook empty and switched off elsewhere, a story with no pages records nothing" {
              let model = fake (fun _ _ -> yes) (Ok plan)
              let result = step model []
              Expect.isNone result.Notebook "nothing"
              Expect.isEmpty (agents model) "no call"
          }

          test "the plan's schema names only non-players and always offers nobody as a clock's owner" {
              let withTam = Schema.plan world
              Expect.stringContains withTam "\"WithPerson\"" "a clue can be with a person"
              Expect.stringContains withTam "[\"nobody\",\"old-tam\"]" "the owner enum"
              Expect.isFalse (withTam.Contains "\"mira\"") "never a party member"
              let root = parse withTam
              let properties = root["properties"] |> nonNull

              let cap (name: string) =
                  let list = properties[name] |> nonNull
                  list["maxItems"] |> nonNull |> _.GetValue<int>()

              Expect.equal (cap "Secrets") Notebook.maxOpenSecrets "secrets capped"
              Expect.equal (cap "Clocks") Notebook.maxRunningClocks "clocks capped"

              let alone = Schema.plan (Evolve.fold Evolve.empty opening)
              Expect.isFalse (alone.Contains "\"WithPerson\"") "nobody to hold a clue yet"
              Expect.stringContains alone "[\"nobody\"]" "a clock still has a shape"
              Expect.stringContains alone "\"AtPlace\"" "and a clue a place"
              Expect.stringContains Schema.nextScene "\"Endings\"" "the scene alone"
          }

          test "a plan in the schema's shape reads back" {
              let reply =
                  """{"Secrets":[{"Truth":"t","Clues":[{"Clue":"c","Where":{"AtPlace":{"place":"old-mill"}}},{"Clue":"d","Where":{"Anywhere":{"how":"a rumour"}}}]}],"Clocks":[{"Name":"n","Owner":"nobody","Wants":"w","Steps":["a","b"],"Pace":"Steady"}],"Scene":{"Question":"q?","Endings":["e"]}}"""

              let read = Expect.wantOk (Json.deserialize<Plot.Plan> reply) "reads"
              Expect.equal read.Clocks[0].Owner (OwnerId "nobody") "the owner"
              Expect.equal read.Clocks[0].Pace ClockPace.Steady "the pace"
              Expect.equal read.Secrets[0].Clues[0].Where (AtPlace mill) "a site"
              Expect.equal read.Secrets[0].Clues[1].Where (Anywhere "a rumour") "another"
          } ]
