/// The person the party speaks to answers in words (#379, docs/design/people-answer.md): the reply's schema and note, code's
/// check, and the line's way to the page. The calls are stubbed.
module RPGGen.Engine.Tests.ReplyTests

open System.ClientModel.Primitives
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private tamId = CharacterId "tam"

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

let private tam =
    let mira = (Evolve.fold Evolve.empty setup).Characters[miraId]

    { mira with
        Id = tamId
        Name = "Tam"
        Kind = NonPlayer
        Concept = "a fisherman"
        Visual = "an old fisherman"
        Description = "He mends a net."
        Pronouns = Some Pronouns.He
        Attitude = Indifferent }

let private page number events narration =
    { NotebookPromptTests.blank number with
        Events = events
        Summary = "They came to the beach."
        Narration = narration }

let private alone = [ page 0 setup "The rain falls." ]
let private met = [ page 0 (setup @ [ CharacterCreated tam ]) "Tam mends a net." ]
let private world = Evolve.ofPages met
let private seen world = PlayersView.seen met "" world

let private reply who says : Reply = { Who = ReplierId who; Says = says }

/// Tam's words as `Replies.check` lets them through, or why not.
let private says world text =
    Replies.check world (seen world) [] "" (Some(reply "tam" text)) |> Option.map (Result.map _.Says)

let private line text : Replies.Line = { Speaker = tam; Says = text }

let private notebook secret agenda =
    Evolve.fold
        world
        [ NotebookUpdated
              { DmNotebook.Empty with
                  Secrets =
                      [ { Truth = secret
                          Clues = []
                          EarnedOn = None
                          ToldOn = None } ]
                  Agendas = Map [ tamId, agenda ] } ]

/// Answers with `text`, and keeps every request it was sent.
let private recordingEach (requests: ResizeArray<string>) (answer: int -> string) =
    { new IChatClient with
        member this.GetResponseAsync(messages, options, _) =
            // The schema goes on the raw options (Llm.responseFormat).
            let schema =
                options
                |> Option.ofObj
                |> Option.bind (_.RawRepresentationFactory >> Option.ofObj)
                |> Option.bind (fun raw -> raw.Invoke this |> Option.ofObj)
                |> Option.map (ModelReaderWriter.Write >> string)
                |> Option.defaultValue ""

            requests.Add((messages |> Seq.map _.Text |> String.concat "\n") + schema)
            Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, answer requests.Count)))

        member _.GetStreamingResponseAsync(messages, _, _) =
            requests.Add(messages |> Seq.map _.Text |> String.concat "\n")
            (new NarrationTests.StubChat([ answer requests.Count ]) :> IChatClient).GetStreamingResponseAsync(messages)

        member _.GetService(_, _) = null
        member _.Dispose() = () }

let private recording requests (text: string) = recordingEach requests (fun _ -> text)

/// The odds calls: the player's words speak to somebody (`word`, for certain); every other question gets no odds.
type Spoken(word: string, question: string) =
    inherit HttpMessageHandler()
    let asked = System.Collections.Concurrent.ConcurrentQueue<string>()
    new(word) = new Spoken(word, "have a character speak to one of the others?")
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            if body.Contains question then
                asked.Enqueue body

                let token =
                    $"""{{"token":"{word}","logprob":0.0,"top_logprobs":[{{"token":"{word}","logprob":0.0}}]}}"""

                let reply =
                    $"""{{"choices":[{{"index":0,"message":{{"role":"assistant","content":"{word}"}},"logprobs":{{"content":[{token}]}}}}]}}"""

                return new HttpResponseMessage(System.Net.HttpStatusCode.OK, Content = new StringContent(reply))
            else
                return
                    new HttpResponseMessage(System.Net.HttpStatusCode.NotFound, Content = new StringContent "no odds")
        }

