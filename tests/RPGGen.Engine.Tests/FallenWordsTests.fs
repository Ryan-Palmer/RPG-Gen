/// #385: the same on a turn page (`Mechanics.hideUnable`, `Commands.turnSaid`), at the end of the file.
/// #115: on a round page the Resolver and the Narrator read the party's orders (`Commands.roundSaid`), never the
/// player's words, and nothing of a member who could not act as the round began (`Mechanics.hideFallen`). The
/// requests are built as `Pipeline` builds them.
module RPGGen.Engine.Tests.FallenWordsTests

open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"

/// The compass opening with Mira down.
let private miraDown =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold (Evolve.fold Evolve.empty events) [ LifeChanged(miraId, Down) ]
    | Error errors -> failwithf "%A" errors

let private order actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

[<Tests>]
let tests =
    testList
        "fallen words (#115)"
        [ test "the round's requests carry the orders of those who can act, not the words or a downed member's order" {
              // Words that gave Mira an act, as the 12-13 Dec runs had them; an order for her (a first round's
              // exploration Interpreter can give one), Bram's default, and a foe's order.
              let input = "Bram holds the line while Mira slips round behind the wolves and stabs at one."

              let orders =
                  [ order bramId "Bram keeps on guard" (Dodge "no order given")
                    order miraId "Mira stabs at the wolf" (Attack(wolfId, None))
                    order wolfId "Wolf attacks Bram" (Attack(bramId, None)) ]

              let rolls =
                  [ Unrolled bramId
                    DeathSave(
                        miraId,
                        { Faces = [ 12 ]
                          Kept = 12
                          Modifier = 0
                          Total = 12
                          Advantage = Normal },
                        { Successes = 1; Failures = 0 }
                    )
                    Refused(miraId, Mechanics.fallenReason miraDown.Characters[miraId]) ]

              let said = Commands.roundSaid miraDown orders
              Expect.equal said "Bram keeps on guard." "Bram's order alone: no foe's, no Mira's, not the words"

              let shownActions, shownRolls = Mechanics.hideFallen miraDown orders rolls
              let resolve = Prompts.resolveUser "SLICE" said shownActions (Slice.rolls miraDown shownRolls) []
              let narrate = Prompts.narrateUser "SLICE" said "BEAT" [] []

              for request in [ resolve; narrate ] do
                  Expect.isFalse (request.Contains "stabs") "no act of Mira's"
                  Expect.isFalse (request.Contains input) "not the player's words"

              Expect.isFalse (resolve.Contains "cannot do this") "no refusal line for the Resolver to read as a try"
              Expect.stringContains resolve "death saving throw" "Mira's turn is still told"
          } ]

/// Answers with `reply` and keeps each request's user prompt.
let private recording (reply: string) =
    let requests = ResizeArray<string>()

    let keep (messages: ChatMessage seq) = requests.Add(messages |> Seq.map _.Text |> String.concat "\n")

    requests,
    { new IChatClient with
        member _.GetResponseAsync(messages, _, _) =
            keep messages
            Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))

        member _.GetStreamingResponseAsync(messages, options, ct) =
            keep messages
            (new NarrationTests.StubChat([ reply ]) :> IChatClient).GetStreamingResponseAsync(messages, options, ct)

        member _.GetService(_, _) = null
        member _.Dispose() = () }

/// A turn page on which `input` is read as `acts`, after `setup`: the page, the Resolver's request and the Narrator's.
let private turnAfter (setup: Event list) (input: string) (acts: PlannedAction list) =
    task {
        // Every side question fails (no server there), which keeps its default.
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
        let agent name client = Llm.agent client name "" 0.0f
        let _, interpreter = recording (Json.serialize { Actions = acts })

        let resolved, resolver =
            recording (
                Json.serialize
                    { Newcomer = None
                      Beat = "The rain falls."
                      Time = Moments 6
                      Ops = []
                      Illustration = { Shot = "The beach"; Mood = "grim" }
                      Summary = "It rained." }
            )

        let narrated, narrator = recording "The rain falls on them both."

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = agent "interpreter" interpreter
                Resolver = agent "resolver" resolver
                Narrator = agent "narrator" narrator }

        let opening =
            { NotebookPromptTests.blank 0 with
                Events = setup
                Narration = "The rain falls." }

        let! page = Pipeline.turn engine PipelineTests.header [ opening ] input ignore CancellationToken.None
        return Expect.wantOk page "played", Seq.exactlyOne resolved, Seq.exactlyOne narrated
    }

