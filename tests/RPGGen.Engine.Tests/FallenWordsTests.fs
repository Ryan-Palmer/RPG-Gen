/// #436: the acts note, at the very end.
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
let recording (reply: string) =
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

/// A turn page on which `input` is read as `acts` and the Resolver asks for `ops`, after `setup`: the page, the
/// Resolver's request and the Narrator's.
let private turnOn (ops: Op list) (pages: Page list) (input: string) (acts: PlannedAction list) emit =
    task {
        // Every side question fails (no server there), which keeps its default.
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
        let agent name client = Llm.agent client name "" 0.0f
        let read, interpreter = recording (Json.serialize { Actions = acts })

        let resolved, resolver =
            recording (
                Json.serialize
                    { Beat = "The rain falls."
                      Time = Moments 6
                      Ops = ops
                      Reply = None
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

        let! page = Pipeline.turn engine PipelineTests.header pages input emit CancellationToken.None
        return Expect.wantOk page "played", Seq.exactlyOne resolved, Seq.exactlyOne narrated, read.Count
    }

let private openingOf (setup: Event list) =
    { NotebookPromptTests.blank 0 with
        Events = setup
        Narration = "The rain falls." }

let private turnWith ops setup input acts = turnOn ops [ openingOf setup ] input acts ignore

let private turnAfter setup input acts =
    task {
        let! page, resolve, narrate, _ = turnWith [] setup input acts
        return page, resolve, narrate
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

/// The compass party down and stable beside a goblin.
let private fallenBeside =
    let goblin =
        CreateCharacter
            { Name = "Goblin"
              Pronouns = Some Pronouns.It
              Concept = "a goblin"
              Visual = "small and green"
              Description = "a goblin"
              StatBlock = Some "goblin-warrior"
              Attitude = Hostile
              Place = Place "here"
              Carrying = [] }

    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let _, met, _ = Decide.applyOps context (Evolve.fold Evolve.empty compass) [ goblin ]

    let fallen =
        [ for id in [ miraId; bramId ] do
              let hero = (Evolve.fold Evolve.empty compass).Characters[id]
              Damaged(id, 9, Slashing, "a blade", { hero.Hp with Current = 0 })
              LifeChanged(id, Down)
              ConditionAdded(id, Unconscious, None)
              DeathSaveRolled(id, DeathSaves.stable) ]

    compass @ met @ fallen

[<Tests>]
let aftermath =
    testList
        "aftermath page (#389)"
        [ testTask
              "after the whole party falls, one page wakes them; code says the words came to nothing, and no writer reads them" {
              let input = "Bram kicks the goblin into the sea."
              let act = order bramId input (NoRoll "ordinary")
              let harm = Damage(bramId, "a last kick", Severity.Nuisance, Bludgeoning)

              let! page, resolve, narrate, read = turnWith [ harm ] fallenBeside input [ act ]

              Expect.equal read 0 "nobody could act, so nobody reads the words for acts"
              Expect.isEmpty page.Actions "none is played"
              Expect.equal page.Input input "the page keeps the words, as its heading"
              Expect.stringStarts page.Narration (Prompts.undone + "\n\n") "and code says that they came to nothing"

              for request: string in [ resolve; narrate ] do
                  Expect.isFalse (request.Contains input) "a writer who reads the words tells them tried"
                  Expect.stringContains request Prompts.nobodyActed "in their place"
                  Expect.stringContains request "is alive and wakes." "who wakes"
                  Expect.stringContains request "AFTERMATH: The whole party had fallen" "what happened"

              let before = Evolve.fold Evolve.empty (fallenBeside)
              let after = Evolve.fold before page.Events

              Expect.isTrue
                  (after.Party |> List.exists (fun id -> Sheet.canAct after.Characters[id]))
                  "somebody can act"

              Expect.isNone after.Combat "no fight"
              Expect.isEmpty page.Requested "the Resolver's harm is gone"

              Expect.isFalse
                  (page.Events
                   |> List.exists (function
                       | Damaged _ -> true
                       | _ -> false))
                  "nothing more happens to them"

              // The next page's writers do not get the words back.
              let! (next: Page), (resolve: string), (narrate: string), (_: int) =
                  turnOn
                      []
                      [ openingOf fallenBeside; page ]
                      "We look around."
                      [ order bramId "We look around" (NoRoll "ordinary") ]
                      ignore

              Expect.isFalse (next.Narration.Contains Prompts.undone) "an ordinary page again"

              for request: string in [ resolve; narrate ] do
                  Expect.stringContains request "We look around." "its own words"
                  Expect.isFalse (request.Contains input) "not the last page's"

              // Tearing the page out leaves the story as the fall left it, and the same seed tells it again.
              Expect.equal
                  (Aftermath.after (fun _ -> true) PipelineTests.header.Seed 1 before |> Option.map _.Events)
                  (Some page.Events)
                  "undo"
          }

          testTask "the page is shown as it is written: code's line first, then the storyteller's" {
              let shown = System.Collections.Concurrent.ConcurrentQueue<string>()

              let emit event =
                  match event with
                  | Shared.NarrationDelta text -> shown.Enqueue text
                  | _ -> ()

              let! (page: Page), (_: string), (_: string), (_: int) =
                  turnOn [] [ openingOf fallenBeside ] "We fight on." [] emit

              Expect.equal (String.concat "" shown) page.Narration "the same words"
          }

          testTask "a way out that the players do not know is never named: the robber stays" {
              let world = Evolve.fold Evolve.empty fallenBeside
              let here = world.Locations[world.PartyLocation]

              let den =
                  { here with
                      Id = LocationId "den"
                      Name = "Secret Den"
                      Exits = [] }

              let by tags =
                  fallenBeside
                  @ [ LocationCreated den
                      LocationCreated
                          { here with
                              Exits =
                                  [ { To = den.Id
                                      Label = "the crack behind the falls"
                                      Tags = tags } ] } ]

              let! (_: Page), (_: string), (known: string), (_: int) = turnWith [] (by Set.empty) "We fight on." []
              Expect.stringContains known "by this way: the crack behind the falls" "a known way"

              let! (_: Page), (_: string), (hidden: string), (_: int) =
                  turnWith [] (by (Set [ "hidden" ])) "We fight on." []

              Expect.isFalse (hidden.Contains "the crack behind the falls") "not a hidden one"
              Expect.stringContains hidden "The party are prisoners. Goblin stayed" "captured"
          }

          test "the note says how each hero is, and that robbers who found no weapon took none" {
              let world = Evolve.fold Evolve.empty fallenBeside
              let made = Expect.wantSome (Aftermath.after (fun _ -> true) 7UL 1 world) "an aftermath"
              let after = Evolve.fold world made.Events

              let way =
                  { To = world.PartyLocation
                    Label = "the path"
                    Tags = Set.empty }

              let note events kind taken =
                  Prompts.aftermathNote (Evolve.fold after events) (Some { made with Kind = kind; Taken = taken })

              let captured =
                  note [ LifeChanged(miraId, Dead); ConditionAdded(bramId, Paralyzed, None) ] Aftermath.Kind.Captured []

              Expect.stringContains captured "Mira is dead." "the dead"
              Expect.stringContains captured "Bram is alive and does not wake yet." "the one who cannot act"

              Expect.stringContains
                  (note [] (Aftermath.Kind.Robbed way) [])
                  "found no weapon to take and left, by this way"
                  "none"

              Expect.stringContains
                  (note [] (Aftermath.Kind.Robbed way) made.Taken)
                  "robbed the party and left with"
                  "some"
          } ]

[<Tests>]
let actsNoteTests =
    testList
        "the acts note (#436)"
        [ test "several parts outside quotes, each of two words or more" {
              for words in
                  [ "Bram sits on a rock and tips the sand out of his boots."
                    "We make camp here. We light a small fire."
                    "Mira ties her hair back, washes her hands."
                    "mira nods to him then goes in" ] do
                  Expect.isTrue (Cues.hasSeveralParts words) words

              for words in
                  [ "Mira climbs the cliff."
                    "Bram and Mira wait."
                    "\"Sit down, and tell me all of it,\" says Bram."
                    "Pip counts the coins, twice."
                    "" ] do
                  Expect.isFalse (Cues.hasSeveralParts words) words
          }

          testTask "it ends the storyteller's request for several acts, and one act has none" {
              let act = [ order bramId "Bram sits down" (NoRoll "resting") ]
              let two = "Bram sits on a rock and tips the sand out of his boots."
              let! _, (resolve: string), (narrate: string) = turnAfter compass two act
              Expect.isNotEmpty (Prompts.actsNote two) "a note"
              Expect.isTrue (narrate.EndsWith(Prompts.actsNote two)) "the last thing the storyteller reads"
              Expect.isFalse (resolve.Contains(Prompts.actsNote two)) "not the Resolver"

              let! _, _, (single: string) = turnAfter compass "Bram sits on a rock." act
              Expect.isFalse (single.Contains "more than one act") "one act"
          } ]
