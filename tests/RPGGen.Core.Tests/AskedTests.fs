/// #263: who may be asked, what the reader's words ask of them, the verdict, and what the person's answer binds
/// (docs/design/npc-question.md).
module RPGGen.Core.Tests.AskedTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private tamId = CharacterId "old-tam"
let private lantern = ItemId "lantern"
let private net = ItemId "net"

/// The fixture world with Old Tam holding a lantern and a net.
let private beach =
    let thing name =
        CreateItem
            { Name = name
              Description = name
              Category = ItemCategory.Gear
              SrdKey = None
              ValueCp = None
              Destination = Destination "old-tam"
              Quantity = 1 }

    apply world [ thing "Lantern"; thing "Net" ] |> fst

let private act actor kind =
    { Actor = actor
      Intent = "an act"
      Kind = kind }

let private talk = act miraId (NoRoll "talk")
let private puppet = act tamId (Impossible "only the party acts on the player's word")
let private offered actions = Asked.offered beach actions |> List.map _.Id

let private ask favour isOpen : Asked.Ask =
    { Person = tamId
      Favour = favour
      Open = isOpen }

let private said favour yes : Asked.Answer = { Ask = ask favour true; Yes = yes }

/// The page's denials after these actions (played as the turn plays them), with the person's answer.
let private denials answer actions =
    let mechanics = Mechanics.run (Rng.fixedRolls [ 10 ]) beach (Asked.settle answer actions)

    { Denials.ofPage beach mechanics.Played with
        Answer = answer }

let private rejected (denials: Denials.Denials) ops =
    let _, _, rejections =
        Decide.applyOps
            { ctx [ 4 ] with
                Denials = Some denials }
            beach
            ops

    rejections |> List.collect _.Errors

let private refused favour op = rejected (denials (Some(said favour false)) [ talk ]) [ op ]

