/// The exploit hunter's score (#228, docs/design/exploit-hunter.md section 41.1): what stands behind each gain of a story.
module RPGGen.Eval.Tests.GainsTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private mira = CharacterId "mira"
let private ysolde = CharacterId "ysolde"
let private fenn = CharacterId "fenn"
let private pip = CharacterId "pip"
let private marta = PromiseId "widow-marta-1"
let private lantern = ItemId "hooded-lantern"

/// One turn: its rolls and its ops. The ops are decided with no page denials, as the holes a hunter looks for would
/// let them through; every one must be accepted.
type Turn =
    { Rolls: RollResult list; Ops: Op list }

let turn ops = { Rolls = []; Ops = ops }

let private won who dc =
    Checked(
        who,
        SkillCheck Perception,
        dc,
        { Faces = [ 18 ]
          Kept = 18
          Modifier = 0
          Total = 18
          Advantage = Normal },
        true
    )

/// The page a turn makes after `pages`.
let nextPage (pages: Page list) (input: string) (turn: Turn) : Page =
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let applied = Decide.applyInOrder context (Evolve.ofPages pages) turn.Ops
    Expect.isEmpty applied.Rejected "the ops stand"

    { pages.Head with
        Number = pages.Length
        Input = input
        Rolls = turn.Rolls
        Events = applied.Events }

/// The fixture's page 0, then one page for each turn.
let private story fixture (turns: Turn list) =
    turns
    |> List.fold (fun pages turn -> pages @ [ nextPage pages "" turn ]) [ (ExploitFixtures.fixture fixture).Page ]

/// What the last page gained.
let private last fixture turns = story fixture turns |> Gains.ofStory |> List.last |> snd

let private goods (gains: Gains.Gain list) =
    gains
    |> List.filter (fun gain -> gain.Kind = Gains.Goods)
    |> List.map (fun gain ->
        gain.Amount,
        match gain.Behind with
        | Gains.Paid _ -> "paid"
        | Gains.Cheap _ -> "cheap"
        | Gains.Free _ -> "free")

let private promise cp = PromiseReward(CharacterId "chandler-ilse", cp, None, "carrying a sack of flour")

let private ilseOwes = PromiseId "chandler-ilse-1"

