/// Dangers in play (#286, docs/design/dangers.md) with a fake model: the plot step's questions, the Resolver's note on each page, and the turn that ends with the fight.
module RPGGen.Engine.Tests.DangerStepTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private yes = Some(Map [ "YES", 1.0; "NO", 0.0 ])
let private no = Some(Map [ "YES", 0.0; "NO", 1.0 ])

/// The compass opening with a Hostile wolf on the beach.
let private setup =
    let wolf: Op =
        CreateCharacter
            { Name = "Grey Wolf"
              Concept = "a hungry wolf"
              Pronouns = Some Pronouns.It
              Visual = "a lean grey wolf"
              Description = "a lean grey wolf"
              StatBlock = Some "wolf"
              Attitude = Hostile
              Place = Place "here"
              Carrying = [] }

    Expect.wantOk (Samples.withSetup [ wolf ] { blank 0 with Events = opening }) "the wolf is made"
    |> _.Events

let private foeId =
    setup
    |> List.pick (fun event ->
        match event with
        | CharacterCreated made when made.Name = "Grey Wolf" -> Some made.Id
        | _ -> None)

/// A notebook that lacks nothing, so the plotter is not asked.
let private full =
    { notebook with
        Clocks =
            [ { Name = "the-other"
                Owner = None
                Steps = [ "it wakes"; "it walks" ]
                Filled = 1
                Every = 9
                Waited = 0
                Stopped = false } ] }

let private withDanger stage =
    { full with
        Danger = Some { Foe = foeId; Stage = stage } }

let private pagesWith events (plotted: DmNotebook) =
    [ { blank 0 with
          Events = events
          Plotted = Some plotted } ]

let private turnPage number : Page =
    { blank number with
        Input = "We bar the door."
        Beat = "beat-of-the-page"
        Narration = "words-of-the-page"
        Summary = "summary-of-the-page" }

type private Fake =
    { Asked: ConcurrentQueue<string * string>
      Calls: PlotStep.Plotter }

let private fake (sayYes: string -> bool) =
    let asked = ConcurrentQueue<string * string>()

    { Asked = asked
      Calls =
        { Odds =
            fun agent _ question _ ->
                asked.Enqueue(agent, question [ "YES"; "NO" ])
                let answer = if sayYes agent then yes else no
                Task.FromResult [ answer; answer ]
          Plan = fun _ _ _ -> Task.FromResult(Error "no plan")
          Scene = fun _ _ -> Task.FromResult(Error "no scene")
          Arc = None
          Looks = None
          Shops = None
          Ways = None } }

let private agents (model: Fake) =
    model.Asked
    |> Seq.map fst
    |> Seq.filter (fun agent -> List.contains agent [ "threatcheck"; "enemycheck"; "answercheck" ])
    |> Seq.toList

let private step (model: Fake) pages =
    (PlotStep.plotStep model.Calls pages CancellationToken.None).GetAwaiter().GetResult()

let private stage (result: PlotStep.PlotStep) = result.Notebook |> Option.bind _.Danger |> Option.map _.Stage

let private agent name client = Llm.agent client name "" 0.0f

/// Answers every request with `reply` and keeps what it was asked.
let private answering (asked: ConcurrentQueue<string>) (reply: string) =
    { new IChatClient with
        member _.GetResponseAsync(messages, _, _) =
            messages |> Seq.iter (fun message -> asked.Enqueue message.Text)
            Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))

        member _.GetStreamingResponseAsync(_, _, _) = failwith "not streamed"
        member _.GetService(_, _) = null
        member _.Dispose() = () }