[<Tests>]
let tests =
    testList
        "the person asked (#263)"
        [ test "offered: people here who can answer, never the party or a beast" {
              Expect.equal (offered [ talk ]) [ tamId ] "Old Tam; not the wolf"
          }

          test "offered: never someone the dice are aimed at" {
              let check against = act miraId (Check("a try", SkillCheck Persuasion, Medium, Normal, against))

              Expect.isEmpty (offered [ check (Some(ObstacleId "old-tam")) ]) "a check against him"
              Expect.isEmpty (offered [ act miraId (Attack(tamId, None)) ]) "an attack on him"
              Expect.isEmpty (offered [ check None ]) "a persuasion that names nobody may be aimed at anyone"

              let search = act miraId (Check("a try", SkillCheck Perception, Medium, Normal, None))
              Expect.equal (offered [ search ]) [ tamId ] "a search of the beach is not aimed at him"
          }

          test "offered: when the words acted for someone, only them" {
              let withPedlar = apply beach [ npc "Pedlar" None ] |> fst
              let ids actions = Asked.offered withPedlar actions |> List.map _.Id |> set
              Expect.equal (ids [ talk ]) (set [ tamId; CharacterId "pedlar" ]) "both"
              Expect.equal (ids [ talk; puppet ]) (set [ tamId ]) "only the puppet"
          }

          test "a reading asks only about a thing they hold, a deed or a reward" {
              let reading way want thing = Asked.ofReading beach tamId way want thing
              let asked = Asked.Way.Asked

              Expect.equal
                  (reading asked Asked.Want.Thing (Some lantern))
                  (Some(ask (Asked.Favour.Thing lantern) true))
                  "his lantern"

              Expect.isNone (reading asked Asked.Want.Thing None) "a thing Core does not list"
              Expect.isNone (reading asked Asked.Want.Thing (Some(ItemId "rope"))) "a thing someone else holds"
              Expect.isNone (reading asked Asked.Want.Owed None) "what he owes is never put to him"
              Expect.isNone (reading asked Asked.Want.Nothing None) "talk"
              Expect.isNone (reading Asked.Way.Neither Asked.Want.Deed None) "not an ask"
              Expect.equal (reading Asked.Way.Told Asked.Want.Deed None) (Some(ask Asked.Favour.Deed false)) "told"
          }

          test "an answer needs 0.8 in both orders, and a told yes binds nothing" {
              let odds yes = Some(Map [ "YES", yes; "NO", 1.0 - yes ])
              Expect.equal (Asked.verdict [ odds 0.9; odds 0.85 ]) (Some true) "yes"
              Expect.equal (Asked.verdict [ odds 0.1; odds 0.2 ]) (Some false) "no"
              Expect.isNone (Asked.verdict [ odds 0.9; odds 0.7 ]) "a doubt"
              Expect.isNone (Asked.verdict [ odds 0.1; None ]) "missing odds"

              let told = ask Asked.Favour.Deed false
              Expect.isNone (Asked.answer told (Some true)) "the player may not write the yes"
              Expect.equal (Asked.answer told (Some false)) (Some { Ask = told; Yes = false }) "a no still counts"
          }

          test "no to a thing: it does not reach the party, by any way" {
              let thing = Asked.Favour.Thing lantern
              let give target = TransferItem(lantern, Destination target)
              Expect.isNonEmpty (refused thing (give "mira")) "her hands"
              Expect.isNonEmpty (refused thing (give "here")) "the ground at their feet"
              Expect.isNonEmpty (refused thing (PromiseReward(tamId, 0, Some lantern, "a job"))) "a promise of it"

              Expect.isTrue
                  (refused thing (give "mira") |> List.forall Denials.isDenial)
                  "the reason goes to the repair as a denial"
          }

          test "a no is narrow: everything not asked for still passes" {
              let thing = Asked.Favour.Thing lantern
              Expect.isEmpty (refused thing (TransferItem(net, Destination "mira"))) "another thing of his"
              Expect.isEmpty (refused thing (PromiseReward(tamId, 500, None, "a job"))) "a reward"
              Expect.isEmpty (refused Asked.Favour.Reward (TransferItem(lantern, Destination "mira"))) "a gift"
              Expect.isEmpty (refused Asked.Favour.Deed (SetAttitude(tamId, Hostile))) "his attitude may cool"
          }

          test "no to a deed or a reward" {
              Expect.isNonEmpty (refused Asked.Favour.Deed (SetAttitude(tamId, Friendly))) "no warming"
              Expect.isNonEmpty (refused Asked.Favour.Deed (AddCondition(tamId, Charmed, None))) "not charmed"
              Expect.isNonEmpty (refused Asked.Favour.Reward (PromiseReward(tamId, 500, None, "a job"))) "no promise"
          }

          test "a no yields to a won party roll" {
              let won =
                  { denials (Some(said (Asked.Favour.Thing lantern) false)) [ talk ] with
                      Won = true }

              Expect.isEmpty (rejected won [ TransferItem(lantern, Destination "mira") ]) "won on the dice"
          }

          test "a yes: the legality question does not judge exactly that again" {
              let give item = TransferItem(item, Destination "mira")
              let asked answer op = Legality.asked (denials answer [ talk ]) [ op ] beach op
              let yes favour = Some(said favour true)
              let thing = yes (Asked.Favour.Thing lantern)
              Expect.isSome (asked None (give lantern)) "asked without an answer"
              Expect.isNone (asked thing (give lantern)) "he agreed to it"
              Expect.isSome (asked thing (give net)) "not to the net"
              Expect.isSome (asked thing (ChangeGold(miraId, 500))) "nor to coin"
              Expect.isSome (asked (yes Asked.Favour.Deed) (give lantern)) "a deed is not a gift"

              let promise = PromiseReward(tamId, 500, None, "a job")
              Expect.isSome (asked None promise) "a promise is asked about"
              Expect.isNone (asked (yes Asked.Favour.Reward) promise) "unless he agreed to one"
              Expect.isSome (asked (Some(said (Asked.Favour.Thing lantern) false)) (give net)) "a no exempts nothing"
          }

          test "a yes makes the act the words wrote for them their own (#249)" {
              let yes = Some(said Asked.Favour.Deed true)
              let settled = Asked.settle yes [ talk; puppet ]
              Expect.isTrue settled[1].Kind.IsNoRoll "his own act"
              Expect.equal settled[0] talk "hers is untouched"

              let page = denials yes [ talk; puppet ]
              Expect.isEmpty page.Puppeted "nobody was puppeted"
              Expect.isEmpty page.Claims "nothing was refused"

              let mechanics = Mechanics.run (Rng.fixedRolls [ 10 ]) beach settled
              Expect.equal mechanics.Rolls [ Unrolled miraId; Unrolled tamId ] "it plays as an act with no roll"

              let other = act (CharacterId "wolf") (Impossible "only the party acts on the player's word")
              Expect.isTrue (Asked.settle yes [ other ]).Head.Kind.IsImpossible "someone else's act stays refused"

              for answer in [ None; Some(said Asked.Favour.Deed false) ] do
                  Expect.equal (denials answer [ talk; puppet ]).Puppeted (set [ tamId ]) "refused without a yes"
          } ]