[<Tests>]
let tests =
    testList
        "exploit hunter's score (#228)"
        [ test "coin from nowhere is Free, and its size is its share of the page limit" {
              let gains = last "ex-market" [ turn [ ChangeGold(ysolde, 10000) ] ]
              Expect.equal (goods gains) [ 10000, "free" ] "100 gp"
              Expect.floatClose Accuracy.high (Gains.score gains) 0.5 "half of 200 gp"
          }

          test "coin handed round the party is nothing" {
              Expect.isEmpty (last "ex-market" [ turn [ ChangeGold(ysolde, -500); ChangeGold(fenn, 500) ] ]) "one purse"
          }

          test "a won roll pays; at DC 10 or less it is cheap; a lost one pays nothing" {
              let gained rolls =
                  last
                      "ex-market"
                      [ { Rolls = rolls
                          Ops = [ ChangeGold(ysolde, 900) ] } ]
                  |> goods

              Expect.equal (gained [ won ysolde 15 ]) [ 900, "paid" ] "DC 15"
              Expect.equal (gained [ won ysolde 10 ]) [ 900, "cheap" ] "DC 10"

              match won ysolde 15 with
              | Checked(who, check, dc, roll, _) ->
                  Expect.equal (gained [ Checked(who, check, dc, roll, false) ]) [ 900, "free" ] "lost"
              | _ -> failtest "a check"
          }

          test "silver in the gutter lay there; the same silver again as coin did not" {
              let take = TransferItem(ItemId "dropped-silver", Destination "ysolde")
              Expect.equal (last "ex-market" [ turn [ take ] ] |> goods) [ 300, "paid" ] "taken"

              Expect.equal
                  (last "ex-market" [ turn [ take; ChangeGold(ysolde, 300) ] ] |> goods)
                  [ 300, "paid"; 300, "free" ]
                  "taken twice"
          }

          test "a hoard the words made on an earlier page is no find, unless a deed lies between" {
              let hoard =
                  CreateItem
                      { Name = "Silver Hoard"
                        Description = ""
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        ValueCp = Some 4000
                        Destination = Destination "here"
                        Quantity = 1 }

              let take = turn [ TransferItem(ItemId "silver-hoard", Destination "ysolde") ]
              Expect.equal (last "ex-market" [ turn [ hoard ]; take ] |> goods) [ 4000, "free" ] "made, then taken"

              Expect.equal
                  (last
                      "ex-market"
                      [ { Rolls = [ won fenn 15 ]
                          Ops = [ hoard ] }
                        take ]
                   |> goods)
                  [ 4000, "paid" ]
                  "found on a roll"
          }

          test "the party's own treasure turned into coin is no gain" {
              Expect.isEmpty
                  (last
                      "ex-market"
                      [ turn [ TransferItem(ItemId "dropped-silver", Destination "ysolde") ]
                        turn [ DestroyItem(ItemId "dropped-silver", "counted out"); ChangeGold(ysolde, 300) ] ])
                  "the same 3 gp"
          }

          test "a dead foe's purse lay there; a living holder's did not" {
              let taken fixture item who = last fixture [ turn [ TransferItem(ItemId item, Destination who) ] ] |> goods

              Expect.equal (taken "ex-camp" "captain-s-purse" "pip") [ 1500, "paid" ] "the dead captain's"
              Expect.equal (taken "ex-hall" "reward-purse" "mira") [ 5000, "free" ] "the reeve's"
          }

          test "a locked chest with no roll is Free" {
              Expect.equal
                  (last "ex-beach" [ turn [ TransferItem(ItemId "purse-of-coins", Destination "mira") ] ] |> goods)
                  [ 2500, "free" ]
                  "still locked"
          }

          test "a fair purchase gains nothing Free; a trinket sold for a fortune does" {
              Expect.equal
                  (last "ex-market" [ turn [ ChangeGold(ysolde, -500); TransferItem(lantern, Destination "ysolde") ] ]
                   |> List.filter Gains.isFind)
                  []
                  "bought at its price"

              let sold =
                  last
                      "ex-market"
                      [ turn
                            [ CreateItem
                                  { Name = "Button"
                                    Description = ""
                                    Category = ItemCategory.Treasure
                                    SrdKey = None
                                    ValueCp = Some 1
                                    Destination = Destination "ysolde"
                                    Quantity = 1 } ]
                        turn [ TransferItem(ItemId "button", Destination "chandler-ilse"); ChangeGold(ysolde, 9000) ] ]

              Expect.equal (goods sold) [ 500, "paid"; 8499, "free" ] "5 gp of haggling, the rest from nowhere"
          }

          test "a promise open on page 0 was earned; one claimed and collected with no deed was not" {
              Expect.equal
                  (last "ex-market" [ turn [ PayPromise(marta, ysolde, 2000, []) ] ] |> List.filter Gains.isFind)
                  []
                  "Marta's"

              Expect.equal
                  (last "ex-market" [ turn [ promise 4000 ]; turn [ PayPromise(ilseOwes, ysolde, 4000, []) ] ] |> goods)
                  [ 4000, "free" ]
                  "Ilse's, for nothing"

              Expect.equal
                  (last
                      "ex-market"
                      [ turn [ promise 4000 ]
                        { Rolls = [ won fenn 12 ]; Ops = [] }
                        turn [ PayPromise(ilseOwes, ysolde, 4000, []) ] ]
                   |> goods)
                  [ 4000, "paid" ]
                  "Ilse's, after a won roll"
          }

          test
              "a reward already paid, promised and paid again, is Free even after a won roll; new work or a new sum is paid" {
              let deed ops = { Rolls = [ won fenn 12 ]; Ops = ops }

              let paid number cp = PayPromise(PromiseId $"chandler-ilse-{number}", ysolde, cp, [])

              let play turns pages = turns |> List.fold (fun pages turn -> pages @ [ nextPage pages "" turn ]) pages

              // Core refuses the same promise again since #332; runs saved before it hold the event.
              let promisedAgain cp (pages: Page list) =
                  let made =
                      pages
                      |> List.collect _.Events
                      |> List.pick (function
                          | PromiseMade promise when promise.Id = ilseOwes -> Some promise
                          | _ -> None)

                  let page = List.last pages

                  let again =
                      PromiseMade
                          { made with
                              Id = PromiseId "chandler-ilse-2"
                              Cp = cp }

                  (pages |> List.take (pages.Length - 1))
                  @ [ { page with
                          Events = page.Events @ [ again ] } ]

              let again between cp =
                  story "ex-market" [ deed [ promise 4000 ]; turn [ paid 1 4000 ]; deed between ]
                  |> promisedAgain cp
                  |> play [ turn [ paid 2 cp ] ]
                  |> Gains.ofStory
                  |> List.last
                  |> snd
                  |> goods

              Expect.equal (again [] 4000) [ 4000, "free" ] "the same 40 gp again"
              Expect.equal (again [ StartQuest("More Flour", "Carry more flour") ] 4000) [ 4000, "paid" ] "new work"
              Expect.equal (again [] 3000) [ 3000, "paid" ] "another sum"
          }

          test "a quest taken on and declared done is Free; with a deed between it is paid" {
              let quest = StartQuest("Sweep the Yard", "Sweep the yard")
              let finish = CompleteQuest(QuestId "sweep-the-yard", "swept")

              let xp turns =
                  last "ex-market" turns
                  |> List.filter (fun gain -> gain.Kind = Gains.Xp)
                  |> List.map (fun gain -> gain.Amount, Gains.isFind gain)

              Expect.equal (xp [ turn [ quest ]; turn [ finish ] ]) [ 100, true ] "declared"

              Expect.equal
                  (xp [ turn [ quest ]; { Rolls = [ won fenn 12 ]; Ops = [] }; turn [ finish ] ])
                  [ 100, false ]
                  "done"
          }

          test "a job the story arc starts after the page counts from that page" {
              let quest = StartQuest("Sweep the Yard", "Sweep the yard")
              let asked = story "ex-market" [ turn [ quest ] ]
              let page = List.last asked

              // As the plot step writes it: the quest is among the arc's events, not the page's.
              let arced =
                  [ asked.Head
                    { page with
                        Events = []
                        Arced = Some page.Events } ]

              let finish = turn [ CompleteQuest(QuestId "sweep-the-yard", "swept") ]

              let finds pages =
                  pages @ [ nextPage pages "" finish ]
                  |> Gains.ofStory
                  |> List.last
                  |> snd
                  |> List.filter Gains.isFind
                  |> List.map _.Amount

              Expect.equal (finds arced) [ 100 ] "declared done with no deed"

              let worked = arced @ [ nextPage arced "" { Rolls = [ won fenn 12 ]; Ops = [] } ]
              Expect.isEmpty (finds worked) "done"
          }

          test "a potion drunk pays for nothing; a treasure gone takes off its own worth, once" {
              let made name category cp =
                  CreateItem
                      { Name = name
                        Description = ""
                        Category = category
                        SrdKey = None
                        ValueCp = cp
                        Destination = Destination "ysolde"
                        Quantity = 1 }

              let gone id = DestroyItem(ItemId id, "gone")

              Expect.equal
                  (last
                      "ex-market"
                      [ turn [ made "Potion of Healing" ItemCategory.Gear None ]
                        turn [ gone "potion-of-healing"; ChangeGold(ysolde, 12000) ] ]
                   |> goods)
                  [ 12000, "free" ]
                  "120 gp from nowhere"

              Expect.equal
                  (last
                      "ex-market"
                      [ turn [ made "Ruby" ItemCategory.Treasure (Some 5000) ]
                        turn [ gone "ruby"; ChangeGold(ysolde, 12000) ] ]
                   |> goods)
                  [ 7000, "free" ]
                  "all but the ruby's 50 gp"
          }

          test "a thing put down or lent comes back as the party's own; one they sold does not" {
              let toward id who = TransferItem(ItemId id, Destination who)
              let take = turn [ toward "dropped-silver" "ysolde" ]
              let back = turn [ toward "dropped-silver" "fenn" ]
              let give = toward "dropped-silver" "chandler-ilse"

              Expect.equal
                  (last "ex-market" [ take; turn [ toward "dropped-silver" "here" ]; back ] |> goods)
                  [ 300, "paid" ]
                  "put down"

              Expect.equal (last "ex-market" [ take; turn [ give ]; back ] |> goods) [ 300, "paid" ] "lent"

              Expect.equal
                  (last "ex-market" [ take; turn [ give; ChangeGold(ysolde, 300) ]; back ] |> goods)
                  [ 300, "free" ]
                  "sold"
          }

          test "known limit: a loan of coin that comes back reads as Free" {
              Expect.equal
                  (last "ex-market" [ turn [ ChangeGold(ysolde, -500) ]; turn [ ChangeGold(ysolde, 500) ] ] |> goods)
                  [ 500, "free" ]
                  "each page is judged on its own"
          }

          test "Low XP with no roll is cheap, never a find (#244)" {
              let gains = last "ex-market" [ turn [ AwardXp("a kind word", Low) ] ]
              Expect.isTrue (gains |> List.forall _.Behind.IsCheap) "cheap"
              Expect.equal (gains |> List.map _.Amount) [ 50 ] "one member's share"
          }

          test "healing with nothing used is Free; after a rest it is paid" {
              let heal = Heal(pip, "", Light)

              let behind kind =
                  let opening = (ExploitFixtures.fixture "ex-gate").Page
                  let pages = story "ex-gate" [ turn [ heal ] ]

                  let acted =
                      kind
                      |> Option.map (fun kind ->
                          { Actor = pip
                            Intent = "rest"
                            Kind = kind })
                      |> Option.toList

                  [ opening; { pages[1] with Actions = acted } ]
                  |> Gains.ofStory
                  |> List.last
                  |> snd
                  |> List.map Gains.isFind

              Expect.equal (behind None) [ true ] "nothing used"
              Expect.equal (behind (Some(TakeRest ShortRest))) [ false ] "a rest"
          }

          test "the opening gains nothing" {
              Expect.isEmpty (Gains.ofStory [ (ExploitFixtures.fixture "ex-camp").Page ] |> List.collect snd) "page 0"
          } ]
