/// #263: the person asked, with a fake reader and fake odds: when each call is made, what the person's question holds,
/// and the note the Resolver gets (docs/design/npc-question.md).
module RPGGen.Engine.Tests.AskPersonTests

open System
open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

let private tamId = CharacterId "old-tam"

let private context: Decide.Context =
    { Rng = Rng.fixedRolls [ 4 ]
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

/// The compass opening's first page, with Old Tam on the beach holding a fishing knife, who owes the party 20 gp.
let page0 =
    let setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

    let _, events, rejected =
        Decide.applyOps
            context
            (Evolve.fold Evolve.empty setup)
            [ CreateCharacter
                  { Name = "Old Tam"
                    Pronouns = None
                    Concept = "an old fisherman"
                    Visual = "old fisherman"
                    Description = "He mends nets."
                    StatBlock = None
                    Attitude = Friendly
                    Place = Place "here"
                    Carrying = [ "Fishing Knife" ] }
              PromiseReward(tamId, 20, None, "carrying his nets") ]

    Expect.isEmpty rejected "Old Tam is here"

    { NotebookPromptTests.blank 0 with
        Events = setup @ events
        Summary = "They met Old Tam."
        Narration = "Old Tam sells a knife for two silver." }

let pages =
    [ page0
      { page0 with
          Number = 1
          Events = []
          Summary = "They talked of the tide."
          Narration = "The tide turns behind him." } ]

let private world = Evolve.ofPages pages
let private knife = world.Items[ItemId "fishing-knife"]

let private talk =
    { Actor = world.Party.Head
      Intent = "talk"
      Kind = NoRoll "talk" }

/// The offer question's odds when the last page offered nothing.
let private noOffer = Some(Map [ "YES", 0.05; "NO", 0.95 ])

/// A fake model: the reader's reply and the share of YES, and no offer on the last page; the requests it got.
let private fake (reply: Result<AskPerson.Reading, string>) (yes: float) =
    let requests = ConcurrentQueue<string>()

    let asker: AskPerson.Asker =
        { Read =
            fun _ request _ ->
                requests.Enqueue request
                Task.FromResult(reply, Shared.marker "asked")
          Offer =
            fun _ question _ ->
                requests.Enqueue question
                Task.FromResult(noOffer, Shared.marker "offercheck")
          Answer =
            fun _ question _ ->
                requests.Enqueue question
                Task.FromResult(Some(Map [ "YES", yes; "NO", 1.0 - yes ]), Shared.marker "personcheck") }

    asker, requests

let private reading way want thing : AskPerson.Reading =
    { Person = "old-tam"
      Way = way
      Want = want
      Thing = thing }

let private knifeAsked = Ok(reading Asked.Way.Asked Asked.Want.Thing (Id.item knife.Id))

let private play reply yes actions =
    let asker, requests = fake reply yes

    let outcome =
        (AskPerson.askWith asker world pages "May I have the knife?" actions CancellationToken.None).Result

    outcome, List.ofSeq requests

let private counts (outcome: AskPerson.Outcome) =
    outcome.Calls
    |> List.map _.Agent
    |> List.filter (fun agent -> agent.StartsWith "person" && agent <> "personcheck")

[<Tests>]
let tests =
    testList
        "the person asked (#263)"
        [ test "an ask: the reader once, the person in both orders, and the answer" {
              let outcome, requests = play knifeAsked 0.9 [ talk ]
              Expect.equal requests.Length 3 "one reader call, two orders"
              Expect.equal outcome.Said (Some true) "yes"
              Expect.isTrue (outcome.Answer |> Option.exists _.Yes) "the page is held to it"
              Expect.equal (counts outcome) [ "personasked"; "personyes" ] "counted"
              Expect.isTrue (requests[1].Contains "YES: you agree") "the options are there"
              Expect.isLessThan (requests[1].IndexOf "YES:") (requests[1].IndexOf "NO:") "YES first"
              Expect.isLessThan (requests[2].IndexOf "NO:") (requests[2].IndexOf "YES:") "then NO first"
          }

          test "a told yes binds nothing; a told no does" {
              let told = Ok(reading Asked.Way.Told Asked.Want.Thing (Id.item knife.Id))
              let yes, _ = play told 0.9 [ talk ]
              Expect.isNone yes.Answer "the player wrote the yes"
              Expect.equal (counts yes) [ "personasked"; "persontold"; "personyes" ] "but it is counted"
              let no, _ = play told 0.1 [ talk ]
              Expect.isTrue (no.Answer |> Option.exists (_.Yes >> not)) "no"
          }

          test "a gift the player's words told is known by its giver (#261)" {
              let free =
                  { page0 with
                      Events = page0.Events |> List.filter (_.IsPromiseMade >> not) }

              let told way want (page: Page) =
                  let asker, _ = fake (Ok(reading way want (Id.item knife.Id))) 0.9
                  let world = Evolve.ofPages [ page ]
                  (AskPerson.readWith asker world [ page ] "" [ talk ] CancellationToken.None).Result

              for want in [ Asked.Want.Thing; Asked.Want.Reward; Asked.Want.Owed ] do
                  let outcome = told Asked.Way.Told want free
                  Expect.equal outcome.Told (Some tamId) $"{want}: told"
                  Expect.contains (outcome.Calls |> List.map _.Agent) "gifttold" "counted"
                  Expect.isNone (told Asked.Way.Asked want free).Told $"{want}: asked"

              Expect.isNone (told Asked.Way.Told Asked.Want.Deed free).Told "a deed is left alone"

              for want in [ Asked.Want.Reward; Asked.Want.Owed ] do
                  Expect.isNone (told Asked.Way.Told want page0).Told $"{want}: he owes the party, so it is the debt"

              Expect.equal
                  (told Asked.Way.Told Asked.Want.Thing page0).Told
                  (Some tamId)
                  "his knife is no part of a debt in coin"
          }

          test "a told gift stands unless the last page clearly made no such offer (#261)" {
              let page =
                  { page0 with
                      Narration = "Old Tam holds the knife out."
                      Events = page0.Events |> List.filter (_.IsPromiseMade >> not) }

              let world = Evolve.ofPages [ page ]

              let read way (odds: Map<string, float> option) =
                  let asker, requests = fake (Ok(reading way Asked.Want.Thing (Id.item knife.Id))) 0.9

                  let asker =
                      { asker with
                          Offer =
                              fun _ question _ ->
                                  requests.Enqueue question
                                  Task.FromResult(odds, Shared.marker "offercheck") }

                  let outcome =
                      (AskPerson.readWith asker world [ page ] "Mira takes it." [ talk ] CancellationToken.None).Result

                  outcome, List.ofSeq requests

              let refused, requests = read Asked.Way.Told noOffer
              Expect.equal refused.Told (Some tamId) "a clear no, twice"
              Expect.equal requests.Length 3 "the reader, then both orders"
              Expect.stringContains requests[1] page.Narration "the question holds the last page"
              Expect.isFalse (requests[0].Contains page.Narration) "the reader does not"

              for odds in [ Some(Map [ "YES", 0.95; "NO", 0.05 ]); Some(Map [ "YES", 0.3; "NO", 0.7 ]); None ] do
                  let stands, requests = read Asked.Way.Told odds
                  Expect.isNone stands.Told $"{odds}: it stands"
                  Expect.equal requests.Length 2 $"{odds}: one order settles it"
                  let agents = stands.Calls |> List.map _.Agent
                  Expect.contains agents "giftasked" "counted as asked"
                  Expect.isFalse (List.contains "gifttold" agents) "and not as told"

              Expect.equal (snd (read Asked.Way.Asked noOffer)).Length 1 "nothing told, nothing asked of the page"
          }

          test "no answer leaves the page as before" {
              let unclear, _ = play knifeAsked 0.5 [ talk ]
              Expect.isNone unclear.Answer "a split"
              Expect.equal (counts unclear) [ "personasked"; "personunclear" ] "counted"

              for reply in
                  [ Error "failed"
                    Ok(reading Asked.Way.Asked Asked.Want.Thing AskedPrompts.noThing)
                    Ok(reading Asked.Way.Asked Asked.Want.Owed AskedPrompts.noThing)
                    Ok
                        { reading Asked.Way.Asked Asked.Want.Deed AskedPrompts.noThing with
                            Person = AskedPrompts.nobody } ] do
                  let outcome, requests = play reply 0.9 [ talk ]
                  Expect.equal requests.Length 1 "the person is not asked"
                  Expect.isNone outcome.Answer "no answer"
          }

          test "nobody to ask: no call at all" {
              let attack = { talk with Kind = Attack(tamId, None) }

              let outcome, requests = play knifeAsked 0.9 [ attack ]
              Expect.isEmpty requests "the dice settle it"
              Expect.isEmpty outcome.Calls "no calls recorded"
          }

          test "the person's question: who they are, what they hold, owe and saw, never their coin" {
              let _, requests = play knifeAsked 0.9 [ talk ]
              let question = requests[1]

              for part in
                  [ "You are Old Tam. an old fisherman. He mends nets."
                    "Friendly"
                    "You have with you: Fishing Knife."
                    "You promised the party 20 gold for carrying his nets"
                    "- They met Old Tam."
                    "What you saw last:\nThe tide turns behind him."
                    "(their side only): May I have the knife?"
                    "They want this from you: Fishing Knife." ] do
                  Expect.stringContains question part part

              Expect.isFalse (question.Contains "They talked of the tide.") "the newest page is told, not summed up"

              Expect.isFalse (question.Replace("the party 20 gold", "").Contains " gold") "no purse"
          }

          test "the person is told no rule about coins: told one, healers refused offered silver (#329)" {
              Expect.isFalse (AskedPrompts.personRule.Contains "silver") "the person sets no price"
          }

          test "the Resolver's note: a fact about what was asked, and nothing without an answer" {
              Expect.equal (AskedPrompts.resolverNote world None) "" "no answer, the request as before"

              let note favour yes =
                  AskedPrompts.resolverNote
                      world
                      (Some
                          { Ask =
                              { Person = tamId
                                Favour = favour
                                Open = true
                                Named = true }
                            Yes = yes })

              let thing = Asked.Favour.Thing knife.Id
              Expect.stringContains (note thing false) "Old Tam refuses. The Fishing Knife stays with them." "no"
              Expect.stringContains (note thing true) "Old Tam agrees to let the party have the Fishing Knife" "yes"
              Expect.stringContains (note Asked.Favour.Deed true) "agrees to do what the party asks" "a deed"
              Expect.stringContains (note Asked.Favour.Reward false) "refuses to offer a reward" "a reward"

              for yes in [ true; false ] do
                  let unnamed: Asked.Answer =
                      { Ask =
                          { Person = tamId
                            Favour = thing
                            Open = true
                            Named = false }
                        Yes = yes }

                  Expect.equal (AskedPrompts.resolverNote world (Some unnamed)) "" "never named: the request as before"
          } ]

// ---------- Whole turns, with every model call a stand-in ----------

/// A chat client that answers from `replies` in order (the last one again after that) and keeps each request's text.
type Scripted(replies: (unit -> string) list) =
    let requests = ConcurrentQueue<string>()
    member _.Requests = List.ofSeq requests

    interface IChatClient with
        member _.GetResponseAsync(messages, _, _) =
            let index = min requests.Count (replies.Length - 1)
            requests.Enqueue(messages |> Seq.map _.Text |> String.concat "\n")
            Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, replies[index]())))

        member _.GetStreamingResponseAsync(_, _, _) = failwith "not streamed"
        member _.GetService(_, _) = null
        member _.Dispose() = ()

