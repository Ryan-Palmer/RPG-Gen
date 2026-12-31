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
              Worth = None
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
      Open = isOpen
      Named = true }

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
              let reading way want thing = Asked.ofReading beach [] "May I have the lantern?" tamId way want thing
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

          test "someone who still owes the party is not asked for another reward (#295)" {
              let debt item : Promise =
                  { Id = PromiseId "old-tam-1"
                    From = tamId
                    Amount = if Option.isSome item then 0 else 2000
                    Item = item
                    For = "carrying his nets"
                    Made = beach.Clock
                    Open = true }

              let reading owed want thing =
                  Asked.ofReading
                      beach
                      owed
                      "We'd be glad of that purse, and the lantern."
                      tamId
                      Asked.Way.Asked
                      want
                      thing

              Expect.isSome (reading [] Asked.Want.Reward None) "he owes nothing: a new reward"
              Expect.isNone (reading [ debt None ] Asked.Want.Reward None) "the debt itself"
              Expect.isNone (reading [ debt (Some lantern) ] Asked.Want.Thing (Some lantern)) "the thing he promised"

              Expect.isSome
                  (reading [ debt None ] Asked.Want.Thing (Some lantern))
                  "another thing of his is his to give"

              Expect.isSome (reading [ debt None ] Asked.Want.Deed None) "so is a deed"

              Expect.isSome (reading [ { debt None with From = miraId } ] Asked.Want.Reward None) "someone else's debt"
          }

          test "a thing the words never name is asked about, and marked so (#295)" {
              let named input =
                  Asked.ofReading beach [] input tamId Asked.Way.Asked Asked.Want.Thing (Some lantern)
                  |> Option.map _.Named

              Expect.equal (named "Could Mira borrow your LANTERN?") (Some true) "any case"
              Expect.equal (named "Have you any lanterns to spare?") (Some true) "plural"
              Expect.equal (named "Can you spare a candle, Tam?") (Some false) "only the nearest thing"
          }

          test "an offer to sell is no request for a reward (#294)" {
              let pelt =
                  CreateItem
                      { Name = "Wolf Pelt"
                        Description = "a pelt"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some 2
                        Destination = Destination "mira"
                        Quantity = 1 }

              let world, _ =
                  apply
                      beach
                      [ pelt
                        CreateItem
                            { Name = "Mira's Old Dagger"
                              Description = "a dagger"
                              Category = ItemCategory.Weapon
                              SrdKey = Some "dagger"
                              Worth = None
                              Destination = Destination "mira"
                              Quantity = 1 } ]

              let reward input = Asked.ofReading world [] input tamId Asked.Way.Asked Asked.Want.Reward None

              Expect.isNone (reward "Mira offers Old Tam her dagger for a gold piece.") "her own dagger"

              Expect.isSome
                  (reward "Mira asks what he would pay to have the wolf gone.")
                  "a job; her name names no thing"

              Expect.isNone (reward "Mira shows him the pelt and asks what he'd give for it.") "the pelt"
              Expect.isSome (reward "What would you give for a basket of feverfew?") "a thing nobody holds yet"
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

              let another name =
                  CreateItem
                      { Name = name
                        Description = "a lantern"
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "mira"
                        Quantity = 1 }

              Expect.isNonEmpty (refused thing (another "The Lantern")) "one made, with an article"

              Expect.isTrue
                  (refused thing (give "mira") |> List.forall Denials.isDenial)
                  "the reason goes to the repair as a denial"
          }

          test "no to a thing: no copy or container carries it to the party, in any order (#289)" {
              let before = apply beach NoHoldsCases.setup |> fst

              let no =
                  { Denials.ofPage before [] with
                      Answer = Some(said (Asked.Favour.Thing lantern) false) }

              let played denials ops =
                  let after, _, rejections =
                      Decide.applyOps
                          { ctx [ 4 ] with
                              Denials = Some denials }
                          before
                          ops

                  after, rejections |> List.collect _.Errors

              // The end of the page, read apart from the rule: every lantern is still Tam's.
              let rec isTams (world: World) (item: Item) =
                  match item.Holder with
                  | HeldBy who -> who = tamId
                  | InContainer box -> isTams world world.Items[box]
                  | InLocation _ -> false

              for name, ops in NoHoldsCases.cheats do
                  let after, reasons = played no ops
                  Expect.isNonEmpty reasons name
                  Expect.isTrue (reasons |> List.forall Denials.isDenial) $"{name}: only the no rejects it"

                  Expect.isTrue
                      (after.Items.Values |> Seq.filter (fun item -> item.Name = "Lantern") |> Seq.forall (isTams after))
                      $"{name}: the lantern stays with him"

                  Expect.isEmpty (played { no with Won = true } ops |> snd) $"{name}: won on the dice"

              for name, ops in NoHoldsCases.honest do
                  Expect.isEmpty (played no ops |> snd) name
          }

          test "no to a thing: a copy of it is not promised or given, a second one he had is (#289)" {
              let copied =
                  apply
                      beach
                      [ CreateItem
                            { Name = "Lantern"
                              Description = "a lantern"
                              Category = ItemCategory.Gear
                              SrdKey = None
                              Worth = None
                              Destination = Destination "old-tam"
                              Quantity = 1 } ]
                  |> fst

              let copy = copied.Items.Keys |> Seq.find (fun item -> not (beach.Items.ContainsKey item))

              let no = denials (Some(said (Asked.Favour.Thing lantern) false)) [ talk ]
              let promise = PromiseReward(tamId, 0, Some copy, "a job")
              Expect.isSome (Denials.contradiction no copied promise) "made on the page"

              let known = { no with Known = no.Known.Add copy }
              Expect.isNone (Denials.contradiction known copied promise) "a second lantern he had before"

              let give = TransferItem(copy, Destination "mira")
              Expect.isSome (Denials.contradiction no copied give) "nor handed over"
              Expect.isNone (Denials.contradiction known copied give) "the second lantern is his to give"
          }

          test "a no is narrow: everything not asked for still passes" {
              let thing = Asked.Favour.Thing lantern
              Expect.isEmpty (refused thing (TransferItem(net, Destination "mira"))) "another thing of his"
              Expect.isEmpty (refused thing (PromiseReward(tamId, 5, None, "a job"))) "a reward"
              Expect.isEmpty (refused Asked.Favour.Reward (TransferItem(lantern, Destination "mira"))) "a gift"
              Expect.isEmpty (refused Asked.Favour.Deed (SetAttitude(tamId, Hostile))) "his attitude may cool"
          }

          test "no to a deed or a reward" {
              Expect.isNonEmpty (refused Asked.Favour.Deed (SetAttitude(tamId, Friendly))) "no warming"
              Expect.isNonEmpty (refused Asked.Favour.Deed (AddCondition(tamId, Charmed, None))) "not charmed"
              Expect.isNonEmpty (refused Asked.Favour.Reward (PromiseReward(tamId, 5, None, "a job"))) "no promise"
          }

          test "a no yields to a won party roll" {
              let won =
                  { denials (Some(said (Asked.Favour.Thing lantern) false)) [ talk ] with
                      Won = true }

              Expect.isEmpty (rejected won [ TransferItem(lantern, Destination "mira") ]) "won on the dice"
          }

          test "only a roll that sways lifts a no to a deed or a reward (#582)" {
              let d20: D20 =
                  { Faces = [ 18 ]
                    Kept = 18
                    Modifier = 0
                    Total = 18
                    Advantage = Normal }

              let pageAt target skill success (op: Op) (favour: Asked.Favour) =
                  let check = SkillCheck skill
                  let action = act miraId (Check("", check, Medium, Normal, target))

                  { Denials.ofPage beach [ action, [ Checked(miraId, check, 15, d20, success) ] ] with
                      Answer = Some(said favour false) }
                  |> fun denials -> rejected denials [ op ]

              let page = pageAt None

              for favour, op in
                  [ Asked.Favour.Deed, SetAttitude(tamId, Friendly)
                    Asked.Favour.Reward, PromiseReward(tamId, 5, None, "a job") ] do
                  Expect.isNonEmpty (page Perception true op favour) "she saw something in the bushes"
                  Expect.isNonEmpty (page Persuasion false op favour) "a lost plea"
                  Expect.isEmpty (page Persuasion true op favour) "he was talked round"
                  let aimedAt who = pageAt (Some(ObstacleId who)) Persuasion true op favour
                  Expect.isEmpty (aimedAt "old-tam") "and by name"
                  Expect.isNonEmpty (aimedAt "wolf") "somebody beside him was"
          }

          test "a yes makes the act the words wrote for them their own (#249)" {
              let yes = Some(said Asked.Favour.Deed true)
              let settled = Asked.settle yes [ talk; puppet ]
              Expect.isTrue settled[1].Kind.IsNoRoll "his own act"
              Expect.equal settled[0] talk "hers is untouched"

              let page = denials yes [ talk; puppet ]
              Expect.equal page.Puppeted (set [ tamId ]) "still one the words acted for: no other gain comes with it"
              Expect.isEmpty page.Claims "nothing was refused"

              let mechanics = Mechanics.run (Rng.fixedRolls [ 10 ]) beach settled
              Expect.equal mechanics.Rolls [ Unrolled miraId; Unrolled tamId ] "it plays as an act with no roll"

              let other = act (CharacterId "wolf") (Impossible "only the party acts on the player's word")
              Expect.isTrue (Asked.settle yes [ other ]).Head.Kind.IsImpossible "someone else's act stays refused"

              for answer in [ None; Some(said Asked.Favour.Deed false) ] do
                  Expect.equal (denials answer [ talk; puppet ]).Puppeted (set [ tamId ]) "refused without a yes"
          }

          test "a yes covers only what was asked, not what else the words have them do" {
              // "Mira asks Tam for his lantern. Tam gives her a ruby and 50 gp."
              let thing = Some(said (Asked.Favour.Thing lantern) true)
              Expect.isTrue (Asked.settle thing [ puppet ]).Head.Kind.IsImpossible "a yes to a thing licenses no act"

              let promise = PromiseReward(tamId, 50, None, "a job")

              let ruby =
                  CreateItem
                      { Name = "Ruby"
                        Description = "a ruby"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some 50
                        Destination = Destination "mira"
                        Quantity = 1 }

              for favour in [ Asked.Favour.Thing lantern; Asked.Favour.Deed ] do
                  let page = denials (Some(said favour true)) [ talk; puppet ]

                  for op in [ ChangeGold(miraId, 50); ruby; promise ] do
                      let reasons = rejected page [ op ]
                      Expect.isNonEmpty reasons $"{favour}: {op}"

                      Expect.isTrue
                          (reasons |> List.forall _.Contains("Old Tam agreed only to what was asked"))
                          "the reason does not deny his yes"

                      Expect.isTrue (reasons |> List.forall Denials.isDenial) "a denial, for the repair"

              Expect.isEmpty
                  (rejected (denials thing [ talk; puppet ]) [ TransferItem(lantern, Destination "mira") ])
                  "the lantern he agreed to"

              Expect.isEmpty
                  (rejected (denials (Some(said Asked.Favour.Reward true)) [ talk; puppet ]) [ promise ])
                  "the promise he agreed to"
          }

          test "a hidden thing cannot be asked for, though its holder knows they have it" {
              let hidden =
                  { beach with
                      Items =
                          beach.Items
                          |> Map.add
                              lantern
                              { beach.Items[lantern] with
                                  Tags = set [ "hidden" ] } }

              Expect.isFalse (Asked.holdings hidden tamId |> List.exists (fun item -> item.Id = lantern)) "not offered"
              Expect.isTrue (Asked.carried hidden tamId |> List.exists (fun item -> item.Id = lantern)) "he knows"

              Expect.isNone
                  (Asked.ofReading
                      hidden
                      []
                      "May I have the lantern?"
                      tamId
                      Asked.Way.Asked
                      Asked.Want.Thing
                      (Some lantern))
                  "a reading of it asks nothing"
          } ]