/// A turn that the player sends, on `pages`: the page, the events as the turn sent them, and what the Resolver and the Narrator were asked. `odds`
/// answers the closed questions; `action` is what Mira does, `writes` what the Resolver sends back to its first call, its second, and so on.
let playHeard
    (sent: Shared.PlayerTurn)
    (odds: HttpMessageHandler)
    (pages: Page list)
    (action: PlannedAction)
    (writes: int -> string)
    (narration: string)
    =
    task {
        use http = new HttpClient(odds)
        let resolving, narrating = ResizeArray<string>(), ResizeArray<string>()
        let events = ResizeArray<Shared.TurnEvent>()

        let actions = { Actions = [ action ] }

        let agent name client = Llm.agent client name "" 0.0f
        let engine = Shared.create http Llm.defaults

        let engine =
            { engine with
                Notebook = false
                Interpreter = agent "interpreter" (recording (ResizeArray()) (Json.serialize actions))
                Resolver = agent "resolver" (recordingEach resolving writes)
                Narrator = agent "narrator" (recording narrating narration) }

        let! turned = Pipeline.turnOrAsk engine PipelineTests.header pages sent events.Add CancellationToken.None

        let page =
            match Expect.wantOk turned "played" with
            | Shared.Written page -> page
            | other -> failtest $"%A{other}"

        return page, List.ofSeq events, List.ofSeq resolving, List.ofSeq narrating
    }

/// The same with the text as it streamed in place of the events.
let playWritten sent odds pages action writes narration =
    task {
        let! page, events, resolving, narrating = playHeard sent odds pages action writes narration

        let streamed =
            events
            |> Seq.choose (function
                | Shared.NarrationDelta delta -> Some delta
                | _ -> None)
            |> String.concat ""

        return page, streamed, resolving, narrating
    }

/// The same, where the Resolver writes `resolution`, and `repair` to every later call.
let playSent sent odds pages action (resolution: Resolution) (repair: Resolution) narration =
    playWritten sent odds pages action (fun call -> Json.serialize (if call = 1 then resolution else repair)) narration

/// The same for the words `input`.
let playOn input = playSent (Shared.PlayerTurn.first input)

/// `playOn`, with the words "Mira asks about the tide."
let playRepaired odds pages action resolution repair narration =
    playOn "Mira asks about the tide." odds pages action resolution repair narration

/// The same, with a repair that says what the first answer said.
let playWith odds pages action resolution narration = playRepaired odds pages action resolution resolution narration

/// What the Resolver writes when Mira asks Tam.
let resolutionWith (answer: Reply option) : Resolution =
    { Beat = "Tam shakes his head."
      Reply = answer
      Time = Moments 6
      Ops = []
      Illustration = { Shot = "Tam sits"; Mood = "grey" }
      Summary = "Mira asked." }

/// Mira says `input`.
let private turnOn input (odds: HttpMessageHandler) pages (answer: Reply option) narration =
    let resolution = resolutionWith answer

    playOn
        input
        odds
        pages
        { Actor = miraId
          Intent = "ask about the tide"
          Kind = NoRoll "talking" }
        resolution
        resolution
        narration

let private turnWith (odds: HttpMessageHandler) = turnOn "Mira asks about the tide." odds

/// The same with no answer to any closed question.
let private turn pages answer narration =
    turnWith (new Cassette.Handler(Cassette.Replay "no-such-folder")) pages answer narration

