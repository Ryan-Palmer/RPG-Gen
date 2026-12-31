/// The trade screen's requests (#328): a deal is kept through a reload, a fork, a tear-out and an undo; an offer from a
/// tab that is behind, a second click, a trader who has gone or a page still being written changes nothing; and the
/// players' view shows the deal and nothing behind it.
module RPGGen.Server.Tests.CounterTests

open System
open System.Threading
open System.Threading.Tasks
open Expecto
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private hesper = CharacterId "hesper-pell"

/// Nothing is being drawn.
let private still = Pictures.none ()

/// The answer's status and body, for a reader who may leave (`leaves`).
let private postUntil leaves (handler: HttpHandler) (body: string) =
    task {
        let context = Http.request "POST" body
        context.RequestAborted <- leaves
        let! _ = handler Http.finish context
        return context.Response.StatusCode, Http.answer context
    }

let private post = postUntil CancellationToken.None

/// The canned story with Hesper and her shop come in on its last page.
let private pages =
    let last = List.last Fixture.story.Pages
    let world = Fixture.story.World

    Fixture.story.Pages
    |> List.map (fun page ->
        if page.Number = last.Number then
            { page with
                Narration = "Hesper Pell opens her shop."
                Events = page.Events @ FakeTrader.events world "We go to Hesper Pell's shop" }
        else
            page)

let private latest = pages.Length - 1

let private withStory (test: Store.StoriesRoot -> string -> Task<unit>) =
    task {
        use folder = new Fixture.Stories()
        let stories = folder.Root
        let id = $"counter-{Guid.NewGuid():N}"

        Fixture.store stories { Fixture.story.Header with Id = id } pages

        do! test stories id
    }

let private load stories id = Expect.wantOk (Store.load stories id) "loads"

let private request (deal: Trade.Deal option) page seen =
    ({ Trader = hesper
       Deal = deal
       Page = Some page
       Seen = Some seen }
    : Counter.Request)
    |> Json.serialize

let private receiver = Fixture.story.World.Party.Head

let private ropes coin : Trade.Deal =
    { Receiver = receiver
      Stock = Map [ "rope", 2 ]
      Goods = Map.empty
      Sold = Map.empty
      Coin = coin }

/// An engraver whose painter waits for `dry` and then leaves a portrait; `begun` counts what it began.
type private Studio =
    { Engraver: Pictures.Engraver
      Dry: TaskCompletionSource
      Begun: unit -> int }

let private studio (stories: Store.StoriesRoot) (engraver: Pictures.Engraver) =
    let dry = TaskCompletionSource TaskCreationOptions.RunContinuationsAsynchronously

    let begun = Collections.Concurrent.ConcurrentQueue<CharacterId>()
    let finished = Pictures.fakePortrait stories TimeSpan.Zero

    { Engraver =
        engraver
        |> Pictures.withPortraits (fun story who ct ->
            task {
                begun.Enqueue who
                do! dry.Task
                return! finished story who ct
            })
      Dry = dry
      Begun = fun () -> begun.Count }

let private sit (studio: Studio) stories id = post (Counter.portrait studio.Engraver stories id) (request None latest 0)

let private isPainted (stories: Store.StoriesRoot) id =
    IO.File.Exists(IO.Path.Combine(Store.folder stories id, "portraits", "hesper-pell.png"))

/// Until `isTrue`, or fail after five seconds.
let private until (what: string) (isTrue: unit -> bool) =
    task {
        let clock = Diagnostics.Stopwatch.StartNew()

        while not (isTrue ()) do
            if clock.Elapsed.TotalSeconds > 5.0 then
                failtest what

            do! Task.Delay 10
    }

let private replied (body: string) = Expect.wantOk (Json.deserialize<Counter.Reply> body) "a reply"

