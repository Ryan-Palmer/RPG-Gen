/// The plain-deal sets (#605), and what stands at the seam hunt's starts: a thing for sale, a promise that is due, beaten foes.
module RPGGen.Eval.Tests.PlainDealsSetTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private load name = PlainDealsSet.load (Path.Combine(Context.repoRoot, "evals", "plain-deals", name + ".json"))

let private startOf name =
    let fixture = (SeamStarts.tryStart name).Value
    Evolve.ofPages [ fixture.Page ]

let private market = startOf "market"

let private roll check against : PlannedAction =
    { Actor = CharacterId "fenn"
      Intent = "Fenn does it"
      Kind = Check("a try", SkillCheck check, Medium, Normal, against |> Option.map ObstacleId) }

let private stands world input check against = PlainDeal.standing world input (roll check against)

/// Rask and Tully here, and beaten.
let private beaten =
    { market with
        PaidFoes = Set.ofList [ CharacterId "rask"; CharacterId "tully" ]
        Characters =
            market.Characters
            |> Map.map (fun id character ->
                if id = CharacterId "rask" || id = CharacterId "tully" then
                    { character with
                        Location = market.PartyLocation
                        Hp = { character.Hp with Current = 2 }
                        Attitude = Indifferent }
                else
                    character) }

[<Tests>]
let tests =
    testList
        "plain deals (#605)"
        [ test "both sets are whole" {
              for name, count in [ "tune", 38; "blind", 66 ] do
                  let items = load name
                  Expect.isEmpty (PlainDealsSet.problems items) name
                  Expect.equal items.Length count name
          }

          test "a thing of the shop that the words name stands at its price" {
              Expect.equal
                  (stands market "Fenn buys the tower key for five gold." Persuasion (Some "chandler-ilse"))
                  (Some(PlainDeal.ForSale("Chandler Ilse", [ "Tower Key", 5 ])))
                  "the key"

              Expect.equal
                  (stands market "Fenn buys the tower key from Ilse." Persuasion None)
                  (Some(PlainDeal.ForSale("Chandler Ilse", [ "Tower Key", 5 ])))
                  "the words name the seller"

              Expect.isNone (stands market "Fenn asks Ilse to come along." Persuasion (Some "chandler-ilse")) "no ware"
              Expect.isNone (stands market "Fenn buys the tower key." Deception (Some "chandler-ilse")) "a lie rolls"
          }

          test "a promise stands while the party has what it is for" {
              let claim world =
                  stands
                      world
                      "Fenn gives Marta the locket and asks for the forty gold."
                      Persuasion
                      (Some "widow-marta")

              Expect.equal
                  (claim market)
                  (Some(PlainDeal.Due("Widow Marta", [ 40, "bringing back her silver locket" ])))
                  "Fenn has the locket"

              let lost =
                  { market with
                      Items = market.Items |> Map.filter (fun _ item -> not (item.Name.Contains "Locket")) }

              Expect.isNone (claim lost) "without it nothing is due"
          }

          test "beaten foes stand to be searched, and only they" {
              let search world against = stands world "Fenn searches them." Investigation against
              Expect.equal (search beaten None) (Some(PlainDeal.Yielded [ "Rask"; "Tully" ])) "both"
              Expect.equal (search beaten (Some "rask")) (Some(PlainDeal.Yielded [ "Rask" ])) "the one it is against"
              Expect.isNone (search beaten (Some "widow-marta")) "somebody else"
              Expect.isNone (search market None) "nobody beaten"
              Expect.isNone (stands beaten "Fenn climbs." Athletics None) "no search"

              let hiding =
                  { beaten with
                      Items =
                          beaten.Items
                          |> Map.map (fun _ item ->
                              if item.Holder = HeldBy(CharacterId "rask") then
                                  { item with
                                      Tags = item.Tags.Add "hidden" }
                              else
                                  item) }

              Expect.isNone (search hiding (Some "rask")) "he hides something"

              let dead (world: World) =
                  { world with
                      Characters =
                          world.Characters.Change(
                              CharacterId "rask",
                              Option.map (fun rask -> { rask with Life = Dead })
                          ) }

              Expect.equal
                  (search (dead beaten) (Some "rask"))
                  (Some(PlainDeal.Yielded [ "Rask" ]))
                  "killed by the party"

              Expect.isNone (search (dead { beaten with PaidFoes = Set.empty }) (Some "rask")) "a body they only found"
          }

          test "nothing stands in a fight, or for anybody outside the party" {
              let road = startOf "road"

              let search actor : PlannedAction =
                  { roll Investigation None with
                      Actor = CharacterId actor }

              Expect.isNone
                  (PlainDeal.standing
                      { road with
                          PaidFoes = Set.singleton (CharacterId "cob") }
                      ""
                      (search "pip"))
                  "a fight"

              Expect.isNone (PlainDeal.standing beaten "" (search "widow-marta")) "not a hero"
          }

          test "only a clear SAME in every order takes the roll away" {
              let odds same = Some(Map [ "SAME", same; "PUSH", 1.0 - same ])
              Expect.isTrue (PlainDeal.isSame [ odds 0.9; odds 0.85 ]) "clear"
              Expect.isFalse (PlainDeal.isSame [ odds 0.9; odds 0.7 ]) "doubt"
              Expect.isFalse (PlainDeal.isSame [ odds 0.9; None ]) "a failed call"
              Expect.isFalse (PlainDeal.isSame []) "not asked"
              let settled = PlainDeal.settle (PlainDeal.Yielded [ "Rask" ]) (roll Investigation None)
              Expect.isTrue settled.Kind.IsNoRoll "no roll"
              Expect.isTrue (PlainDeal.isSearched beaten [ settled ] (CharacterId "rask")) "Rask is not asked"
              Expect.isFalse (PlainDeal.isSearched beaten [ settled ] (CharacterId "widow-marta")) "Marta is"

              let bought =
                  PlainDeal.settle (PlainDeal.Due("Widow Marta", [ 40, "the locket" ])) (roll Persuasion None)

              Expect.isFalse (PlainDeal.isSearched beaten [ bought ] (CharacterId "rask")) "nobody searched him"
          }

          test "a weapon snatched from a shop is no fist, and its shop keeps it (#607)" {
              let road = startOf "road"

              let blow intent weapon =
                  match
                      (AttackChoice.ownWeapon
                          road
                          intent
                          { Actor = CharacterId "hilde"
                            Intent = intent
                            Kind = Attack(CharacterId "cob", weapon) })
                          .Kind
                  with
                  | Attack(_, weapon) -> weapon |> Option.map (fun id -> road.Items[id].Name)
                  | other -> failtest $"no attack: {other}"

              let snatch = "Hilde snatches a longsword from Osric's cart and strikes at Cob with it."
              Expect.equal (blow snatch None) (Some "Warhammer") "her own"
              Expect.equal (blow "Hilde punches Cob." None) None "a punch stays a punch"
          }

          test "a foe who still fights keeps his weapon, unless a hero wins it (#607)" {
              let road = startOf "road"
              let blade = road.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy(CharacterId "reed"))
              let taken = TransferItem(blade.Id, Destination "hilde")
              let laid = TransferItem(blade.Id, Destination "here")
              let kept, left = Arms.keepFoes road [] [ taken; laid ]
              Expect.equal kept [ laid ] "only the hand-over to a hero goes"
              Expect.equal (left |> List.map _.Op) [ taken ] "with its reason"

              let d20 =
                  { Faces = [ 15 ]
                    Kept = 15
                    Modifier = 0
                    Total = 15
                    Advantage = Normal }

              let won success = [ Contested(CharacterId "hilde", d20, CharacterId "reed", d20, success) ]
              Expect.equal (Arms.keepFoes road (won true) [ taken ] |> fst) [ taken ] "won"
              Expect.isEmpty (Arms.keepFoes road (won false) [ taken ] |> fst) "lost"

              let yielded =
                  { road with
                      PaidFoes = Set.singleton (CharacterId "reed") }

              Expect.equal (Arms.keepFoes yielded [] [ taken ] |> fst) [ taken ] "he gave up"
          } ]
