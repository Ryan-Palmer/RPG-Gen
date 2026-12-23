/// Dangers in play (#286, docs/design/dangers.md) with a fake model: the plot step's questions, the foe a filled clock
/// brings, the Resolver's note on each page, and the turn that ends with the fight.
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
              Visual = "a lean grey wolf"
              Description = "a lean grey wolf"
              StatBlock = Some "wolf"
              Attitude = Hostile
              Place = Place "here"
              Carrying = [] }

    let world = Evolve.fold Evolve.empty opening
    opening @ snd (ArcStep.codeMade 1UL world [ wolf ])

let private foeId =
    setup
    |> List.pick (fun event ->
        match event with
        | CharacterCreated made when made.Name = "Grey Wolf" -> Some made.Id
        | _ -> None)

/// A clock one step from its end.
let private clock: ProgressClock =
    { Name = "the-hunt"
      Owner = None
      Steps = [ "it wakes"; "it finds the party's fire" ]
      Comes = Some(Arrival.Nobody NoFoe.Hazard)
      Filled = 1
      Every = 1
      Waited = 0
      Stopped = false }

/// A notebook that lacks nothing, so the plotter is not asked.
let private full =
    { notebook with
        Clocks =
            [ { clock with
                  Every = 9
                  Name = "the-other" } ] }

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
          Looks = None } }

let private agents (model: Fake) =
    model.Asked
    |> Seq.map fst
    |> Seq.filter (fun agent -> List.contains agent [ "threatcheck"; "enemycheck"; "answercheck" ])
    |> Seq.toList

let private step (model: Fake) pages =
    (PlotStep.plotStep model.Calls pages CancellationToken.None).GetAwaiter().GetResult()

let private stage (result: PlotStep.PlotStep) = result.Notebook |> Option.bind _.Danger |> Option.map _.Stage

let private boar =
    { Name = "Bristling Boar"
      Look = "a huge black boar"
      Kind = FoeKind "wolf" }

/// `full` with the clock about to fill, and this in its `Comes`.
let private filling comes =
    { full with
        Clocks = [ { clock with Comes = comes } ] }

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
let private turn (plotted: DmNotebook) ops =
    task {
        // Every side question fails (no server there), which keeps its default.
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
        let engine = Shared.create http Llm.defaults
        let resolverAsked = ConcurrentQueue<string>()

        let resolution: Resolution =
            { Beat = "Bram waits."
              Time = Moments 6
              Ops = ops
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
                                        Kind = NoRoll "waiting" } ] }))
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

          test
              "a clock that fills with a new foe brings one: a note asks for the warning, and it is made once a page shows it" {
              let model = fake (fun _ -> false)
              let ready = filling (Some(Arrival.NewFoe boar))
              let result = step model (pagesWith opening ready @ [ turnPage 1 ])
              Expect.isEmpty (agents model) "no question, no call"
              let after = Expect.wantSome result.Notebook "recorded"
              Expect.isEmpty after.Pending "not also told as something away from the party"
              let world = Evolve.fold (Evolve.fold Evolve.empty opening) (result.Arc @ [ NotebookUpdated after ])

              Expect.isFalse
                  (world.Characters.Values |> Seq.exists (fun one -> one.Name = "Bristling Boar"))
                  "not made yet"

              match after.Danger |> Option.map _.Stage with
              | Some(DangerStage.Coming(threat, 0, Some make)) ->
                  Expect.equal (threat, make.Name) ("it finds the party's fire", "Bristling Boar") "on its way"
              | other -> failtestf "not on its way: %A" other

              let first =
                  { turnPage 1 with
                      Plotted = Some after
                      Arced = Some result.Arc }

              let pages = pagesWith opening ready @ [ first ]
              let note = NotebookPrompts.notebookNote world pages false
              Expect.stringContains note "DANGER: it finds the party's fire" "the clock's last step"
              Expect.stringContains note "Bristling Boar" "and who comes"
              Expect.stringContains note "do not create it" "and who makes it"

              let shows = fake (fun agent -> agent = "threatcheck")
              let second = step shows (pages @ [ turnPage 2 ])
              Expect.equal (stage second) (Some(DangerStage.Warned 2)) "the page showed it"
              Expect.equal (agents shows) [ "threatcheck" ] "no need to ask whether it is an enemy"
              let world = Evolve.fold world second.Arc
              let boar = world.Characters.Values |> Seq.find (fun one -> one.Name = "Bristling Boar")
              Expect.equal (boar.Attitude, boar.Location) (Hostile, world.PartyLocation) "an enemy, here"
              Expect.equal boar.StatBlock (Some "wolf") "with its stat block"

              Expect.equal
                  (second.Notebook |> Option.bind _.Danger |> Option.map _.Foe)
                  (Some boar.Id)
                  "the danger's own"
          }

          test "a clock that fills with a foe the story has brings that one" {
              let result =
                  step
                      (fake (fun _ -> false))
                      (pagesWith setup (filling (Some(Arrival.Someone foeId))) @ [ turnPage 1 ])

              Expect.equal
                  (stage result)
                  (Some(DangerStage.Coming("it finds the party's fire", 0, None)))
                  "the wolf, not made again"
          }

          test "a clock that brings no foe, an arc's front, or a foe too strong keeps today's note" {
              let bear =
                  { boar with
                      Kind = FoeKind "brown-bear" }

              for name, comes in
                  [ "a hazard", Some(Arrival.Nobody NoFoe.Hazard)
                    "a front", None
                    "too strong", Some(Arrival.NewFoe bear)
                    "no enemy", Some(Arrival.Someone(CharacterId "mira")) ] do
                  let result = step (fake (fun _ -> false)) (pagesWith opening (filling comes) @ [ turnPage 1 ])
                  let after = Expect.wantSome result.Notebook "recorded"
                  Expect.equal after.Pending [ Meanwhile "it finds the party's fire" ] $"{name}: today's note"
                  Expect.isNone after.Danger $"{name}: no danger"
          }

          test "the plotter chooses who comes: people the story has, kinds fair to the party, or nobody" {
              let schema = Schema.plan (Evolve.fold Evolve.empty setup)

              for word in [ "Someone"; "NewFoe"; "Nobody"; "Hazard"; "Elsewhere"; "wolf" ] do
                  Expect.stringContains schema $"\"{word}\"" word

              Expect.isFalse (schema.Contains "brown-bear") "too strong for them"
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
                    "paid", [ ChangeGold(CharacterId "bram", -100) ] ] do
                  let! (page: Page), (_: string) = turn (withDanger (DangerStage.Striking(0, 0))) ops
                  Expect.isEmpty page.Rejected $"{name}: the op was accepted"
                  Expect.isFalse (page.Events |> List.exists _.IsFightBegan) $"{name}: no fight"
          }

          test "a notebook with no danger is stored as before" {
              Expect.isFalse ((Json.serialize full).Contains "Danger") "the field is left out"
              let read = Json.deserialize<DmNotebook>(Json.serialize (withDanger (DangerStage.Striking(3, 1))))
              Expect.equal read (Ok(withDanger (DangerStage.Striking(3, 1)))) "and a danger round-trips"
          } ]