[<Tests>]
let tests =
    testList
        "the trade screen (#328)"
        [ testTask "look, terms, a deal, a second click and an undo" {
              do!
                  withStory (fun stories id ->
                      task {
                          let before = load stories id
                          let! status, body = post (Counter.look stories id) (request None latest 0)
                          Expect.equal status 200 body
                          let counter = Expect.wantOk (Json.deserialize<Counter.CounterView> body) "both sides"

                          Expect.equal
                              (counter.Page, counter.Seen, counter.MayUndo)
                              (latest, 0, false)
                              "nothing done yet"

                          Expect.equal counter.Goods.Length 2 "her own two things"
                          Expect.equal counter.Packs.Length before.World.Party.Length "everyone's pack"

                          let! status, body = post (Counter.terms stories id) (request (Some(ropes 0)) latest 0)
                          Expect.equal status 200 body
                          let terms = Expect.wantOk (Json.deserialize<Counter.TermsView> body) "terms"
                          Expect.equal (terms.Gets, terms.Fair) (2, 2) "1 gold a rope"
                          Expect.equal (load stories id) before "looking changes nothing"

                          let! status, body = post (Counter.offer still stories id) (request (Some(ropes 2)) latest 0)
                          Expect.equal status 200 body
                          let reply = replied body
                          Expect.equal reply.Answer (Some "agreed") "done"
                          Expect.equal (reply.Counter.Seen, reply.Counter.MayUndo) (1, true) "and may be undone"
                          let after = load stories id
                          Expect.equal after.World.Shops[hesper].Till (before.World.Shops[hesper].Till + 2) "paid"

                          let! status, _ = post (Counter.offer still stories id) (request (Some(ropes 2)) latest 0)
                          Expect.equal status 409 "a second click buys nothing"

                          let! status, _ =
                              post (Counter.offer still stories id) (request (Some(ropes 2)) (latest - 1) 1)

                          Expect.equal status 409 "nor a tab on an older page"
                          Expect.equal (load stories id) after "nothing changed"

                          let view = StoryView.ofStory after

                          match (List.last view.Journal).Deals with
                          | [ deal ] ->
                              Expect.equal deal.Trader "Hesper Pell" "whose counter"
                              Expect.stringContains deal.Line "You paid 2 gold" "the ledger"
                          | other -> failtest $"{other}"

                          Expect.isTrue (view.Pages |> List.forall _.Counter.IsNone) "no events in the page"
                          Expect.isTrue (view.People |> List.exists _.Trades) "the page can offer to trade"

                          let! status, body = post (Counter.undo still stories id) (request None latest 1)
                          Expect.equal status 200 body
                          let undone = load stories id
                          Expect.equal undone.World before.World "as it was"
                          Expect.isEmpty (List.last (StoryView.ofStory undone).Journal).Deals "and out of the ledger"
                          let! status, _ = post (Counter.undo still stories id) (request None latest 2)
                          Expect.equal status 409 "nothing left to undo"
                      })
          }

          testTask "a talker who is poisoned or guided is told how they roll" {
              do!
                  withStory (fun stories id ->
                      task {
                          let! _, body = post (Counter.look stories id) (request None latest 0)
                          let counter = Expect.wantOk (Json.deserialize<Counter.CounterView> body) "both sides"

                          // Dear enough to bargain over.
                          let good =
                              counter.Stock
                              |> List.find (fun good -> good.Barred.IsNone && good.Lots * good.Price >= 20)

                          let deal =
                              { ropes 0 with
                                  Stock = Map [ good.Key, good.Lots ] }

                          let rolls () =
                              task {
                                  let! status, body =
                                      post
                                          (Counter.terms stories id)
                                          (request (Some deal) (load stories id).Pages.Length 0)

                                  Expect.equal status 200 body
                                  let terms = Expect.wantOk (Json.deserialize<Counter.TermsView> body) "terms"
                                  return terms.Offers |> List.filter _.Roll.IsSome |> List.map _.Dice |> List.distinct
                              }

                          let! well = rolls ()
                          Expect.equal well [ None ] "one die"

                          let party = (load stories id).World.Party

                          let ill =
                              { List.last Fixture.story.Pages with
                                  Number = latest + 1
                                  Events = party |> List.map (fun who -> ConditionAdded(who, Poisoned, None)) }

                          Expect.isOk (Store.append stories id ill) "poisoned"
                          let! ill = rolls ()
                          Expect.equal ill [ Some "with the lower of two dice" ] "both must show it"
                      })
          }

          testTask "a deal reloads, forks and tears out with its page" {
              do!
                  withStory (fun stories id ->
                      task {
                          let! _ = post (Counter.offer still stories id) (request (Some(ropes 2)) latest 0)
                          let story = load stories id
                          Expect.isSome (List.last story.Pages).Counter "kept"

                          let fork at = Expect.wantOk (Store.fork stories id at 2UL DateTimeOffset.UtcNow) "forked"
                          Expect.equal (load stories (fork latest).Id).World story.World "a fork here has it"

                          Expect.equal
                              (load stories (fork (latest - 1)).Id).World
                              (Evolve.ofPages (List.take latest story.Pages))
                              "a fork before it does not"

                          let next =
                              { List.last Fixture.story.Pages with
                                  Number = latest + 1
                                  Events = [] }

                          Expect.isOk (Store.append stories id next) "the story goes on"
                          Expect.equal (load stories id).World story.World "with what was bought"
                          Expect.isOk (Store.tearOut stories id) "back"
                          Expect.equal (load stories id) story "to the deal's page"
                          Expect.isOk (Store.tearOut stories id) "and that page out"
                          let torn = load stories id
                          Expect.isTrue torn.World.Shops.IsEmpty "the deal went with it"
                          Expect.isTrue (torn.Pages |> List.forall _.Counter.IsNone) "off the disk"
                      })
          }

          testTask "refused while the page is written, and when the trader has gone; both change nothing" {
              do!
                  withStory (fun stories id ->
                      task {
                          let before = load stories id
                          let scribe = Scribe.forStory id
                          let! claimed = Scribe.claim scribe
                          let claim = Expect.wantOk claimed "the pen"
                          let! status, body = post (Counter.offer still stories id) (request (Some(ropes 2)) latest 0)
                          Expect.equal status 409 "refused"
                          Expect.stringContains body "being written" "and why"
                          let! status, _ = post (Counter.look stories id) (request None latest 0)
                          Expect.equal status 200 "but looking is free"
                          Scribe.release scribe claim
                          Expect.equal (load stories id) before "nothing changed"

                          let gone =
                              { List.last Fixture.story.Pages with
                                  Number = latest + 1
                                  Events = [ AttitudeChanged(hesper, Hostile) ] }

                          Expect.isOk (Store.append stories id gone) "she will not see them"

                          let! status, _ =
                              post (Counter.offer still stories id) (request (Some(ropes 2)) (latest + 1) 0)

                          Expect.equal status 409 "no trade"
                          let! status, _ = post (Counter.look stories id) (request None latest 0)
                          Expect.equal status 409 "nor a look"
                          Expect.isNone (List.last (load stories id).Pages).Counter "nothing recorded"
                      })
          }

          testTask "an offer waits for the page's last steps, and is struck when they are done" {
              do!
                  withStory (fun stories id ->
                      task {
                          let plotting = TaskCompletionSource<unit>()
                          let pictures = Pictures.none () |> Pictures.withPlotter (fun _ _ _ -> plotting.Task)
                          let header = (load stories id).Header
                          let last = Pictures.finishLastPage pictures stories header pages ignore

                          let offer = post (Counter.offer pictures stories id) (request (Some(ropes 2)) latest 0)
                          Expect.isFalse offer.IsCompleted "not while the plot step runs"

                          use left = new CancellationTokenSource()

                          let takenBack =
                              postUntil
                                  left.Token
                                  (Counter.offer pictures stories id)
                                  (request (Some(ropes 2)) latest 0)

                          left.Cancel()
                          let! _, nothing = takenBack
                          Expect.equal nothing "" "a reader who leaves is told nothing"
                          Expect.isNone (List.last (load stories id).Pages).Counter "nothing recorded"

                          plotting.SetResult()
                          let! worked = last
                          Expect.isTrue worked "there was a last step"
                          let! status, body = offer
                          Expect.equal status 200 body
                          Expect.equal (replied body).Answer (Some "agreed") "struck by itself"
                      })
          }

          testTask "a trader is painted once for each look; a turn waits for it, a deal does not" {
              do!
                  withStory (fun stories id ->
                      task {
                          let studio = studio stories (Pictures.none ())
                          let first = sit studio stories id
                          do! until "begun" (fun () -> studio.Begun() = 1)
                          let second = sit studio stories id
                          let turn = Pictures.settled studio.Engraver

                          let deal = post (Counter.offer studio.Engraver stories id) (request (Some(ropes 2)) latest 0)
                          let! status, body = deal.WaitAsync(TimeSpan.FromSeconds 5.0)

                          Expect.equal status 200 body
                          Expect.isFalse turn.IsCompleted "a turn waits for the painting under way"
                          Expect.isFalse second.IsCompleted "and so does a second press"
                          studio.Dry.SetResult()

                          for painted in [ first; second ] do
                              let! status, body = painted
                              Expect.equal (status, body) (200, """{"Drawn":true}""") "there"

                          do! turn
                          Expect.isTrue (isPainted stories id) "on the disk"
                          let! _, body = sit studio stories id
                          Expect.equal body """{"Drawn":true}""" "still there"
                          Expect.equal (studio.Begun()) 1 "painted once"
                      })
          }

          testTask "nobody is painted beside a page's last steps, nor when the reader has left before it began" {
              do!
                  withStory (fun stories id ->
                      task {
                          let plotting = TaskCompletionSource<unit>()

                          let studio =
                              Pictures.none () |> Pictures.withPlotter (fun _ _ _ -> plotting.Task) |> studio stories

                          studio.Dry.SetResult()
                          let header = (load stories id).Header
                          let last = Pictures.finishLastPage studio.Engraver stories header pages ignore
                          use left = new CancellationTokenSource()

                          let gone =
                              postUntil
                                  left.Token
                                  (Counter.portrait studio.Engraver stories id)
                                  (request None latest 0)

                          let stays = sit studio stories id
                          do! Task.Delay 100
                          Expect.equal (studio.Begun()) 0 "not while the plot step runs"
                          left.Cancel()
                          let! _, nothing = gone
                          Expect.equal nothing "" "a reader who left is told nothing"
                          plotting.SetResult()
                          let! _ = last
                          let! _, body = stays
                          Expect.equal body """{"Drawn":true}""" "painted when it is over"
                          Expect.equal (studio.Begun()) 1 "for the one who stayed"
                      })
          }

          testTask "a turn and a press that wait for the same page never work at the same time" {
              for _ in 1..20 do
                  do!
                      withStory (fun stories id ->
                          task {
                              let order = Collections.Concurrent.ConcurrentQueue<string>()
                              let plotting = TaskCompletionSource<unit>()

                              let engraver =
                                  Pictures.none ()
                                  |> Pictures.withPlotter (fun _ _ _ -> plotting.Task)
                                  |> Pictures.withPortraits (fun _ _ _ ->
                                      task {
                                          order.Enqueue "painting"
                                          do! Task.Delay 30
                                          order.Enqueue "painted"
                                          return Error "none"
                                      })

                              let canned = FakeEngine.create "The Silver Compass" Fixture.story.Pages 0.0

                              let backend =
                                  { canned with
                                      Turn =
                                          fun header pages input emit ct ->
                                              order.Enqueue "turn"
                                              canned.Turn header pages input emit ct }

                              let services =
                                  { Fixture.services stories backend with
                                      Pictures = engraver }

                              let last = Pictures.finishLastPage engraver stories (load stories id).Header pages ignore
                              let turn = post (Program.takeTurn services id) """{"Input":"look around"}"""
                              let press = post (Counter.portrait engraver stories id) (request None latest 0)
                              plotting.SetResult()
                              let! _ = last
                              let! _ = turn
                              let! _ = press

                              Expect.isFalse
                                  (order |> Seq.pairwise |> Seq.contains ("painting", "turn"))
                                  $"the turn waits: %A{List.ofSeq order}"
                          })
          }

          testTask
              "a painter who meets a deal being written down tries again, and one whose page is torn out leaves nothing" {
              do!
                  withStory (fun stories id ->
                      task {
                          let studio = studio stories (Pictures.none ())
                          let scribe = Scribe.forStory id
                          let! claimed = Scribe.claim scribe
                          let painted = sit studio stories id
                          do! Task.Delay 100
                          Scribe.release scribe (Expect.wantOk claimed "the pen")
                          do! until "begun" (fun () -> studio.Begun() = 1)
                          Expect.isOk (Store.tearOut stories id) "another tab takes the page back"
                          studio.Dry.SetResult()
                          let! _, body = painted
                          Expect.equal body """{"Drawn":false}""" "she has not come yet"
                          Expect.isFalse (isPainted stories id) "no face waits for whoever comes instead"
                      })
          }

          testTask "a reader who leaves while the painter works still finds the portrait later" {
              do!
                  withStory (fun stories id ->
                      task {
                          let studio = studio stories (Pictures.none ())
                          use left = new CancellationTokenSource()

                          let leaves =
                              postUntil
                                  left.Token
                                  (Counter.portrait studio.Engraver stories id)
                                  (request None latest 0)

                          do! until "begun" (fun () -> studio.Begun() = 1)
                          left.Cancel()
                          studio.Dry.SetResult()
                          let! _ = leaves
                          Expect.isTrue (isPainted stories id) "finished"
                      })
          }

          testTask
              "nobody is painted while a turn has the pen, with pictures off, by a painter who fails, or who keeps no shop" {
              do!
                  withStory (fun stories id ->
                      task {
                          let studio = studio stories (Pictures.none ())
                          studio.Dry.SetResult()
                          let scribe = Scribe.forStory id
                          let! claimed = Scribe.claim scribe
                          let! _, body = sit studio stories id
                          Expect.equal body """{"Drawn":false}""" "a turn is being written"
                          Scribe.release scribe (Expect.wantOk claimed "the pen")

                          let off = { studio with Engraver = still }
                          let! _, body = sit off stories id
                          Expect.equal body """{"Drawn":false}""" "pictures are off"

                          let failing =
                              Pictures.none ()
                              |> Pictures.withPortraits (fun _ _ _ -> Task.FromException<_>(exn "no ComfyUI"))

                          let! status, body = sit { studio with Engraver = failing } stories id
                          Expect.equal (status, body) (200, """{"Drawn":false}""") "the drawing stays"
                          Expect.isTrue (Pictures.settled failing).IsCompleted "and nothing is left to wait for"

                          let! status, _ =
                              post
                                  (Counter.portrait studio.Engraver stories id)
                                  (Json.serialize {| Trader = receiver |})

                          Expect.equal status 409 "a hero is no trader"
                          Expect.equal (studio.Begun()) 0 "nothing was begun"
                          Expect.isFalse (isPainted stories id) "and nothing is there"
                      })
          } ]
