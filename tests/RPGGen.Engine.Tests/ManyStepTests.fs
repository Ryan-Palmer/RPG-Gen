/// How many of a pile go (#582) in a whole turn, with a fake model: the Resolver hands over the pile, the question says one.
module RPGGen.Engine.Tests.ManyStepTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers the question about a pile with the letter of the option that holds `chosen`, the question where a hero's coin is with `chosen` itself, and no
/// other question at all.
type private Reader(chosen: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            let isCoin = body.Contains "Where is that coin at the end"
            let isSale = body.Contains "What is the party doing?"

            if not (isCoin || isSale || body.Contains "On this page, how many of the") then
                return raise (HttpRequestException "no other question is answered")
            else
                asked.Enqueue body

                let letter =
                    if isCoin then
                        chosen
                    elif isSale then
                        "SELL"
                    else
                        body.Split "\\n"
                        |> Array.pick (fun line ->
                            if line.Contains $": {chosen}" then Some(line.Substring(0, 1)) else None)

                let reply =
                    Json.serialize
                        {| id = "many"
                           ``object`` = "chat.completion"
                           created = 0
                           model = Llm.defaults.Model
                           choices =
                            [ {| index = 0
                                 finish_reason = "stop"
                                 message =
                                  {| role = "assistant"
                                     content = letter |}
                                 logprobs =
                                  {| content =
                                      [ {| token = letter
                                           logprob = 0.0
                                           top_logprobs = [ {| token = letter; logprob = 0.0 |} ] |} ] |} |} ] |}

                return
                    new HttpResponseMessage(
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
        }

let private pile = ItemId "daggers"

let private opening, giver, taker =
    let events = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
    let world = Evolve.fold Evolve.empty events

    let daggers =
        { Id = pile
          Name = "Throwing Daggers"
          Kind = Gear
          Description = "Well kept."
          Holder = HeldBy world.Party.Head
          Quantity = 2
          Tags = Set.empty }

    { NotebookPromptTests.blank 0 with
        Events = events @ [ ItemCreated daggers ] },
    world.Party.Head,
    world.Party[1]

let private start = Evolve.ofPages [ opening ]
let private nameOf = World.characterName start

/// A turn played on this opening with these acts and words.
let private playingOn (opening: Page) (acts: PlannedAction list) (input: string) chosen ops =
    task {
        let reader = new Reader(chosen)

        let planned: Interpretation = { Actions = acts }

        let resolution =
            { ResolveTests.resolution with
                Beat = input
                Ops = ops }

        let agent client name = Llm.agent client name "" 0.0f
        let answering text = CampaignTurnTests.answering (ConcurrentQueue()) text

        let engine =
            { Shared.create (new HttpClient(reader)) Llm.defaults with
                Interpreter = agent (answering (Json.serialize planned)) "interpreter"
                Resolver = agent (answering (Json.serialize resolution)) "resolver"
                Narrator = agent (new NarrationTests.StubChat([ "The dagger changes hands." ])) "narrator" }

        let! outcome = Pipeline.turn engine PipelineTests.header [ opening ] input ignore CancellationToken.None

        let page: Page = Expect.wantOk outcome "played"

        let piles =
            [ for item in (Evolve.ofPages [ opening; page ]).Items.Values do
                  if item.Name = "Throwing Daggers" then
                      item.Holder, item.Quantity ]

        return List.sort piles, page, reader.Asked.Length
    }

let private playing chosen ops =
    playingOn
        opening
        [ { Actor = giver
            Intent = "give one of the throwing daggers away"
            Kind = NoRoll "giving" } ]
        $"{nameOf giver} gives {nameOf taker} one of the throwing daggers."
        chosen
        ops

/// The coin that moved on a page.
let private coinOf page =
    Evolve.pageEvents page
    |> List.choose (function
        | GoldChanged(who, gold) -> Some(who, gold)
        | _ -> None)

let private give = TransferItem(pile, Destination(Id.character taker))

[<Tests>]
let tests =
    testList
        "one of a pile in a turn (#582)"
        [ testTask "one dagger goes and one stays, without a repair" {
              let! (piles: (Holder * int) list), (page: Page), asked = playing "1 of the 2" [ give ]
              Expect.equal piles (List.sort [ HeldBy giver, 1; HeldBy taker, 1 ]) "one each"
              Expect.isFalse page.Repaired "no repair"
              Expect.isEmpty page.Rejected "nothing refused"
              Expect.equal asked 2 "both orders"
          }

          testTask "both go when the question says all, and one order settles it" {
              let! (piles: (Holder * int) list), (page: Page), asked = playing "all 2" [ give ]
              Expect.equal piles [ HeldBy taker, 2 ] "both"
              Expect.equal page.Requested [ give ] "the answer stands"
              Expect.equal asked 1 "one order"
          }

          testTask "a pile is asked about when coin moves too" {
              let! (piles: (Holder * int) list), (_: Page), asked = playing "1 of the 2" [ give; ChangeGold(giver, 1) ]
              Expect.equal piles (List.sort [ HeldBy giver, 1; HeldBy taker, 1 ]) "one each"
              Expect.equal asked 2 "asked, and nobody asks whether the other hero buys it"
          }

          testTask "found coin shared out is not on the floor as well" {
              let stash =
                  CreateItem
                      { Name = "Smuggler's Stash"
                        Description = "Coins in a pouch."
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some 15
                        Destination = Destination "here"
                        Quantity = 1 }

              let! _, (page: Page), _ = playing "1 of the 2" [ stash; ChangeGold(giver, 7); ChangeGold(taker, 7) ]

              let coin =
                  Evolve.pageEvents page
                  |> List.choose (function
                      | GoldChanged(who, gold) -> Some(who, gold)
                      | _ -> None)

              Expect.equal coin [ giver, 8; taker, 7 ] "all 15"
              Expect.isFalse (Evolve.pageEvents page |> List.exists _.IsItemCreated) "nothing on the floor"
              Expect.isEmpty page.Rejected "nothing refused"
          }

          testTask "a payment written twice is taken once" {
              let acts =
                  [ { Actor = giver
                      Intent = "pay for the room"
                      Kind = NoRoll "ordinary" } ]

              let paid = ChangeGold(giver, -1)

              let! _, (page: Page), _ =
                  playingOn opening acts $"{nameOf giver} pays one gold for the room." "GONE" [ paid; paid ]

              Expect.equal (coinOf page) [ giver, -1 ] "once"
              Expect.isFalse page.Repaired "no repair"
          }

          testTask "coin that a companion takes is theirs, and coin that the hero keeps is not" {
              let jorn = CharacterId "jorn"

              let joined =
                  { opening with
                      Events =
                          opening.Events
                          @ [ CompanionJoined
                                  { start.Characters[giver] with
                                      Id = jorn
                                      Name = "Jorn"
                                      Kind = NonPlayer
                                      Joined = Some start.Clock } ] }

              let acts =
                  [ { Actor = jorn
                      Intent = "Jorn accepts the gold"
                      Kind = NoRoll "ordinary" } ]

              let said = $"{nameOf giver} counts out one gold for Jorn."

              for answer, moved in [ "GONE", [ giver, -1; jorn, 1 ]; "KEEP", [] ] do
                  let! _, (page: Page), _ = playingOn joined acts said answer [ ChangeGold(giver, -1) ]
                  Expect.equal (coinOf page) moved answer
          }

          testTask "a reward goes to the heroes, and not to a stranger as well" {
              let person id name =
                  { start.Characters[giver] with
                      Id = CharacterId id
                      Name = name
                      Kind = NonPlayer
                      Attitude = Friendly }

              let owed =
                  { Id = PromiseId "tobias-1"
                    From = CharacterId "tobias"
                    Amount = 14
                    Item = None
                    For = "the crutch"
                    Made = start.Clock
                    Open = true }

              let owing =
                  { opening with
                      Events =
                          opening.Events
                          @ [ CharacterCreated(person "tobias" "Tobias")
                              CharacterCreated(person "jorn" "Jorn")
                              PromiseMade owed ] }

              let acts =
                  [ { Actor = giver
                      Intent = "ask Tobias for the reward"
                      Kind = NoRoll "ordinary" } ]

              let ops = [ KeepPromise(owed.Id, true, []); ChangeGold(CharacterId "jorn", 14) ]
              let! _, (page: Page), _ = playingOn owing acts "They ask Tobias for the fourteen gold." "GONE" ops
              let toHeroes, toOthers = coinOf page |> List.partition (fun (who, _) -> List.contains who start.Party)
              Expect.equal (List.sumBy snd toHeroes) 14 "the whole reward"
              Expect.isEmpty toOthers "and no more"
          }

          testTask "coin that nobody pays goes to nobody far off, and a hero keeps the pay for what they bring" {
              let jorn =
                  { start.Characters[giver] with
                      Id = CharacterId "jorn"
                      Name = "Jorn"
                      Kind = NonPlayer
                      Attitude = Friendly }

              let owed =
                  { Id = PromiseId "jorn-1"
                    From = jorn.Id
                    Amount = 14
                    Item = None
                    For = "the daggers"
                    Made = start.Clock
                    Open = true }

              let played events ops =
                  task {
                      let told =
                          { opening with
                              Events = opening.Events @ events }

                      let acts =
                          [ { Actor = giver
                              Intent = "speak with Jorn"
                              Kind = NoRoll "ordinary" } ]

                      let! _, (page: Page), _ = playingOn told acts "They speak of the price." "KEEP" ops
                      return coinOf page, page.Summary
                  }

              let price = ChangeGold(jorn.Id, 2)
              let! here, _ = played [ CharacterCreated jorn ] [ price ]
              Expect.equal here [ jorn.Id, 2 ] "he is here"

              let away =
                  { jorn with
                      Location = LocationId "far-away" }

              let! gone, _ = played [ CharacterCreated away ] [ price ]
              Expect.isEmpty gone "he is not"

              let! paid, told =
                  played
                      [ CharacterCreated jorn; PromiseMade owed ]
                      [ TransferItem(pile, Destination "jorn")
                        PayPromise(owed.Id, giver, 14, [])
                        ChangeGold(giver, -14) ]

              Expect.equal paid [ giver, 14 ] "the pay is not taken back"
              Expect.stringContains told "keep the whole of their pay" "and the story knows"
          }

          testTask "a sale beside a gift is asked about, and one of a pile is sold, not the pile" {
              let person id purse =
                  { start.Characters[giver] with
                      Id = CharacterId id
                      Name = id.Substring(0, 1).ToUpper() + id.Substring 1
                      Kind = NonPlayer
                      Attitude = Friendly
                      Purse = purse
                      Joined = None }

              let axe =
                  { start.Items[pile] with
                      Id = ItemId "axe"
                      Name = "Handaxe"
                      Quantity = 1 }

              let shop =
                  { Stock = Map.empty
                    Goods = []
                    Till = 30
                    Mood = Plain
                    Haggled = None }

              let mine =
                  { start.Items[pile] with
                      Id = ItemId "mine"
                      Name = "Light Hammer"
                      Quantity = 4 }

              let acts =
                  [ { Actor = giver
                      Intent = "offer it for sale"
                      Kind = NoRoll "ordinary" } ]

              let played events thing price =
                  task {
                      let told =
                          { opening with
                              Events = opening.Events @ [ ItemCreated axe; ItemCreated mine ] @ events }

                      let ops =
                          [ TransferItem(pile, Destination(Id.character taker))
                            TransferItem(thing, Destination "jorn")
                            ChangeGold(giver, -price)
                            ChangeGold(CharacterId "jorn", price) ]

                      let line =
                          "She gives away the throwing daggers, then sells Jorn the handaxe, or one light hammer."

                      let! _, (page: Page), _ = playingOn told acts line "1 of the" ops
                      let after = Evolve.ofPages [ told; page ]
                      let gained = after.Characters[giver].Purse - start.Characters[giver].Purse

                      let left =
                          after.Items.Values
                          |> Seq.filter (fun item -> item.Name = "Light Hammer" && item.Holder = HeldBy giver)
                          |> Seq.sumBy _.Quantity

                      return gained, left, after
                  }

              let jorn = CharacterCreated(person "jorn" 9)
              let! gained, left, after = played [ jorn ] axe.Id 5
              Expect.equal (gained, left) (5, 4) "sold beside a gift"
              Expect.equal after.Items[axe.Id].Holder (HeldBy(CharacterId "jorn")) "he has it"
              Expect.equal after.Characters[CharacterId "jorn"].Purse 4 "and pays"

              let! gained, left, _ = played [ jorn ] mine.Id 2
              Expect.equal (gained, left) (2, 3) "one of four"
              let! gained, left, _ = played [ jorn ] mine.Id 8
              Expect.equal (gained, left) (2, 3) "for the price of one"

              // He travels with them.
              let friend purse =
                  CompanionJoined
                      { person "jorn" purse with
                          Joined = Some start.Clock }

              let! gained, left, after = played [ friend 9 ] mine.Id 2
              Expect.equal (gained, left) (2, 3) "a companion buys one"
              Expect.equal after.Characters[CharacterId "jorn"].Purse 7 "and pays"
              let! gained, _, _ = played [ friend 0 ] mine.Id 2
              Expect.equal gained 0 "a companion with no coin pays none"

              let keeps = [ CharacterCreated(person "jorn" 0); ShopSet(CharacterId "jorn", shop) ]
              let! gained, left, after = played keeps axe.Id 2
              Expect.equal (gained, left) (2, 4) "at a shop"
              Expect.equal after.Shops[CharacterId "jorn"].Till 28 "out of the till"
              let! gained, left, after = played keeps mine.Id 1
              Expect.equal (gained, left) (1, 3) "one of four at a shop"
              Expect.equal after.Shops[CharacterId "jorn"].Till 29 "for one"
          }

          testTask "a pile with one worth, and one that goes to two people, go as they did" {
              let jorn =
                  { start.Characters[giver] with
                      Id = CharacterId "jorn"
                      Name = "Jorn"
                      Kind = NonPlayer
                      Attitude = Friendly
                      Purse = 60 }

              let acts =
                  [ { Actor = giver
                      Intent = "sell"
                      Kind = NoRoll "ordinary" } ]

              let playedAs (name: string) kind ops =
                  let mine =
                      { start.Items[pile] with
                          Id = ItemId "mine"
                          Name = name
                          Kind = kind
                          Quantity = 5 }

                  let told =
                      { opening with
                          Events = opening.Events @ [ CharacterCreated jorn; ItemCreated mine ] }

                  task {
                      let! _, (page: Page), asked =
                          playingOn told acts $"She sells Jorn one of the {name}." "1 of the 5" ops

                      let after = Evolve.ofPages [ told; page ]

                      return (after.Items.Values |> Seq.filter (fun item -> item.Name = name) |> Seq.length), asked
                  }

              let played kind ops = playedAs "Red Darts" kind ops
              let sold = TransferItem(ItemId "mine", Destination "jorn")
              let coin = [ ChangeGold(giver, 2); ChangeGold(jorn.Id, -2) ]
              let! (piles: int), _ = played Gear (sold :: coin)
              Expect.equal piles 2 "one goes"
              let! (piles: int), _ = played (Treasure 50) (sold :: coin)
              Expect.equal piles 1 "the worth is the whole stack's"
              let gift = TransferItem(ItemId "mine", Destination(Id.character taker))
              let! (piles: int), asked = played Gear (gift :: sold :: coin)
              Expect.equal (piles, asked) (1, 0) "whose piece the price is for is not known"
              let! (piles: int), _ = playedAs "Light Hammer" (Weapon "light-hammer") [ sold ]
              Expect.equal piles 2 "one goes, and code pays for one (SaleReadTests)"
          }

          testTask "coin written for the taker alone is the hero's who gives it, when the words say that it goes" {
              let jorn =
                  { start.Characters[giver] with
                      Id = CharacterId "jorn"
                      Name = "Jorn"
                      Kind = NonPlayer
                      Attitude = Friendly
                      Purse = 5 }

              let told =
                  { opening with
                      Events = opening.Events @ [ CharacterCreated jorn ] }

              let act who =
                  { Actor = who
                    Intent = "speak with Jorn"
                    Kind = NoRoll "ordinary" }

              let played acts answer ops =
                  task {
                      let! _, (page: Page), _ = playingOn told acts "She lays a coin before Jorn." answer ops
                      return coinOf page
                  }

              let given gold = [ giver, -gold; jorn.Id, gold ]

              for gold in [ 1; 2 ] do
                  let ops = [ ChangeGold(jorn.Id, gold) ]
                  let! moved = played [ act giver ] "GONE" ops
                  Expect.equal (List.sort moved) (List.sort (given gold)) $"{gold}: she gives it"
                  let! moved = played [ act giver ] "KEEP" ops
                  let! byTwo = played [ act giver; act taker ] "GONE" ops
                  Expect.equal byTwo moved $"{gold}: whose it is is not known"
                  Expect.isFalse (moved |> List.exists (fun (who, _) -> who = giver)) $"{gold}: she keeps it"

              let! more = played [ act giver ] "GONE" [ ChangeGold(jorn.Id, 5000) ]
              Expect.equal more [ jorn.Id, 5000 ] "more than she has"
              let owed = PromiseReward(jorn.Id, 3, None, "the boat")
              let! promised = played [ act giver ] "GONE" [ ChangeGold(jorn.Id, 2); owed ]
              Expect.equal promised [ jorn.Id, 2 ] "beside a promise"
              // He pays, a wager that she wins: the repair is asked for both sides (evening 9), and without them nobody has less.
              let! won = played [ act giver ] "GONE" [ ChangeGold(jorn.Id, -2) ]
              Expect.isEmpty won "it does not cost her, and his coin does not vanish"

              let world = Evolve.ofPages [ told ]
              let ops = [ ChangeGold(jorn.Id, 2) ]
              let isAsked world pages acts = (CoinKept.oneSided world pages acts "" ops).IsSome
              Expect.isTrue (isAsked world [] [ act giver ]) "asked"

              let paid gold =
                  { opening with
                      Number = 3
                      Events = [ GoldChanged(giver, gold) ] }

              Expect.isFalse (isAsked world [ paid -2 ] [ act giver ]) "paid on the page before"
              Expect.isTrue (isAsked world [ paid -3 ] [ act giver ]) "another sum"

              let joined block =
                  { world with
                      Party = world.Party @ [ jorn.Id ]
                      Characters =
                          world.Characters.Add(
                              jorn.Id,
                              { jorn with
                                  Joined = Some world.Clock
                                  StatBlock = block }
                          ) }

              Expect.isTrue (isAsked (joined None) [] [ act giver ]) "a companion gets it"
              Expect.isFalse (isAsked (joined None) [] [ act giver; act jorn.Id ]) "a companion acts too"
              Expect.isFalse (isAsked (joined (Some "mule")) [] [ act giver ]) "a mule has no purse"
          }

          testTask "the number written as gold too is no payment, and the pile is asked about (#611)" {
              let ops = [ give; ChangeGold(giver, -1) ]
              let! (piles: (Holder * int) list), (page: Page), asked = playing "1 of the 2" ops
              Expect.equal piles (List.sort [ HeldBy giver, 1; HeldBy taker, 1 ]) "one each"
              Expect.equal asked 2 "asked"
              let lost = Evolve.pageEvents page |> List.exists _.IsGoldChanged
              Expect.isFalse lost "no gold moves"
              Expect.equal page.Timings["countdropped"] 1.0 "counted"

              Expect.equal
                  page.Rejected
                  [ { Op = ChangeGold(giver, -1)
                      Errors = [ CountAsGold.reason ] } ]
                  "kept in the log"

              Expect.isFalse page.Repaired "and nothing is repaired"
          }

          test "the page is told what goes and what stays" {
              let told parts ops =
                  let applied = Decide.applyInOrder (Decide.unchecked (Rng.seeded 1UL)) start ops
                  let events = OneOfMany.divide start parts applied.Events
                  Slice.facts start (Evolve.fold start events) events

              Expect.equal
                  (told [ { Op = give; Pieces = 1 } ] [ give ])
                  [ $"{nameOf giver} keeps 1 of the Throwing Daggers"
                    $"1 of the Throwing Daggers: now with {nameOf taker}" ]
                  "given"

              let used = DestroyItem(pile, "burnt")

              Expect.equal
                  (told [ { Op = used; Pieces = 1 } ] [ used ])
                  [ $"{nameOf giver} keeps 1 of the Throwing Daggers"
                    "1 of the Throwing Daggers is destroyed (burnt)" ]
                  "used"

              Expect.equal (told [] [ give ]) [ $"Throwing Daggers: now with {nameOf taker}" ] "whole"

              let ground = TransferItem(pile, Destination "here")

              Expect.equal
                  (told [ { Op = give; Pieces = 1 } ] [ give; ground ])
                  [ $"1 of the Throwing Daggers: now with {nameOf taker}"
                    $"Throwing Daggers: left at {start.Locations[start.PartyLocation].Name}" ]
                  "one each: the giver keeps none"

              // Over the counter what goes is the new thing.
              let sold =
                  { start.Items[pile] with
                      Id = ItemId "sold"
                      Holder = HeldBy taker
                      Quantity = 1 }

              let events = [ QuantitySet(pile, 1); ItemCreated sold ]

              Expect.equal
                  (Slice.facts start (Evolve.fold start events) events)
                  [ "Throwing Daggers: one is used up, 1 left"; "there is Throwing Daggers: Well kept." ]
                  "a sale is told as before"
          } ]