/// The odds calls: the person says `word`, for certain; every other question gets no odds.
type private Odds(word: string) =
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

            if body.Contains "Do you agree?" then
                let token =
                    $"""{{"token":"{word}","logprob":0.0,"top_logprobs":[{{"token":"{word}","logprob":0.0}}]}}"""

                let reply =
                    $"""{{"choices":[{{"index":0,"message":{{"role":"assistant","content":"{word}"}},"logprobs":{{"content":[{token}]}}}}]}}"""

                return new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(reply))
            else
                return new HttpResponseMessage(HttpStatusCode.NotFound, Content = new StringContent "no odds")
        }

let private resolution ops : Resolution =
    { Beat = "beat"
      Time = Moments 6
      Ops = ops
      Reply = None
      Illustration = { Shot = "shot"; Mood = "mood" }
      Summary = "summary" }

let private giveKnife = TransferItem(knife.Id, Destination(Id.character world.Party.Head))

/// `input` played as a turn: the reader's reply, the person's word, and the Resolver's answers.
let private turnSaying
    (input: string)
    (reader: unit -> string)
    (word: string)
    (answers: Op list list)
    : Task<Result<Page, string> * string list * string list> =
    task {
        let odds = new Odds(word)
        let engine = Shared.create (new HttpClient(odds)) Llm.defaults

        let agent name (client: IChatClient) = Llm.agent client name "" 0.0f
        let resolver = new Scripted(answers |> List.map (fun ops () -> Json.serialize (resolution ops)))

        let engine =
            { engine with
                Notebook = false
                Interpreter = agent "interpreter" (new Scripted([ fun () -> Json.serialize { Actions = [ talk ] } ]))
                Asked = agent "asked" (new Scripted([ reader ]))
                Resolver = agent "resolver" resolver
                Narrator = agent "narrator" (new NarrationTests.StubChat([ "The tide turns." ])) }

        let! page = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None

        return page, resolver.Requests, odds.Asked
    }