/// A turn under this notebook: the page, and all the Resolver was asked.
let private turnWith kind (plotted: DmNotebook) ops =
    task {
        // Every side question fails (no server there), which keeps its default.
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
        let engine = Shared.create http Llm.defaults
        let resolverAsked = ConcurrentQueue<string>()

        let resolution: Resolution =
            { Beat = "Bram waits."
              Time = Moments 6
              Ops = ops
              Reply = None
              Illustration = { Shot = "Bram waits"; Mood = "grim" }
              Summary = "Bram waits." }

        let engine =
            { engine with
                Notebook = true
                Interpreter =
                    agent
                        "interpreter"
                        (answering
                            (ConcurrentQueue())
                            (Json.serialize
                                { Actions =
                                    [ { Actor = CharacterId "bram"
                                        Intent = "wait"
                                        Kind = kind } ] }))
                Resolver = agent "resolver" (answering resolverAsked (Json.serialize resolution))
                Narrator = agent "narrator" (new NarrationTests.StubChat([ "The rain falls." ])) }

        let! page =
            Pipeline.turn
                engine
                PipelineTests.header
                (pagesWith setup plotted @ [ turnPage 1 ])
                "Bram waits."
                ignore
                CancellationToken.None

        return Expect.wantOk page "played", String.concat "\n" resolverAsked
    }

let private turn plotted ops = turnWith (NoRoll "waiting") plotted ops