[<Tests>]
let tests =
    testList
        "the person spoken to answers in words (#379)"
        [ testTask
              "the dice lines of a page being written hold no thought of the Interpreter's; the storyteller reads it" {
              let thought = "The player is attempting to manifest an item; magic is absent in this scene."

              let! (page: Page), (events: Shared.TurnEvent list), (resolving: string list), _ =
                  playHeard
                      (Shared.PlayerTurn.first "Mira asks the tide for a crown.")
                      (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                      met
                      { Actor = miraId
                        Intent = "ask the tide for a crown"
                        Kind = Impossible thought }
                      (fun _ -> Json.serialize (resolutionWith None))
                      "Mira asked the tide, and the tide went out."

              let lines =
                  events
                  |> List.choose (function
                      | Shared.Rolled text -> Some text
                      | _ -> None)

              Expect.equal lines [ $"- Mira: cannot do this ({Refusals.unclear})" ] "code's sentence"
              Expect.isTrue (page.Rolls |> List.contains (Refused(miraId, thought))) "the page keeps it"
              Expect.stringContains resolving.Head thought "and the storyteller reads it"
          }

          testTask "a whole page: what a lost roll closed today gets no new roll, and the page is told why (#444)" {
              let press: PlannedAction =
                  { Actor = miraId
                    Intent = "press Tam"
                    Kind = Check("he hides it", SkillCheck Persuasion, Easy, Advantage, Some(ObstacleId "tam")) }

              let die: D20 =
                  { Faces = [ 2 ]
                    Kept = 2
                    Modifier = 0
                    Total = 2
                    Advantage = Normal }

              let lost =
                  { page 1 [] "Tam mends his net." with
                      Actions = [ press ]
                      Rolls = [ Checked(miraId, SkillCheck Persuasion, 15, die, false) ] }

              let play events word =
                  playWith
                      (new Spoken(word, "The player writes"))
                      (met @ [ lost; page 2 events "Tam mends his net." ])
                      // Persuasion would first ask whether he is asked to join, which has no odds here.
                      { press with
                          Kind = Contest(SkillCheck Insight, tamId, SkillCheck Deception) }
                      (resolutionWith None)
                      "Tam shakes his head."

              let! (again: Page), _, (resolving: string list), _ = play [] "YES"
              Expect.isFalse (again.Rolls |> List.exists _.IsContested) "no dice"
              Expect.stringContains resolving.Head "ASKED AGAIN TODAY: Tam [tam]" "the page is told"

              let! (other: Page), _, (resolving: string list), _ = play [] "NO"
              Expect.isTrue (other.Rolls |> List.exists _.IsContested) "another matter keeps its roll"
              Expect.isFalse (resolving.Head.Contains "ASKED AGAIN TODAY") "and gets no note"

              let! (tomorrow: Page), _, (resolving: string list), _ = play [ TimeAdvanced(24 * 60) ] "YES"
              Expect.isTrue (tomorrow.Rolls |> List.exists _.IsContested) "the next day the dice decide again"
              Expect.isFalse (resolving.Head.Contains "ASKED AGAIN TODAY") "and nothing is closed"
          }

          test "the schema asks for a reply only when somebody can answer, from a closed list" {
              let ids = Schema.Ids.ofWorld world
              let without = Schema.forType<Resolution> ids
              let withTam = Schema.forType<Resolution> { ids with Repliers = [ "tam" ] }
              Expect.isFalse (without.Contains "\"Reply\"") "nobody: no field"

              Expect.stringContains
                  withTam
                  "\"Reply\":{\"type\":\"object\",\"properties\":{\"Who\":{\"type\":\"string\",\"enum\":[\"tam\",\"nobody\"]}"
                  "Tam or nobody, never null"

              Expect.isLessThan (withTam.IndexOf "\"Beat\"") (withTam.IndexOf "\"Reply\"") "after the beat"
              Expect.isLessThan (withTam.IndexOf "\"Reply\"") (withTam.IndexOf "\"Ops\"") "before the ops"
          }

          test "code keeps plain words and drops what nobody may say" {
              Expect.equal
                  (says world "“High by noon”")
                  (Some(Ok "High by noon."))
                  "no marks, and it ends as speech does"

              Expect.equal (says world " ") (Some(Error Replies.NoWords)) "no words"
              Expect.equal (Replies.check world (seen world) [] "" (Some(reply Replies.nobody ""))) None "nobody"
              Expect.equal (Replies.check world (seen world) [] "" None) None "not asked for"

              let secret = "the warden sank the grain ship for gold"
              let plotted = notebook secret "keep the strangers away from the old well"

              Expect.equal
                  (says plotted "They say the warden sank the grain ship.")
                  (Some(Error Replies.Copied))
                  "a secret's own words"

              Expect.equal
                  (says plotted "I must keep the strangers away from the well.")
                  (Some(Error Replies.Copied))
                  "the DM's agenda"

              Expect.isTrue (says plotted "Ask the warden about that ship." |> Option.exists _.IsOk) "his own words"
          }

          test "who people are, and the arc's lines, are not said; the speaker's own aim and the page's own words are" {
              let entry id wants : CastEntry =
                  { Key = CastKey id
                    Pronouns = None
                    Kind = CastPerson
                    Name = id
                    Role = "the one who lit the false beacon"
                    Wants = Some wants
                    Bound = Some(EntityRef.Character(CharacterId id), 0)
                    Safe = false
                    Hub = None }

              let arc: Arc =
                  { Throughline = ""
                    Ending = ""
                    Opening =
                      { Place = CastKey "tam"
                        Situation = ""
                        Present = [] }
                    Acts = []
                    Beats = []
                    Cast =
                      [ entry "tam" "to find his father who went into the cave"
                        entry "ysmay" "to burn the harbour books before the audit" ]
                    Closed = None
                    Truth = None }

              let secretive =
                  { world with
                      Arc = Some arc
                      Characters =
                          world.Characters.Add(
                              tamId,
                              { tam with
                                  Concept = "a fisherman who hid it in a lobster pot" }
                          ) }

              let copied = Some(Error Replies.Copied)
              Expect.equal (says secretive "I hid it in a lobster pot.") copied "who he is"

              Expect.equal
                  (says secretive "He is the one who lit the beacon, the one who lit the false beacon.")
                  copied
                  "a role"

              Expect.equal (says secretive "She means to burn the harbour books before dawn.") copied "another's aim"

              Expect.isTrue
                  (says secretive "I must find my father, who went into the cave." |> Option.exists _.IsOk)
                  "his own aim"

              let after beat =
                  Replies.check secretive (seen secretive) [] beat (Some(reply "tam" "I hid it in a lobster pot."))

              Expect.isTrue
                  (after "Tam owns that he hid it in a lobster pot." |> Option.exists _.IsOk)
                  "the beat tells it"
          }

          test "somebody whom the player wrote may say who they are (#331)" {
              let role = "a retired lighthouse keeper who talks to gulls"

              let written =
                  { world with
                      Characters = world.Characters.Add(tamId, { tam with Concept = role }) }

              let given: GivenPerson =
                  { Name = "Tam"
                    Pronouns = None
                    Role = role
                    Look = None
                    Talk = None
                    Sheet = None }

              let line = "Only a retired lighthouse keeper who likes his quiet."
              Expect.equal (says written line) (Some(Error Replies.Copied)) "a stranger's secret"

              Expect.isTrue
                  (says { written with Given = [ given ] } line |> Option.exists _.IsOk)
                  "the player's own words"

              Expect.isTrue
                  (says { written with KeptPeople = [ given ] } line |> Option.exists _.IsOk)
                  "in a later book too"
          }

          test "a name counts as one word, so the way to a place is no copy" {
              let place = world.Locations[world.PartyLocation]

              let landing =
                  { world with
                      Locations =
                          world.Locations.Add(
                              place.Id,
                              { place with
                                  Name = "Old Ferry Landing" }
                          ) }

              let plotted =
                  { landing with
                      Notebook =
                          { DmNotebook.Empty with
                              Agendas = Map [ tamId, "meet the boat near the Old Ferry Landing at midnight" ] } }

              Expect.isTrue (says plotted "Try near the Old Ferry Landing." |> Option.exists _.IsOk) "a direction"

              Expect.equal
                  (says plotted "I meet the boat near the Old Ferry Landing.")
                  (Some(Error Replies.Copied))
                  "his plan"
          }

          test "a beat that quotes the line already is not told it twice" {
              let beat = "“High by noon,” Tam says."
              Expect.equal (Replies.toldAfter (Some(line "High by noon.")) beat) beat "once"
          }

          test "a hidden person is not named, even when the beat names them" {
              let hidden =
                  Evolve.fold
                      world
                      [ CharacterCreated
                            { tam with
                                Id = CharacterId "ysmay"
                                Name = "Ysmay"
                                Tags = set [ "hidden" ] } ]

              Expect.equal (says hidden "Ysmay did it.") (Some(Error Replies.UnknownName)) "hidden"

              let told = PlayersView.seen met "Ysmay steps out." hidden

              Expect.isTrue
                  (Replies.check hidden told [] "" (Some(reply "tam" "Ysmay did it.")) |> Option.exists _.IsError)
                  "named in the beat, and still tagged hidden"
          }

          test "the line is on the page when its words are quoted, whole or in two" {
              let line = line "High by noon, and gone by dusk."
              let on text = Replies.isOnPage text line
              Expect.isTrue (on "\"High by noon, and gone by dusk,\" said Tam.") "whole"
              Expect.isTrue (on "“High by noon,” said Tam, “and gone by dusk.”") "cut in two"
              Expect.isFalse (on "Tam said it was high by noon, and gone by dusk.") "told, not spoken"
              Expect.isFalse (on "“Leave me be,” said Tam.") "other words"

              Expect.isFalse
                  (Replies.isOnPage "Tam named his price." { line with Says = "40." })
                  "a bare number is looked for too"

              Expect.isTrue (Replies.isOnPage "“40,” said Tam." { line with Says = "40." }) "and found"
              Expect.isTrue (Replies.isOnPage "“For you, 40,” said Tam." { line with Says = "40!" }) "whatever ends it"
              Expect.isTrue (Replies.isOnPage "Tam said nothing." { line with Says = "..." }) "nothing to look for"
          }

          testTask "the line joins the beat, and the storyteller is told who speaks" {
              let told = "“High by noon,” said Tam."
              let! (page: Page), _, resolving, narrating = turn met (Some(reply "tam" "High by noon.")) told
              Expect.equal page.Beat "Tam shakes his head. Tam says: “High by noon.”" "the beat"
              Expect.equal page.Narration told "as written"
              Expect.stringContains (List.last resolving) "WHO CAN ANSWER:\n- Tam [tam]" "the Resolver's note"
              Expect.stringContains (List.last narrating) "Tam's words are already written." "the Narrator's"
              Expect.equal (page.Timings["replied"], page.Timings["replyadded"]) (1.0, 0.0) "counted"
          }

          testTask "a line the storyteller left out follows the page, as it streamed" {
              let! (page: Page), streamed, _, _ = turn met (Some(reply "tam" "High by noon.")) "Tam looked up."
              Expect.equal page.Narration "Tam looked up.\n\nTam said, “High by noon.”" "added"
              Expect.equal streamed page.Narration "the reader saw the same"
              Expect.equal page.Timings["replyadded"] 1.0 "counted"
          }

          testTask "a dropped line leaves the page as it would be, and is counted" {
              let! (page: Page), _, _, (narrating: string list) =
                  turn met (Some(reply "tam" "High by noon.")) "Tam looked up."

              Expect.equal page.Timings["replydropped"] 0.0 "an honest line is kept"
              let! (page: Page), _, _, (without: string list) = turn met (Some(reply "tam" "")) "Tam looked up."
              Expect.equal page.Timings["replydropped"] 1.0 "no words"
              Expect.equal page.Beat "Tam shakes his head." "the beat as written"
              Expect.equal page.Narration "Tam looked up." "the page too"
              Expect.stringContains (List.last narrating) "already written" "told"
              Expect.isFalse ((List.last without).Contains "already written") "not told"
              let! (page: Page), _, _, _ = turn met (Some(reply Replies.nobody "")) "Tam looked up."
              Expect.equal page.Timings["replydropped"] 0.0 "nobody is not a drop"
          }

          testTask "only a clear no in both orders leaves nobody to answer; a doubt is not asked twice" {
              let askOf toHero (yes: float list) company =
                  task {
                      let asked = System.Collections.Concurrent.ConcurrentQueue<string>()

                      let odds _ question _ _ =
                          asked.Enqueue question
                          let share = yes[asked.Count - 1]
                          Task.FromResult(Some(Map [ "YES", share; "NO", 1.0 - share ]), Shared.marker "spokencheck")

                      let! who, _, calls =
                          SideQuestions.spokenTo
                              toHero
                              odds
                              world
                              met
                              "Mira looks at the sea."
                              company
                              CancellationToken.None

                      return who, List.ofSeq asked, calls |> List.map _.Agent
                  }

              let ask = askOf false
              let! (who: Character list), (asked: string list), (calls: string list) = ask [ 0.02; 0.05 ] [ tam ]
              Expect.isEmpty who "nobody"
              Expect.equal calls [ "spokencheck"; "spokencheck"; "spokenasked"; "spokennobody" ] "counted"
              Expect.stringContains asked.Head "Tam mends a net." "the last page is read"
              Expect.stringContains asked.Head "THE OTHERS HERE: Tam" "who is here"
              let! (who: Character list), (asked: string list), _ = ask [ 0.14 ] [ tam ]
              Expect.equal (who, asked.Length) ([ tam ], 1) "a doubt lets Tam answer at once"
              let! (who: Character list), _, _ = ask [ 0.02; 0.6 ] [ tam ]
              Expect.equal who [ tam ] "one order's no is not enough"
              let! _, (asked: string list), (calls: string list) = ask [] []
              Expect.equal (asked.Length, calls.Length) (0, 0) "nobody here, nothing asked"
              // The words are put to a hero by name (#491): only a yes clear in both orders lets Tam answer.
              let! (who: Character list), (asked: string list), _ = askOf true [ 0.95; 0.4 ] [ tam ]
              Expect.equal (who, asked.Length) ([], 2) "one order's yes is not enough"
              let! (who: Character list), (asked: string list), _ = askOf true [ 0.66 ] [ tam ]
              Expect.equal (who, asked.Length) ([], 1) "a doubt settles it at once"
              let! (who: Character list), _, _ = askOf true [ 0.95; 0.9 ] [ tam ]
              Expect.equal who [ tam ] "a clear yes"
          }

          testTask "a clear no takes the reply out of the Resolver's request; a yes leaves it in" {
              let no = new Spoken "NO"
              let! (page: Page), _, (resolving: string list), _ = turnWith no met None "The rain falls."
              Expect.isFalse ((List.last resolving).Contains "WHO CAN ANSWER") "no note"
              Expect.isFalse ((List.last resolving).Contains "\"Reply\"") "no field"
              Expect.equal (page.Timings["spokenasked"], page.Timings["spokennobody"]) (1.0, 1.0) "counted"
              Expect.equal (no.Asked |> List.distinct |> List.length) 2 "asked in both option orders"

              let yes = new Spoken "YES"
              let! (page: Page), _, (resolving: string list), _ = turnWith yes met None "The rain falls."
              Expect.stringContains (List.last resolving) "WHO CAN ANSWER" "the note"
              Expect.stringContains (List.last resolving) "\"Reply\"" "the field"
              Expect.equal (yes.Asked.Length, page.Timings["spokennobody"]) (1, 0.0) "settled by the first"
          }

          testTask "whom the words name decides who may answer, on the way to the Resolver (#491)" {
              let someone id name =
                  { tam with
                      Id = CharacterId id
                      Name = name }

              let dora, corvus = someone "dora" "Dora Pinn", someone "corvus" "Corvus Brand"
              let events = setup @ [ CharacterCreated tam; CharacterCreated dora ]
              let far = LocationId "far-away"

              let town = [ page 0 (events @ [ CharacterCreated { corvus with Location = far } ]) "Tam mends a net." ]

              let play input =
                  task {
                      let yes = new Spoken "YES"
                      let! (page: Page), _, (resolving: string list), _ = turnOn input yes town None "The rain falls."
                      return page.Timings, List.last resolving, yes.Asked.Length
                  }

              let! (timings: Map<string, float>), (request: string), (asked: int) =
                  play "Mira asks Dora about the tide."

              Expect.stringContains request "\"enum\":[\"dora\",\"nobody\"]" "only Dora may"
              Expect.equal (asked, timings["answernobody"]) (0, 0.0) "the model is not asked"

              let! (timings: Map<string, float>), (request: string), (asked: int) =
                  play "Mira asks Corvus about the tide."

              Expect.isFalse (request.Contains "\"Reply\"") "he is not here: no field"
              Expect.equal (asked, timings["answernobody"]) (0, 1.0) "settled by code, and counted"

              let! _, (request: string), (asked: int) = play "Mira asks Bram about the tide."
              Expect.stringContains request "\"enum\":[\"dora\",\"tam\",\"nobody\"]" "a clear yes: all of them may"
              Expect.equal asked 2 "a hero is named: asked in both orders"
          }

          test "a hero named by the player: only a clear yes lets somebody else answer (#491)" {
              let share yes = Some(Map [ "YES", yes; "NO", 1.0 - yes ])
              Expect.isTrue (Asked.nobodyElseSpokenTo [ share 0.0; share 0.66 ]) "a doubt"
              Expect.isTrue (Asked.nobodyElseSpokenTo [ share 0.95; share 0.4 ]) "one order's yes is not enough"
              Expect.isFalse (Asked.nobodyElseSpokenTo [ share 0.95; share 0.9 ]) "a clear yes"
              Expect.isTrue (Asked.nobodyElseSpokenTo [ None ]) "no odds: code's reading stands"
          }

          testTask "the question reads what the Resolver reads: no words of a member who is down (#385)" {
              let down = [ page 0 (setup @ [ CharacterCreated tam; LifeChanged(miraId, Down) ]) "Mira falls." ]
              let spoken = new Spoken "YES"
              let! _ = turnWith spoken down None "The rain falls."
              Expect.isFalse (spoken.Asked.Head.Contains "asks about the tide") "Mira says nothing"
              Expect.stringContains spoken.Asked.Head "Nothing for those who can act." "Bram can"
          }

          testTask "with nobody to answer, neither request says a word of it" {
              let! (page: Page), _, (resolving: string list), (narrating: string list) =
                  turn alone None "The rain falls."

              Expect.equal page.Beat "Tam shakes his head." "the beat as written"
              Expect.isFalse ((List.last resolving).Contains "WHO CAN ANSWER") "the Resolver's"
              Expect.isFalse ((List.last narrating).Contains "already written") "the Narrator's"
          } ]
