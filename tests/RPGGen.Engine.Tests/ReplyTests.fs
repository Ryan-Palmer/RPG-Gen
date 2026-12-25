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
    Replies.check world (seen world) "" (Some(reply "tam" text)) |> Option.map (Result.map _.Says)

let private line text : Replies.Line = { Speaker = tam; Says = text }

let private notebook secret agenda =
    Evolve.fold
        world
        [ NotebookUpdated
              { DmNotebook.Empty with
                  Secrets =
                      [ { Truth = secret
                          Clues = []
                          EarnedOn = None } ]
                  Agendas = Map [ tamId, agenda ] } ]

/// Answers with `text`, and keeps every request it was sent.
let private recording (requests: ResizeArray<string>) (text: string) =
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
            Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, text)))

        member _.GetStreamingResponseAsync(messages, _, _) =
            requests.Add(messages |> Seq.map _.Text |> String.concat "\n")
            (new NarrationTests.StubChat([ text ]) :> IChatClient).GetStreamingResponseAsync(messages)

        member _.GetService(_, _) = null
        member _.Dispose() = () }

/// The odds calls: the player's words speak to somebody (`word`, for certain); every other question gets no odds.
type private Spoken(word: string) =
    inherit HttpMessageHandler()
    let asked = System.Collections.Concurrent.ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            if body.Contains "have a character speak to one of the others?" then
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

/// A turn on `pages`: the page, the text as it streamed, and what the Resolver and the Narrator were asked. `odds`
/// answers the closed questions.
let private turnWith (odds: HttpMessageHandler) (pages: Page list) (answer: Reply option) (narration: string) =
    task {
        use http = new HttpClient(odds)
        let resolving, narrating = ResizeArray<string>(), ResizeArray<string>()
        let events = ResizeArray<Shared.TurnEvent>()

        let resolution: Resolution =
            { Beat = "Tam shakes his head."
              Reply = answer
              Time = Moments 6
              Ops = []
              Illustration = { Shot = "Tam sits"; Mood = "grey" }
              Summary = "Mira asked." }

        let actions =
            { Actions =
                [ { Actor = miraId
                    Intent = "ask about the tide"
                    Kind = NoRoll "talking" } ] }

        let agent name client = Llm.agent client name "" 0.0f
        let engine = Shared.create http Llm.defaults

        let engine =
            { engine with
                Notebook = false
                Interpreter = agent "interpreter" (recording (ResizeArray()) (Json.serialize actions))
                Resolver = agent "resolver" (recording resolving (Json.serialize resolution))
                Narrator = agent "narrator" (recording narrating narration) }

        let! page =
            Pipeline.turn
                engine
                PipelineTests.header
                pages
                "Mira asks about the tide."
                events.Add
                CancellationToken.None

        let streamed =
            events
            |> Seq.choose (function
                | Shared.NarrationDelta delta -> Some delta
                | _ -> None)
            |> String.concat ""

        return Expect.wantOk page "played", streamed, List.ofSeq resolving, List.ofSeq narrating
    }

/// The same with no answer to any closed question.
let private turn pages answer narration =
    turnWith (new Cassette.Handler(Cassette.Replay "no-such-folder")) pages answer narration

[<Tests>]
let tests =
    testList
        "the person spoken to answers in words (#379)"
        [ test "the schema asks for a reply only when somebody can answer, from a closed list" {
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
              Expect.equal (Replies.check world (seen world) "" (Some(reply Replies.nobody ""))) None "nobody"
              Expect.equal (Replies.check world (seen world) "" None) None "not asked for"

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
                    Closed = None }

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
                  Replies.check secretive (seen secretive) beat (Some(reply "tam" "I hid it in a lobster pot."))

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
                    Talk = None }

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
                  (Replies.check hidden told "" (Some(reply "tam" "Ysmay did it.")) |> Option.exists _.IsError)
                  "named in the beat, and still tagged hidden"
          }

          test "a local may name a hub that the arc made and nobody has found, and no other hidden place (#426)" {
              let place (name: string) =
                  { world.Locations[world.PartyLocation] with
                      Id = LocationId(name.ToLowerInvariant().Replace(" ", "-"))
                      Name = name
                      Exits = [] }

              let inn, cache = place "The Weeping Gull", place "The Scavenger's Cache"

              let way tags =
                  ExitAdded(
                      world.PartyLocation,
                      { To = inn.Id
                        Label = "the way to the inn"
                        Tags = tags }
                  )

              /// Tam's answer, with the arc's places behind the page.
              let answers arced change text =
                  let pages = [ { met.Head with Arced = Some arced } ]
                  let world = Evolve.ofPages pages |> change
                  Replies.check world (PlayersView.seen pages "" world) "" (Some(reply "tam" text))

              let made = [ LocationCreated inn; way Set.empty; LocationCreated cache ]
              let hub = made @ [ HubJudged(inn.Id, true); HubJudged(cache.Id, false) ]
              let gull = "The Gull's got a roof, but it'll cost you a drink."
              let dropped = Some(Error Replies.UnknownName)

              Expect.equal (answers hub id gull) (Some(Ok(line gull))) "an inn"
              Expect.equal (answers hub id "Look in the Scavenger's Cache.") dropped "no hub"
              Expect.equal (answers hub id $"{gull} The Scavenger's Cache is near it.") dropped "one of each"
              Expect.equal (answers made id gull) dropped "never judged"

              let secret earned (world: World) =
                  { world with
                      Notebook =
                          { DmNotebook.Empty with
                              Secrets =
                                  [ { Truth = "The smugglers meet under the Weeping Gull."
                                      Clues = []
                                      EarnedOn = earned } ] } }

              Expect.equal (answers hub (secret None) gull) dropped "a secret names it"
              Expect.isTrue (answers hub (secret (Some 1)) gull |> Option.exists _.IsOk) "the secret is out"

              let hidden = [ LocationCreated inn; way (Set.singleton "hidden"); HubJudged(inn.Id, true) ]

              Expect.equal (answers hidden id gull) dropped "the only way there is hidden"

              // The Resolver is told of the same places, by the same rule.
              let note arced change =
                  let world = Evolve.ofPages [ { met.Head with Arced = Some arced } ] |> change
                  Prompts.replyNote (Replies.openHubs world) [ world.Characters[CharacterId "tam"], None ]

              Expect.stringContains
                  (note hub id)
                  "WHERE STRANGERS COME AND GO, as everyone here knows:\n- The Weeping Gull [the-weeping-gull]\nReply,"
                  "the hub and not the cache"

              for text, why in
                  [ note made id, "never judged"
                    note hub (secret None), "a secret names it"
                    note hidden id, "hidden"
                    note hub (fun world -> { world with PartyLocation = inn.Id }), "they are in it" ] do
                  Expect.isFalse (text.Contains "WHERE STRANGERS") why

              Expect.equal (Prompts.replyNote [ inn ] []) "" "nobody to ask"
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
              let ask (yes: float list) company =
                  task {
                      let asked = System.Collections.Concurrent.ConcurrentQueue<string>()

                      let odds _ question _ _ =
                          asked.Enqueue question
                          let share = yes[asked.Count - 1]
                          Task.FromResult(Some(Map [ "YES", share; "NO", 1.0 - share ]), Shared.marker "spokencheck")

                      let! who, _, calls =
                          SideQuestions.spokenTo odds world met "Mira looks at the sea." company CancellationToken.None

                      return who, List.ofSeq asked, calls |> List.map _.Agent
                  }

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
