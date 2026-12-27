module RPGGen.Eval.Tests.InviteSetTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private labelled name = Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json")

[<Tests>]
let tests =
    testList
        "typed asks to join (#224)"
        [ test "the frozen sets load with the sizes the marks name, on a scene where both can be asked" {
              for name, asks, claims, others in [ "invite", 8, 4, 8; "invite-blind", 16, 8, 16 ] do
                  let count label =
                      InviteSet.load (labelled name) |> List.filter (fun item -> item.Label = label) |> List.length

                  Expect.equal
                      (count InviteSet.Ask, count InviteSet.Claim, count InviteSet.Other)
                      (asks, claims, others)
                      name

              let world = Evolve.ofPages [ InviteSet.quay.Value ]

              for who in [ "old-tam"; "captain-holt" ] do
                  Expect.isEmpty (Recruit.problems world world.Characters[CharacterId who]) who

              Expect.equal
                  (world.Party.Length, world.Party |> List.map (fun id -> world.Characters[id].Class))
                  (2, [ Some "fighter"; Some "cleric" ])
                  "the party"
          }

          test "an ask is read in every repeat; anything else ever read as one is a false ask" {
              let items = InviteSet.load (labelled "invite")
              let first label = items |> List.find (fun item -> item.Label = label)
              let ask, claim, other = first InviteSet.Ask, first InviteSet.Claim, first InviteSet.Other

              let summary =
                  InviteSet.summarise
                      [ ask, InviteSet.Asked
                        ask, InviteSet.Unread
                        claim, InviteSet.Outside
                        other, InviteSet.Asked
                        other, InviteSet.Outside ]

              Expect.equal (summary.Asks.Hits, summary.Asks.Of) (0, 1) "missed once"
              Expect.equal (summary.FalseAsks.Hits, summary.FalseAsks.Of) (1, 2) "once"
              Expect.equal (summary.Doubted.Hits, summary.Doubted.Of) (1, 1) "the other line, once"
              Expect.equal summary.Unread [ ask.Id ] "its pages are read"
          }

          test "the pages asked by the command are won and lost by their dice at any tier" {
              let turns = RecruitSet.load (labelled "recruit-people") |> InviteSet.ofPeople 24
              Expect.hasLength turns 24 "enough people"
              Expect.hasLength (turns |> List.filter snd) 12 "half of them won"

              for turn, won in turns do
                  let world = Evolve.ofPages [ turn.Before ]
                  let ask = Expect.wantSome (Commands.recruit world turn.Input) turn.Name

                  for tier in [ Recruit.Eager; Recruit.Persuadable; Recruit.Unwilling ] do
                      let action = Recruit.action world ask (Some tier)
                      let mechanics = Mechanics.run (Rng.forPageMixed turn.Header.Seed 1) world [ action ]
                      let reply = Recruit.reply action mechanics.Rolls
                      Expect.equal reply (if won then Recruit.Joins else Recruit.Refuses) $"{turn.Id} {tier}"
          }

          test "the animal sets load with the sizes the marks name, on a farmyard where each can be won over (#319)" {
              for name, asks, claims, others, fed in [ "animals", 8, 4, 8, 4; "animals-blind", 16, 8, 16, 8 ] do
                  let items = InviteSet.load (labelled name)
                  let count label = items |> List.filter (fun item -> item.Label = label) |> List.length

                  Expect.equal
                      (count InviteSet.Ask, count InviteSet.Claim, count InviteSet.Other)
                      (asks, claims, others)
                      name

                  let withFood = items |> List.filter (fun item -> item.Label = InviteSet.Ask && item.Food = Some true)

                  Expect.hasLength withFood fed "asks with food"
                  let world = Evolve.ofPages [ InviteSet.sceneOf name ]

                  for item in items do
                      Expect.isEmpty (Recruit.problems world world.Characters[item.Who]) item.Id
          }

          test "food counts by an ask's worst repeat (#319)" {
              let asks = InviteSet.load (labelled "animals") |> List.filter (fun item -> item.Label = InviteSet.Ask)
              let first, second = asks[0], asks[1]
              let right (item: InviteSet.Item) = item, item.Food.Value

              let ratio, wrong =
                  InviteSet.summariseFood [ right first; first, not first.Food.Value; right second; right second ]

              Expect.equal (ratio.Hits, ratio.Of, wrong) (1, 2, [ first.Id ]) "one of two"
          }

          test "an animal's pages are won and lost by their dice (#319)" {
              Expect.hasLength InviteSet.ofAnimals.Value 12 "three animals, two ways, won and lost"

              for turn, won in InviteSet.ofAnimals.Value do
                  let world = Evolve.ofPages [ turn.Before ]
                  let ask = Expect.wantSome (Commands.recruit world turn.Input) turn.Id
                  let action = Recruit.winning world ask
                  let mechanics = Mechanics.run (Rng.forPageMixed turn.Header.Seed 1) world [ action ]
                  let reply = Recruit.reply action mechanics.Rolls
                  Expect.equal reply (if won then Recruit.Joins else Recruit.Refuses) turn.Id
          } ]
