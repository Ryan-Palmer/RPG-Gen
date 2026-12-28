/// Robbers who ask for the party's gold (#531, docs/design/robbers.md sections 7 and 8), through whole turns with a stand-in
/// model: what is asked, what moves, and what the page says.
module RPGGen.Engine.Tests.RansomTurnTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers the question about the gold with these words in turn, and no other question.
type private Server(words: string list) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = asked.Count

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            let isPaying = body.Contains "Do the heroes give the robbers"
            // What the foes want: the money, under whichever letter it stands.
            let money = Regex.Match(body, @"([A-Z]): the party.{1,6}s money or goods")

            if isPaying || money.Success then
                if isPaying then
                    asked.Enqueue body

                let word = if isPaying then words[asked.Count - 1] else money.Groups[1].Value

                let reply =
                    """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                        .Replace("WORD", word)

                return
                    new HttpResponseMessage(
                        HttpStatusCode.OK,
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
            else
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
        }

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private start = Evolve.fold Evolve.empty setup

let private miraId, private bramId, private raskId =
    CharacterId "mira", CharacterId "bram", CharacterId "rask"

let private rask =
    { start.Characters[miraId] with
        Id = raskId
        Name = "Rask"
        Kind = NonPlayer
        Attitude = Hostile
        Concept = "a bandit"
        Purse = 2
        StatBlock = Some "bandit" }

let private one id side zone initiative =
    { Id = id
      Side = side
      Initiative = initiative
      Zone = zone }

/// The party has 25 gold.
let private gold =
    [ GoldChanged(miraId, 15 - start.Characters[miraId].Purse)
      GoldChanged(bramId, 10 - start.Characters[bramId].Purse) ]

let private fightBegan =
    FightBegan
        { Round = 1
          Order = [ one miraId PartySide None 20; one bramId PartySide None 19; one raskId FoeSide (Some Close) 5 ]
          Timers = []
          StartedOnPage = 1
          Fled = None
          Edges = None }

let private road =
    { start.Locations[start.PartyLocation] with
        Id = LocationId "coast-road"
        Name = "Coast Road"
        Exits = [] }

/// The page on which Rask asked for 13 gold, before the turn.
let private demanded =
    [ { NotebookPromptTests.blank 0 with
          Events = setup
          Narration = "The rain falls." }
      { NotebookPromptTests.blank 1 with
          Round = Some 1
          Events =
              gold
              @ [ LocationCreated road
                  ExitAdded(
                      start.PartyLocation,
                      { Label = "along the coast road"
                        To = road.Id
                        Tags = Set.empty }
                  )
                  CharacterCreated rask
                  fightBegan
                  FoeAimed(raskId, FoeAim.Rob)
                  RansomAsked(raskId, 13)
                  RoundBegan 2 ]
          Narration = "Rask wants 13 gold." } ]

let private act name intent kind : Orders.Order =
    { Actor = MemberId name
      Intent = intent
      Kind = kind }

let private strike = act "bram" "Bram strikes Rask" (Orders.OrderKind.Attack(TargetId "rask", None))

/// A turn after these pages: the answers about the gold, the orders read, the Resolver's ops and the storyteller's page.
let private turnSeeded seed reply pages input words orders ops narration =
    task {
        let server = new Server(words)
        use http = new HttpClient(server)

        let resolution: RoundResolution =
            { Turns = []
              Reply = reply
              Ops = ops
              Illustration =
                { Shot = "the party and Rask"
                  Mood = "tense" }
              Summary = "They faced Rask." }

        let read: Orders.RoundOrders = { Orders = orders; Leave = None }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Orders = DrawnInTests.agent "orders" (Json.serialize read)
                Resolver = DrawnInTests.agent "resolver" (Json.serialize resolution)
                Narrator = DrawnInTests.agent "narrator" narration }

        let! page =
            Pipeline.turn
                engine
                { PipelineTests.header with
                    Seed = seed }
                pages
                input
                ignore
                CancellationToken.None

        return Expect.wantOk page "played", server.Asked
    }

let private turnSaying reply pages = turnSeeded PipelineTests.header.Seed reply pages

let private turn pages = turnSaying None pages

let private after (page: Page) = Evolve.ofPages (demanded @ [ page ])
let private purses (world: World) = [ miraId; bramId; raskId ] |> List.map (fun id -> world.Characters[id].Purse)
let private isPaid (page: Page) = page.Events |> List.exists _.IsRansomPaid

[<Tests>]
let tests =
    testList
        "robbers who ask for gold, through a turn (#531)"
        [ testTask "words that pay: the sum moves once, Rask goes, and the page says so" {
              // The Resolver tries to move it too.
              let ops = [ ChangeGold(miraId, -13); ChangeGold(raskId, 13) ]

              let! (page: Page), (asked: int) =
                  turn demanded "Fine. Take the gold." [ "YES"; "YES" ] [] ops "Mira holds out the purse."

              let world = after page
              Expect.equal asked 2 "both orders of the question"
              Expect.equal (purses world) [ 2; 10; 15 ] "13 gold, once"
              Expect.isNone world.Combat "the fight is over"
              Expect.notEqual world.Characters[raskId].Location world.PartyLocation "Rask is gone"
              Expect.stringEnds page.Narration "Mira has paid Rask 13 gold, and Rask leaves with it." "said"
              Expect.stringContains page.Summary "has paid Rask 13 gold" "and kept for later pages"
              Expect.equal page.Timings["ransomdropped"] 2.0 "the Resolver's own orders are dropped"
              Expect.isFalse (page.Rolls |> List.exists _.IsAttacked) "no blow"
          }

          testTask "a robber's line that names another sum is not told (C12)" {
              for says, isTold in
                  [ "A pleasure, and thirteen gold the richer!", true; "Fifty gold! We are rich!", false ] do
                  let reply = Some { Who = ReplierId "rask"; Says = says }
                  let! (page: Page), _ = turnSaying reply demanded "/pay" [] [] [] "The purse changes hands."
                  Expect.equal (page.Narration.Contains says) isTold says
          }

          testTask "the hero whom the player names pays; with too little, the page says who did" {
              let rich =
                  demanded
                  |> List.map (fun page ->
                      if page.Number = 1 then
                          { page with
                              Events = page.Events @ [ GoldChanged(bramId, 4) ] }
                      else
                          page)

              let hands = act "bram" "Bram hands the gold to Rask" (Orders.OrderKind.Talk "he pays")

              for pages, narration, purse, told in
                  [ rich, "Bram hands over 13 gold.", 1, None
                    rich, "The gold changes hands.", 1, Some "Bram has paid Rask 13 gold, and Rask leaves with it."
                    demanded,
                    "Mira hands over 13 gold.",
                    10,
                    Some "Bram alone has too little, so Mira has paid Rask 13 gold, and Rask leaves with it." ] do
                  let! (page: Page), _ =
                      turn pages "Bram hands the gold to Rask." [ "YES"; "YES" ] [ hands ] [] narration

                  let world = Evolve.ofPages (pages @ [ page ])
                  Expect.isTrue (isPaid page) "paid"
                  Expect.equal world.Characters[bramId].Purse purse "Bram's purse"

                  match told with
                  | Some told -> Expect.stringEnds page.Narration told "said"
                  | None -> Expect.stringEnds page.Narration narration "the page has it all"
          }

          testTask "/pay does the same and asks nothing" {
              let! (page: Page), (asked: int) = turn demanded "/pay" [] [] [] "Mira hands over 13 gold."
              Expect.equal asked 0 "a command"
              Expect.equal (purses (after page)) [ 2; 10; 15 ] "13 gold"
              Expect.isFalse (page.Narration.Contains "has paid") "the page has the sum and who gave it"
              Expect.isTrue (List.forall Commands.pays [ "/pay"; "/PAY"; "/pay;"; " /pay ; " ]) "however it is typed"
          }

          testTask "an answer that is not clear pays nothing, and the page keeps the demand open" {
              for words in [ [ "YES"; "NO" ]; [ "NO" ] ] do
                  let! (page: Page), _ =
                      turn
                          demanded
                          "Mira holds up her purse and thinks."
                          words
                          [ act "mira" "Mira holds up her purse" (Orders.OrderKind.Talk "she thinks") ]
                          [ ChangeGold(miraId, -13) ]
                          "Mira weighs the purse, 13 gold in it."

                  let world = after page
                  Expect.isFalse (isPaid page) $"{words}"
                  Expect.equal (purses world) [ 15; 10; 2 ] "nothing moved"
                  Expect.isSome (Ransom.stands world) "it stands"

                  Expect.stringEnds
                      page.Narration
                      "Nothing has been paid: Rask still asks for 13 gold, and will leave once it is paid."
                      "said, though the page names the sum"
          }

          testTask "a blow beside the payment: nothing is paid, the blow is played, and the page says why" {
              let! (page: Page), _ =
                  turn demanded "Take it! Bram strikes as Rask reaches out." [ "YES"; "YES" ] [ strike ] [] "Steel."

              Expect.isFalse (isPaid page) "no gold"
              Expect.isTrue (page.Rolls |> List.exists _.IsAttacked) "the blow"
              Expect.stringContains page.Narration "No gold changes hands while a hero strikes." "why"
          }

          testTask "with no demand nothing is asked, and /pay is refused" {
              let quiet =
                  demanded
                  |> List.map (fun page ->
                      { page with
                          Events = page.Events |> List.filter (_.IsRansomAsked >> not) })

              let! (page: Page), (asked: int) = turn quiet "Bram strikes Rask." [] [ strike ] [] "Steel."
              Expect.equal asked 0 "no question"
              Expect.isFalse (page.Timings.ContainsKey "ransomdropped") "the timings are as before"

              let world = Evolve.ofPages quiet
              Expect.isError (Commands.ofInput world "/pay" |> Option.get) "refused"
              let offered current = Commands.verbsFor current |> List.exists (fun verb -> verb.Verb = "pay")
              Expect.isFalse (offered world) "not in the quill's list"
              Expect.isTrue (offered (Evolve.ofPages demanded)) "in it while the demand stands"
              Expect.isError (Commands.ofInput (Evolve.ofPages demanded) "/pay 5" |> Option.get) "only the whole sum"

              Expect.isError
                  (Commands.ofInput (Evolve.ofPages demanded) "/pay; bram: /dodge" |> Option.get)
                  "it stands alone"
          }

          testTask "robbers who are talked down on the page where they ask do not ask on it" {
              // The fight is on, and nobody has said yet what Rask wants.
              let unasked =
                  demanded
                  |> List.map (fun page ->
                      { page with
                          Events =
                              page.Events |> List.filter (fun event -> not (event.IsRansomAsked || event.IsFoeAimed)) })

              let talk =
                  act
                      "mira"
                      "Mira tells Rask to give up"
                      (Orders.OrderKind.Contest(SkillCheck Persuasion, TargetId "rask", SkillCheck Insight))

              let reply =
                  Some
                      { Who = ReplierId "rask"
                        Says = "Your gold, now!" }

              let! pages =
                  [ 1UL .. 12UL ]
                  |> List.map (fun seed ->
                      task {
                          let! (page: Page), _ =
                              turnSeeded
                                  seed
                                  reply
                                  unasked
                                  "Mira tells Rask to give up."
                                  []
                                  [ talk ]
                                  [ SetAttitude(raskId, Indifferent) ]
                                  "Rain."

                          return page
                      })
                  |> Task.WhenAll

              let isOver (page: Page) = page.Events |> List.exists _.IsFightEnded
              let talkedDown, others = pages |> List.ofArray |> List.partition isOver
              Expect.isNonEmpty talkedDown "some rolls are won"
              Expect.isNonEmpty others "and some are not"

              for page in talkedDown do
                  Expect.isFalse (page.Events |> List.exists _.IsRansomAsked) "no demand in the log"
                  Expect.isFalse (page.Narration.Contains "gold") "nor on the page"

              for page in others do
                  Expect.isTrue (page.Events |> List.exists _.IsRansomAsked) "asked"
                  Expect.stringContains page.Narration "Rask asks the party for 13 gold" "and said"
          }

          test "the page's own words for each course" {
              let world = Evolve.ofPages demanded
              let asked = RansomPrompts.course start world false [] |> Option.get
              Expect.equal (RansomPrompts.below world asked "Rask wants thirteen gold.") None "the sum is on the page"

              Expect.equal
                  (RansomPrompts.below world asked "Rask wants your money.")
                  (Some "Rask asks the party for 13 gold, and will leave once it is paid.")
                  "it is not"

              Expect.stringContains (RansomPrompts.reminder world) "/pay" "under the DM's question"
              Expect.equal (RansomPrompts.reminder start) "" "no demand"
          } ]