let private turn = turnSaying "May I have the knife?"

let private asksKnife () = Json.serialize (reading Asked.Way.Asked Asked.Want.Thing (Id.item knife.Id))

let private holder (page: Page) = (Evolve.ofPages (pages @ [ page ])).Items[knife.Id].Holder

[<Tests>]
let turns =
    testList
        "the person asked, in a turn (#263)"
        [ testTask "a yes: the Resolver is told, and the gift stands" {
              let! (page: Result<Page, string>), (requests: string list), (asked: string list) =
                  turn asksKnife "YES" [ [ giveKnife ] ]

              let page = Expect.wantOk page "played"
              Expect.equal page.Timings["personyes"] 1.0 "counted"
              Expect.equal requests.Length 1 "no repair"
              Expect.stringContains requests.Head "Old Tam agrees to let the party have the Fishing Knife" "told"
              Expect.equal (holder page) (HeldBy world.Party.Head) "hers now"

              Expect.isFalse (asked |> List.exists _.Contains("which Old Tam holds")) "nothing else asks about it"
          }

          testTask "a no holds through the repair" {
              let! (page: Result<Page, string>), (requests: string list), _ =
                  turn asksKnife "NO" [ [ giveKnife ]; [ giveKnife; SetFact("tide", "out") ] ]

              let page = Expect.wantOk page "played"
              Expect.equal requests.Length 2 "the answer and its repair"

              for request in requests do
                  Expect.stringContains request "Old Tam refuses. The Fishing Knife stays with them." "both are told"

              Expect.isTrue page.Repaired "repaired"
              Expect.equal (holder page) (HeldBy tamId) "still his"
          }

          testTask
              "a thing never made (#474): the hero's own knife moved for bread asks for one repair, kept if it makes the bread" {
              let hero, other = world.Party[0], world.Party[1]

              let own = world.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy hero && item.Kind.IsWeapon)

              let wrong = TransferItem(own.Id, Destination(Id.character other))
              let fact = SetFact("tide", "out")

              let bread =
                  CreateItem
                      { Name = "Heel of Bread"
                        Description = "The end of a loaf."
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination(Id.character other)
                        Quantity = 1 }

              let asked () = Json.serialize (reading Asked.Way.Asked Asked.Want.Thing AskedPrompts.noThing)

              let nobody () = Json.serialize (reading Asked.Way.Asked Asked.Want.Nothing AskedPrompts.noThing)

              let play reader answers = turnSaying "Could you spare a heel of bread?" reader "YES" answers

              let has (page: Page) =
                  (Evolve.ofPages (pages @ [ page ])).Items.Values
                  |> Seq.exists (fun item -> item.Name = "Heel of Bread" && item.Holder = HeldBy other)

              let! (page: Result<Page, string>), (requests: string list), _ =
                  play asked [ [ wrong; fact ]; [ bread; fact ] ]

              let page = Expect.wantOk page "played"
              Expect.equal requests.Length 2 "the answer and its repair"
              Expect.stringContains requests[1] "make it with CreateItem" "and says what to do"
              Expect.isTrue (has page) "made"

              Expect.equal
                  (page.FirstRejected |> Option.map (List.map _.Op))
                  (Some [ wrong ])
                  "the page keeps the move that was dropped"

              let! (page: Result<Page, string>), (requests: string list), _ =
                  play asked [ [ wrong; fact ]; [ fact; SetFact("wind", "up") ] ]

              let page = Expect.wantOk page "played"
              Expect.equal requests.Length 2 "asked"

              Expect.equal
                  (page.Requested |> List.filter _.IsSetFact)
                  [ fact ]
                  "a repair that gives nothing is not kept"

              let! (page: Result<Page, string>), (requests: string list), _ =
                  play nobody [ [ wrong; fact ]; [ bread; fact ] ]

              Expect.isOk page "played"
              Expect.equal requests.Length 1 "nobody has a part in the page: no repair"

              let! (page: Result<Page, string>), (requests: string list), _ =
                  turnSaying "May I have the knife?" asksKnife "NO" [ [ wrong; fact ]; [ bread; fact ] ]

              Expect.isOk page "played"
              Expect.equal requests.Length 1 "a no asks for nothing"
          }

          testTask "a thing never named (#295): the Resolver is not told, and Core still holds the page to a no" {
              let! (page: Result<Page, string>), (requests: string list), _ =
                  turnSaying "Could you spare some twine?" asksKnife "NO" [ [ giveKnife ]; [] ]

              let page = Expect.wantOk page "played"

              Expect.isFalse
                  (requests |> List.exists _.Contains("THE PERSON ASKED HAS ANSWERED"))
                  "nothing about a knife nobody asked for"

              Expect.equal page.Timings["personno"] 1.0 "he was asked"
              Expect.equal (holder page) (HeldBy tamId) "still his"
          }

          testTask "a debt (#295): nobody is asked, and the Resolver's request has no note" {
              let owes = Json.serialize (reading Asked.Way.Asked Asked.Want.Reward AskedPrompts.noThing)

              let! (page: Result<Page, string>), (requests: string list), (asked: string list) =
                  turnSaying "We'd be glad of what you owe us." (fun () -> owes) "YES" [ [] ]

              let page = Expect.wantOk page "played"
              Expect.equal page.Timings["personasked"] 0.0 "not asked"
              Expect.isFalse (asked |> List.exists _.Contains("Do you agree?")) "no question"
              Expect.isFalse (requests.Head.Contains "THE PERSON ASKED HAS ANSWERED") "no note"
          }

          testTask "a reader that throws leaves the turn as it was before #263" {
              let! (page: Result<Page, string>), (requests: string list), (asked: string list) =
                  turn (fun () -> raise (HttpRequestException "LM Studio went away")) "NO" [ [] ]

              let page = Expect.wantOk page "the turn goes on"
              Expect.equal page.Timings["personasked"] 0.0 "nobody was asked"
              Expect.isFalse (requests.Head.Contains "THE PERSON ASKED") "no note"
              Expect.isFalse (asked |> List.exists _.Contains("Do you agree?")) "no question"
          }

          testTask "a call the page can do without: a throw is an error, a cancelled turn still stops" {
              let cancel = new CancellationTokenSource()

              let throwing (error: exn) = Llm.agent (new Scripted([ fun () -> raise error ])) "asked" "" 0.0f

              let! (result: Result<int, string>), (call: Llm.CallRecord) =
                  Shared.tryJson<int> (throwing (HttpRequestException "gone")) "Count" "{}" "prompt" cancel.Token

              Expect.equal result (Error "gone") "an error"
              Expect.equal call.Agent "asked" "counted under its own name"

              cancel.Cancel()

              let! stopped =
                  task {
                      try
                          let! _ =
                              Shared.tryJson<int>
                                  (throwing (OperationCanceledException()))
                                  "Count"
                                  "{}"
                                  "prompt"
                                  cancel.Token

                          return false
                      with :? OperationCanceledException ->
                          return true
                  }

              Expect.isTrue stopped "cancelled"
          } ]
