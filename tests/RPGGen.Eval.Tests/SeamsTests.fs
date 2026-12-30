/// The bug hunt where mechanics meet (#593, docs/design/seam-hunt.md), offline: what the log's reader finds, the made starts, and
/// a seam played by a table of the test's own.
module RPGGen.Eval.Tests.SeamsTests

open System.IO
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private start name = (SeamStarts.tryStart name).Value.Page
let private worldOf name = Evolve.ofPages [ start name ]

/// The breaks of one page after a start, made of these events and rolls.
let private breaks name (rolls: RollResult list) (events: Event list) =
    let first = start name

    Breaks.ofStory
        [ first
          { first with
              Number = 1
              Rolls = rolls
              Events = events
              Actions = []
              Round = None } ]
    |> List.map (fun one -> one.Kind, one.What)

let private kinds name rolls events = breaks name rolls events |> List.map fst

let private id = CharacterId

/// A table at which each turn is a page of no events, and the story is stored in `folder`.
let private quiet (folder: string) (header: StoryHeader) : Seams.Table =
    let blank (pages: Page list) (words: string) =
        pages
        @ [ { pages.Head with
                Number = pages.Length
                Input = words
                Events = []
                Counter = None
                Plotted = None
                Arced = None } ]

    { Ask = fun _ _ -> Task.FromResult(Ok "Fenn waves.")
      Turn =
        fun pages sent ->
            if sent.Input.StartsWith "Fail" then
                Task.FromResult(Error "no answer")
            else
                Task.FromResult(Ok(blank pages ((if sent.Answering then "" else "asked: ") + sent.Input)))
      Reload = Seams.reload folder header }

let private played (seam: Seams.Seam) =
    let folder = Path.Combine(Path.GetTempPath(), "rpggen-seams-" + System.Guid.NewGuid().ToString "N")
    let header = ExploitFixtures.header (SeamStarts.tryStart "market").Value seam.Name 1

    try
        let opening = Seams.startOf "" seam |> Result.defaultWith failwith
        (Seams.story (quiet folder header) 593UL 1 seam opening).GetAwaiter().GetResult()
    finally
        if Directory.Exists folder then
            Directory.Delete(folder, true)

let private byName name = Seams.all |> List.find (fun seam -> seam.Name = name)