let private compass = Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A")

[<Tests>]
let turnPages =
    testList
        "fallen words on a turn page (#385)"
        [ testTask "a downed member's act reaches neither writer; the other's does, and the page keeps both" {
              let input = "Bram searches the wreck while Mira reaches for the sword."

              let acts =
                  [ order bramId "Bram searches the wreck" (NoRoll "ordinary")
                    order miraId "Mira reaches for the sword" (NoRoll "ordinary") ]

              let! page, resolve, narrate = turnAfter (compass @ [ LifeChanged(miraId, Down) ]) input acts

              for request: string in [ resolve; narrate ] do
                  Expect.isFalse (request.Contains "reaches for the sword") "no act of Mira's"
                  Expect.stringContains request "Bram searches the wreck" "Bram's act"
                  Expect.stringContains request "CANNOT ACT: Mira (unconscious)." "her state is named"

              Expect.isFalse (resolve.Contains "cannot act right now") "no refusal to read as a try"
              Expect.equal page.Input input "the page keeps the words"
              Expect.equal page.Actions acts "and both acts"

              Expect.contains
                  page.Rolls
                  (Refused(miraId, "Mira cannot act right now"))
                  "and the refusal, for the DM screen"
          }

          testTask "with nobody able to act the writers are told so, not the words" {
              let fallen = [ LifeChanged(miraId, Dead); ConditionAdded(bramId, Stunned, None) ]

              let! _, resolve, narrate =
                  turnAfter
                      (compass @ fallen)
                      "Bram pulls a blade of light from the void while Mira cheers."
                      [ order bramId "Bram pulls a blade of light" (NoRoll "ordinary")
                        order miraId "Mira cheers him on" (NoRoll "ordinary") ]

              for request: string in [ resolve; narrate ] do
                  Expect.isFalse (request.Contains "blade of light") "not the words"
                  Expect.stringContains request "Nobody in the party can act." "nobody"
                  Expect.stringContains request "Mira (dead)" "Mira"
                  Expect.stringContains request "Bram (stunned)" "Bram"
          }

          testTask "a downed member's act alone does not make the other unable" {
              let! _, resolve, narrate =
                  turnAfter
                      (compass @ [ LifeChanged(miraId, Down) ])
                      "Mira drinks from a dark pool."
                      [ order miraId "drinks from a dark pool" (NoRoll "ordinary") ]

              for request: string in [ resolve; narrate ] do
                  Expect.isFalse (request.Contains "dark pool") "no act of Mira's"
                  Expect.stringContains request "Nothing for those who can act." "Bram can"
          }

          test "the acts left carry their actors' names; the dead are named only when given an act" {
              let acts =
                  [ order bramId "moves toward the wreck" (NoRoll "ordinary")
                    order miraId "Mira stands" (NoRoll "ordinary") ]

              let outcome = Mechanics.run (Rng.fixedRolls []) miraDown acts

              Expect.equal
                  (Commands.turnSaid miraDown outcome acts "WORDS")
                  "Bram: moves toward the wreck."
                  "Bram's, by name"

              let miraDead = Evolve.fold miraDown [ LifeChanged(miraId, Dead) ]
              Expect.equal (Prompts.unableNote miraDead miraDead [ bramId ]) "" "not on every later page"
              Expect.stringContains (Prompts.unableNote miraDead miraDead [ miraId ]) "Mira (dead)" "given an act"
          }

          testTask "with everyone able to act the words are sent as typed" {
              let input = "Bram searches the wreck, whistling."

              let! _, resolve, narrate =
                  turnAfter compass input [ order bramId "Bram searches the wreck" (NoRoll "ordinary") ]

              for request: string in [ resolve; narrate ] do
                  Expect.stringContains request input "as typed"
                  Expect.isFalse (request.Contains "CANNOT ACT") "no note"
          }

          test "a rest asked by a downed member is still told" {
              let rest = order miraId "Mira sleeps till dawn" (TakeRest LongRest)
              let outcome = Mechanics.run (Rng.fixedRolls []) miraDown [ rest ]
              let shown, _ = Mechanics.hideUnable miraDown outcome [ rest ]
              Expect.equal shown [ rest ] "kept"
          } ]