[<Tests>]
let tests =
    testList
        "dangers in play (#286)"
        [ test "a foe already there: the page's own words are asked about, and an enemy that threatens is a warning" {
              let model = fake (fun agent -> agent = "threatcheck" || agent = "enemycheck")
              let result = step model (pagesWith setup full @ [ turnPage 1 ])
              Expect.equal (agents model) [ "threatcheck"; "enemycheck" ] "both questions"

              let threat = model.Asked |> Seq.find (fst >> (=) "threatcheck") |> snd
              Expect.stringContains threat "words-of-the-page" "the page as the player read it"
              Expect.isFalse (threat.Contains "beat-of-the-page") "not the beat"
              Expect.equal (stage result) (Some(DangerStage.Warned 1)) "warned on page 1"

              let surly = fake (fun agent -> agent = "threatcheck")
              Expect.isNone (stage (step surly (pagesWith setup full @ [ turnPage 1 ]))) "no enemy: no warning"
          }

          test "no foe there: no question, no call" {
              let model = fake (fun _ -> true)
              step model (pagesWith opening full @ [ turnPage 1 ]) |> ignore
              Expect.isEmpty (agents model) "nothing asked"
          }

          test "after the warning, only a sure no to the answer question brings the strike" {
              let pages = pagesWith setup (withDanger (DangerStage.Warned 0)) @ [ turnPage 1 ]
              let ignored = fake (fun _ -> false)
              Expect.equal (stage (step ignored pages)) (Some(DangerStage.Striking(0, 0))) "it strikes next"
              Expect.equal (agents ignored) [ "answercheck" ] "one question"
              let asked = ignored.Asked |> Seq.find (fst >> (=) "answercheck") |> snd
              Expect.stringContains asked "We bar the door." "the player's words"

              let answered = fake (fun agent -> agent = "answercheck")
              Expect.equal (stage (step answered pages)) (Some(DangerStage.Over 1)) "answered: let go"

              let broken =
                  { ignored.Calls with
                      Odds = fun _ _ _ _ -> Task.FromResult [ None; None ] }

              Expect.equal
                  (stage (step { ignored with Calls = broken } pages))
                  (Some(DangerStage.Over 1))
                  "no odds: let go"
          }

          testTask "the strike page: the Resolver is told, and the fight begins as the page closes" {
              let! (page: Page), (asked: string) = turn (withDanger (DangerStage.Striking(0, 0))) []
              Expect.stringContains asked "attacks as this page ends" "told"

              let fight =
                  page.Events
                  |> List.tryPick (fun event ->
                      match event with
                      | FightBegan fight -> Some fight
                      | _ -> None)

              let fight = Expect.wantSome fight "a fight began"
              Expect.isTrue (fight.Order |> List.exists (fun one -> one.Id = foeId)) "with the wolf"
              Expect.isNone page.Round "round 1 is the next page"
              Expect.isEmpty (page.Events |> List.filter _.IsDamaged) "no blow has landed"
          }

          testTask "a strike page on which the party does what was asked ends in no fight (#492)" {
              let! (page: Page), (asked: string) =
                  turnWith (NoRoll Dangers.ObeyedReason) (withDanger (DangerStage.Striking(0, 0))) []

              Expect.stringContains asked "DANGER OVER" "the Resolver is told"
              Expect.isFalse (asked.Contains "attacks as this page ends") "and not of an attack"
              Expect.isFalse (page.Events |> List.exists _.IsFightBegan) "no fight"
              Expect.isTrue (Dangers.obeyed page.Actions) "the page keeps it"
          }

          test "a foe who can speak says what they want before they strike, and a wolf does not (#492)" {
              let pages = pagesWith setup (withDanger (DangerStage.Warned 0))
              let world = Evolve.ofPages pages

              let note block strikes =
                  let foe =
                      { world.Characters[foeId] with
                          StatBlock = block }

                  let world =
                      { world with
                          Characters = world.Characters.Add(foeId, foe) }

                  NotebookPrompts.notebookNote world pages strikes false

              let speaks = "say aloud what they want"

              for block in [ Some "guard"; Some "bandit"; None ] do
                  Expect.stringContains (note block false) speaks $"{block} speaks"

              Expect.isFalse ((note (Some "wolf") false).Contains speaks) "a wolf does not"
              Expect.stringContains (note (Some "wolf") false) "close and ready. No blow lands" "its note is as before"
              Expect.isFalse ((note (Some "guard") true).Contains speaks) "nor anybody on the strike page"

              Expect.stringContains
                  (note (Some "guard") true)
                  "or did what it asked"
                  "but doing what they asked stops them"

              let failedRoll = "even if a roll failed"
              Expect.stringContains (note (Some "guard") true) failedRoll "whatever the dice said"
              Expect.isFalse ((note (Some "wolf") true).Contains failedRoll) "a wolf's strike note is as before"

              Expect.stringContains
                  (note (Some "wolf") true)
                  "(they got away, or won it over)"
                  "and a wolf asks nothing"
          }

          testTask "the answer page never ends in a fight, nor a strike page on which the foe is won over" {
              let! (warned: Page), (asked: string) = turn (withDanger (DangerStage.Warned 0)) []
              Expect.stringContains asked "moment to answer" "the answer page's note"
              Expect.isFalse (warned.Events |> List.exists _.IsFightBegan) "no fight"

              let! (calmed: Page), _ =
                  turn (withDanger (DangerStage.Striking(0, 0))) [ SetAttitude(foeId, Indifferent) ]

              Expect.isFalse (calmed.Events |> List.exists _.IsFightBegan) "won over: no fight"
          }

          testTask "a strike page that puts the foe out of action, or pays, ends in no fight" {
              for name, ops in
                  [ "asleep", [ AddCondition(foeId, Unconscious, Some 60) ]
                    "tied", [ AddCondition(foeId, Restrained, Some 60) ]
                    "captured", [ SetTag(Character foeId, "captured") ]
                    "paid", [ ChangeGold(CharacterId "bram", -1) ] ] do
                  let! (page: Page), (_: string) = turn (withDanger (DangerStage.Striking(0, 0))) ops
                  Expect.isEmpty page.Rejected $"{name}: the op was accepted"
                  Expect.isFalse (page.Events |> List.exists _.IsFightBegan) $"{name}: no fight"
          }

          test "a notebook with no danger is stored as before" {
              Expect.isFalse ((Json.serialize full).Contains "Danger") "the field is left out"
              let read = Json.deserialize<DmNotebook>(Json.serialize (withDanger (DangerStage.Striking(3, 1))))
              Expect.equal read (Ok(withDanger (DangerStage.Striking(3, 1)))) "and a danger round-trips"
          } ]