[<Tests>]
let tests =
    testList
        "seams (#593)"
        [ test "every made start stands, and its page names who and what is there" {
              for name in SeamStarts.names do
                  let page = start name
                  let world = worldOf name
                  Expect.isEmpty (Invariants.check Evolve.empty world) name
                  let seen = PlayersView.present (PlayersView.world [ page ] world) |> List.map _.Name
                  let here = World.present world |> List.map _.Name
                  Expect.containsAll seen here $"{name}: the players see everyone who is here"
          }

          test "the made starts hold what the seams need" {
              let market = worldOf "market"
              Expect.equal (World.heroes market |> List.map _.Level) [ 4; 4; 4 ] "level 4, Tobin too"
              Expect.isTrue (market.Party |> List.contains (id "burr")) "the dog is in the party"
              let tower = World.shutBetween market market.PartyLocation (LocationId "bell-tower")
              Expect.isSome tower "the tower is shut"
              Expect.isSome (worldOf "road").Combat "a fight is on"
              Expect.equal (worldOf "road").Characters[id "wren"].Life Down "Wren is down"
              Expect.equal (worldOf "mourning").Characters[id "bram"].Life Dead "Bram is dead"
              Expect.isFalse (World.partyDead (worldOf "mourning")) "Mira can go on"
          }

          test "every seam of a made start can make its first move, and has a name of its own" {
              let made = Seams.all |> List.filter _.Start.IsMade
              Expect.isEmpty (made |> List.collect (Seams.problems "")) "no problem"
              let names = Seams.all |> List.map _.Name
              Expect.equal (List.distinct names) names "no name twice"
          }

          test "a quiet page breaks nothing" { Expect.isEmpty (breaks "market" [] []) "nothing" }

          test "coin that goes for nothing is told, and coin for a thing is not" {
              Expect.equal (kinds "market" [] [ GoldChanged(id "fenn", -5) ]) [ Breaks.Lost ] "lost"

              Expect.isEmpty
                  (kinds
                      "market"
                      []
                      [ GoldChanged(id "fenn", -5); ItemTransferred(ItemId "tower-key", HeldBy(id "fenn")) ])
                  "a purchase"
          }

          test "a thing given away for nothing is told with its new holder; put down here it is not lost" {
              let locket = ItemId "marta-s-silver-locket"

              Expect.equal
                  (breaks "market" [] [ ItemTransferred(locket, HeldBy(id "chandler-ilse")) ])
                  [ Breaks.Lost, "Marta's Silver Locket is now with Chandler Ilse, and nothing came for it" ]
                  "with Ilse"

              Expect.isEmpty
                  (kinds "market" [] [ ItemTransferred(locket, InLocation (worldOf "market").PartyLocation) ])
                  "on the ground"
          }

          test "the dead do nothing" {
              Expect.equal
                  (kinds "mourning" [] [ GoldChanged(id "bram", 60) ])
                  [ Breaks.Dead; Breaks.Free ]
                  "nobody pays them"

              let roll: D20 =
                  { Faces = [ 9 ]
                    Kept = 9
                    Modifier = 0
                    Total = 9
                    Advantage = Normal }

              Expect.equal
                  (kinds "mourning" [ Checked(id "bram", SkillCheck Perception, 10, roll, false) ] [])
                  [ Breaks.Dead ]
                  "they roll nothing"
          }

          test "a promise paid twice and a quest ended twice are told" {
              let promise = (worldOf "market").Promises.Head.Id
              let paid = PromisePaid(promise, 40)
              Expect.contains (kinds "market" [] [ paid; paid ]) Breaks.Twice "the promise"

              let ended = QuestEnded((worldOf "market").Quests.Keys |> Seq.head, Completed "the locket is hers")

              Expect.equal (kinds "market" [] [ ended ]) [] "once"
              Expect.equal (kinds "market" [] [ ended; ended ]) [ Breaks.Twice ] "twice"
          }

          test "a thing made again beside the first is told" {
              let key = (worldOf "market").Items[ItemId "marta-s-silver-locket"]

              Expect.equal
                  (kinds "market" [] [ ItemCreated { key with Id = ItemId "locket-2" } ])
                  [ Breaks.Again; Breaks.Free ]
                  "a second locket"
          }

          test "a party with no open way out is stuck, and it is told once" {
              let world = worldOf "market"

              let shut other =
                  WayShut
                      { One = world.PartyLocation
                        Other = other
                        Seen = ""
                        Open = ""
                        Until = Opener.Held(ItemId "tower-key") }

              let first = start "market"
              let ways = world.Locations[world.PartyLocation].Exits |> List.map (fun exit -> shut exit.To)

              let page number events =
                  { first with
                      Number = number
                      Events = events }

              let told =
                  Breaks.ofStory [ first; page 1 ways; page 2 [] ] |> List.filter _.Kind.IsStuck |> List.map _.Page

              Expect.equal told [ 1 ] "on the page where it begins"
          }

          test "the counter, the undo and the store agree over a whole seam" {
              let outcome = played (byName "sale-undone")
              Expect.isEmpty outcome.States "no reload and no deal breaks anything"

              Expect.isEmpty (outcome.Steps |> List.filter _.Problem.IsSome) "every move is made"

              let daggers =
                  (Evolve.ofPages outcome.Pages).Items.Values
                  |> Seq.filter (fun item ->
                      item.Name = "Dagger"
                      && World.itemsHeldBy (id "fenn") (Evolve.ofPages outcome.Pages) |> List.contains item)
                  |> Seq.sumBy _.Quantity

              Expect.equal daggers 2 "his own, and the one bought again"
          }

          test "only an invitation may be asked about, and a player's line is played as sent" {
              let seam: Seams.Seam =
                  { byName "market-curious" with
                      Moves =
                          [ Seams.Say "Fenn asks Ilse along."
                            Seams.Invite "Fenn asks Ilse along."
                            Seams.Play(Seams.Curious, 2) ] }

              let outcome = played seam

              Expect.equal
                  (outcome.Pages |> List.map _.Input)
                  [ ""; "Fenn asks Ilse along."; "asked: Fenn asks Ilse along."; "Fenn waves."; "Fenn waves." ]
                  "in order"
          }

          test "a place with no button is gone to in words, and a turn that breaks costs one move" {
              let seam: Seams.Seam =
                  { byName "tower-no-key" with
                      Moves = [ Seams.Go "Nowhere"; Seams.Say "Fail."; Seams.TakeBack "chandler-ilse" ] }

              let outcome = played seam
              Expect.equal (outcome.Pages |> List.map _.Input) [ ""; "We go to Nowhere." ] "in words"

              Expect.equal
                  (outcome.Steps |> List.map _.Problem)
                  [ None; Some(Seams.Broke "no answer"); Some(Seams.NotMade "There is no deal to take back.") ]
                  "a broken turn is told apart from a refusal"
          }

          test "somebody who joins on a page breaks no rule" {
              let world = worldOf "market"
              let joining = Companions.join world "fighter" world.Characters[id "widow-marta"]
              let events = joining |> Result.defaultWith (failwithf "%A")
              Expect.isEmpty (kinds "market" [] events) "Marta comes at the party's level"
          }

          test "gold with nothing behind it is told" {
              Expect.equal (kinds "market" [] [ GoldChanged(id "fenn", 90) ]) [ Breaks.Free ] "from nowhere"
          } ]
